namespace HtnGraph.Unity
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using HtnGraph.Conditions;
    using HtnGraph.Diagnostics;
    using HtnGraph.Domain;
    using HtnGraph.Execution;
    using HtnGraph.Planning;
    using HtnGraph.World;
    using UnityEngine;

    /// <summary>Runs one HtnAgent on this GameObject.</summary>
    [DisallowMultipleComponent]
    public sealed class HtnAgentBehaviour : MonoBehaviour
    {
        [SerializeField]
        [Tooltip("World of this agent; when empty, the first world in the scene, if any.")]
        private HtnWorldBehaviour _world;

        [SerializeField]
        private DomainSource _domain;

        [SerializeField]
        [Tooltip("Compound task ids planned in order.")]
        private List<string> _rootTaskIds = new List<string>();

        [SerializeReference]
        private MethodSelectionOption _strategy = new DepthFirstOption();

        [SerializeField]
        private int _seed;

        [SerializeField]
        [Range(1, PlannerOptions.MaxSupportedDepth)]
        private int _maxDepth = PlannerOptions.DefaultMaxDepth;

        [SerializeField]
        [Min(1)]
        private int _stallLimit = HtnAgentOptions.DefaultStallLimit;

        [SerializeField]
        private bool _validateOnlyWhenChanged = true;

        [SerializeField]
        [Tooltip("Partial repairs the lowest violated method; Full replans from the roots, as the spec does.")]
        private ReplanMode _replanMode = ReplanMode.Partial;

        [SerializeField]
        [Min(1)]
        [Tooltip("Consecutive ticks an unjustified method must hold before the agent replans; 1 replans at once.")]
        private int _replanHoldTicks = 1;

        [SerializeField]
        private AgentTickMode _tickMode = AgentTickMode.EveryFrame;

        [SerializeField]
        [Min(0.01f)]
        [Tooltip("Seconds between ticks in FixedInterval mode.")]
        private float _tickInterval = 0.1f;

        [SerializeField]
        private bool _listenToSharedFacts = true;

        [SerializeField]
        [Tooltip("Shared fact keys accepted; empty accepts every key.")]
        private List<string> _sharedFactKeys = new List<string>();

        [SerializeField]
        private HtnLogLevel _logLevel = HtnLogLevel.Info;

        [SerializeField]
        private bool _logEnabled = true;

        private HtnSensor[] _sensors = Array.Empty<HtnSensor>();
        private IDisposable _logging;
        private HtnLogLevel _attachedLogLevel;
        private bool _attachedLogEnabled;
        private bool _initialized;
        private float _accumulated;
        private float _sinceLastTick;

        /// <summary>The agent, created in Start; null before.</summary>
        public HtnAgent Agent { get; private set; }

        /// <summary>Goal used when the agent is created; set it before Start.</summary>
        public Constraint Goal { get; set; }

        internal int Seed => _seed;

        /// <summary>Replan mode of the agent; a change applies when the agent is created or restarted.</summary>
        public ReplanMode ReplanMode
        {
            get => _replanMode;
            set => _replanMode = value;
        }

        /// <summary>
        /// Consecutive ticks an unjustified method must hold before the agent replans (a PersistenceReplanPolicy above
        /// 1, the immediate policy at 1); a change applies when the agent is created or restarted.
        /// </summary>
        /// <exception cref="ArgumentOutOfRangeException">The value is less than 1.</exception>
        public int ReplanHoldTicks
        {
            get => _replanHoldTicks;
            set => _replanHoldTicks = value >= 1 ? value : throw new ArgumentOutOfRangeException(nameof(value), value, "Must be at least 1.");
        }

        /// <summary>
        /// Recreates the agent with the current settings, keeping its blackboard: the running action is aborted and
        /// the next tick plans again. Before Start it only creates the agent.
        /// </summary>
        public void Restart()
        {
            var facts = Agent?.Blackboard.GetEntries().ToList();
            Shutdown();
            Agent = null;
            _initialized = false;
            Initialize();
            if (Agent != null && facts != null)
            {
                foreach (var fact in facts)
                {
                    Agent.Blackboard.Set(fact.Key, fact.Value);
                }
            }
        }

        /// <summary>Replaces the root tasks by compound task id; before Start, replaces this instance's ids.</summary>
        /// <param name="compoundTaskIds">The compound task ids, in order.</param>
        /// <exception cref="KeyNotFoundException">After Start, an id is not a compound task of the domain.</exception>
        public void SetRootTasks(params string[] compoundTaskIds)
        {
            if (Agent == null)
            {
                _rootTaskIds = new List<string>(compoundTaskIds ?? Array.Empty<string>());
                return;
            }

            Agent.SetRootTasks(compoundTaskIds.Select(id => (ITask)_domain.FindCompoundTask(id)).ToArray());
        }

        /// <summary>Runs sensors and one agent tick now; Update calls it when a tick is due.</summary>
        /// <returns>The tick result.</returns>
        /// <exception cref="InvalidOperationException">The agent could not be created.</exception>
        public AgentTickResult TickNow()
        {
            Initialize();
            if (Agent == null)
            {
                throw new InvalidOperationException("Agent '" + name + "' is not initialized; see the previous error.");
            }

            Agent.Context.DeltaTime = _sinceLastTick;
            _sinceLastTick = 0f;
            foreach (var sensor in _sensors)
            {
                sensor.Sense(Agent.Blackboard);
            }

            return Agent.Tick();
        }

        /// <summary>Creates the agent once; reports configuration errors and disables the component.</summary>
        internal void Initialize()
        {
            if (_initialized)
            {
                return;
            }

            _initialized = true;
            if (_domain == null)
            {
                Fail("HtnAgentBehaviour on '" + name + "' has no domain source.");
                return;
            }

            try
            {
                var world = FindWorld();
                var registry = world != null ? world.Actions : PrivateRegistry();
                _domain.RegisterActions(registry);
                var roots = _rootTaskIds.Select(id => (ITask)_domain.FindCompoundTask(id)).ToArray();
                var context = new AgentContext(name + "#" + _seed, new WorldState(), new System.Random(_seed), Fallback);
                context.SetService(gameObject);
                context.SetService(transform);
                context.SetService(this);
                var planner = new Planner(_domain.Domain, (_strategy ?? new DepthFirstOption()).CreateStrategy(_seed), new PlannerOptions(_maxDepth));
                var authority = TryGetComponent<IAuthority>(out var found) ? found : LocalAuthority.Instance;
                Agent = new HtnAgent(
                    planner,
                    registry,
                    context,
                    roots,
                    new HtnAgentOptions(
                        Goal,
                        _stallLimit,
                        _validateOnlyWhenChanged,
                        world != null ? world.PlanningQueue : null,
                        authority,
                        _replanMode,
                        _replanHoldTicks > 1 ? new PersistenceReplanPolicy(_replanHoldTicks) : null));
                if (world != null && _listenToSharedFacts)
                {
                    Agent.ListenTo(world.Facts, _sharedFactKeys.Count > 0 ? _sharedFactKeys.ToArray() : null);
                }

                AttachLogging();
                _sensors = GetComponentsInChildren<HtnSensor>();
            }
            catch (Exception exception) when (exception is KeyNotFoundException || exception is InvalidOperationException
                || exception is ArgumentException || exception is DomainDefinitionException)
            {
                Agent = null;
                Fail("HtnAgentBehaviour on '" + name + "': " + exception.Message);
            }
        }

        /// <summary>Releases the agent: aborts its running action and leaves its channel and queue.</summary>
        internal void Shutdown()
        {
            _logging?.Dispose();
            _logging = null;
            Agent?.Dispose();
        }

        /// <summary>Accumulates frame time and ticks when due; at most one tick per call.</summary>
        /// <param name="deltaTime">Seconds since the previous frame.</param>
        internal void Advance(float deltaTime)
        {
            _sinceLastTick += deltaTime;
            if (_tickMode == AgentTickMode.FixedInterval)
            {
                _accumulated += deltaTime;
                if (_accumulated < _tickInterval)
                {
                    return;
                }

                _accumulated -= _tickInterval;
            }

            TickNow();
        }

        /// <summary>Sets a stable seed from the scene path and the hierarchy path (FNV-1a).</summary>
        internal void ResetSeed()
        {
            var path = gameObject.scene.path + "/" + HierarchyPath(transform);
            var hash = 2166136261u;
            foreach (var character in path)
            {
                hash = unchecked((hash ^ character) * 16777619u);
            }

            _seed = unchecked((int)hash);
        }

        private static string HierarchyPath(Transform current)
        {
            var path = current.name;
            for (var parent = current.parent; parent != null; parent = parent.parent)
            {
                path = parent.name + "/" + path;
            }

            return path;
        }

        private static ActionRegistry PrivateRegistry()
        {
            var registry = new ActionRegistry();
            registry.RegisterAll(HtnActionDiscovery.FindActionTypes());
            return registry;
        }

        private object Fallback(Type type)
        {
            return (type.IsInterface || typeof(Component).IsAssignableFrom(type)) && TryGetComponent(type, out var component) ? component : null;
        }

        private HtnWorldBehaviour FindWorld()
        {
            if (_world != null)
            {
                return _world;
            }

            foreach (var root in gameObject.scene.GetRootGameObjects())
            {
                var world = root.GetComponentInChildren<HtnWorldBehaviour>();
                if (world != null)
                {
                    return world;
                }
            }

            return null;
        }

        private void AttachLogging()
        {
            _logging?.Dispose();
            _logging = _logEnabled && Agent != null ? AgentLogging.Attach(Agent, new UnityHtnLogger(_logLevel, gameObject)) : null;
            _attachedLogLevel = _logLevel;
            _attachedLogEnabled = _logEnabled;
        }

        private void Fail(string message)
        {
            Debug.LogError(message, this);
            enabled = false;
        }

        private void Reset()
        {
            ResetSeed();
        }

        private void Start()
        {
            Initialize();
        }

        private void Update()
        {
            if (Agent == null)
            {
                return;
            }

            try
            {
                Advance(Time.deltaTime);
            }
            catch (Exception exception)
            {
                Debug.LogException(exception, this);
                enabled = false;
            }
        }

        private void OnValidate()
        {
            if (Application.isPlaying && Agent != null && (_attachedLogLevel != _logLevel || _attachedLogEnabled != _logEnabled))
            {
                AttachLogging();
            }
        }

        private void OnDestroy()
        {
            Shutdown();
        }
    }
}
