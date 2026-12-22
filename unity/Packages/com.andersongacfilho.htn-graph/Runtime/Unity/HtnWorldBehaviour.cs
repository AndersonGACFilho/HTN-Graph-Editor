namespace HtnGraph.Unity
{
    using HtnGraph.Execution;
    using HtnGraph.World;
    using UnityEngine;

    /// <summary>Per-scene world: shared-fact channel, planning queue and action registry for its agents.</summary>
    [DefaultExecutionOrder(-1000)]
    public sealed class HtnWorldBehaviour : MonoBehaviour
    {
        [SerializeField]
        [Tooltip("Send replans through a planning queue with a per-frame budget.")]
        private bool _usePlanningQueue = true;

        [SerializeField]
        [Min(1)]
        private int _maxPlansPerFrame = PlanningQueue.DefaultMaxPlansPerFrame;

        [SerializeField]
        [Min(0)]
        [Tooltip("Planning time per frame after which the rest waits; 0 means no time limit.")]
        private float _maxMillisecondsPerFrame;

        private SharedFactChannel _facts;
        private PlanningQueue _planningQueue;
        private ActionRegistry _actions;

        /// <summary>Channel of shared facts of this world.</summary>
        public SharedFactChannel Facts
        {
            get
            {
                Initialize();
                return _facts;
            }
        }

        /// <summary>Planning queue of this world, or null when disabled in the inspector.</summary>
        public PlanningQueue PlanningQueue
        {
            get
            {
                Initialize();
                return _planningQueue;
            }
        }

        /// <summary>Registry of every action discovered by attribute; built once.</summary>
        public ActionRegistry Actions
        {
            get
            {
                Initialize();
                return _actions;
            }
        }

        /// <summary>Raises a shared fact on this world's channel.</summary>
        /// <param name="key">World-state key.</param>
        /// <param name="value">Value written.</param>
        public void RaiseFact(string key, WorldValue value)
        {
            Facts.Raise(key, value);
        }

        internal void Initialize()
        {
            if (_facts != null)
            {
                return;
            }

            _facts = new SharedFactChannel();
            _planningQueue = _usePlanningQueue ? new PlanningQueue(Mathf.Max(1, _maxPlansPerFrame), Mathf.Max(0f, _maxMillisecondsPerFrame)) : null;
            _actions = new ActionRegistry();
            _actions.RegisterAll(HtnActionDiscovery.FindActionTypes());
        }

        internal void RunFrame()
        {
            PlanningQueue?.ProcessFrame();
        }

        private void Awake()
        {
            Initialize();
        }

        private void Update()
        {
            RunFrame();
        }
    }
}
