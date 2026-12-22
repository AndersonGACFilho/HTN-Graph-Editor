namespace HtnGraph.Tests.Execution
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using HtnGraph.Conditions;
    using HtnGraph.Domain;
    using HtnGraph.Effects;
    using HtnGraph.Execution;
    using HtnGraph.Planning;
    using HtnGraph.World;

    /// <summary>Builds agents over small domains with scripted actions and records what they do.</summary>
    internal sealed class AgentTestKit
    {
        private readonly Dictionary<string, Queue<TaskStatus>> _scripts = new Dictionary<string, Queue<TaskStatus>>();

        /// <summary>Replan mode of the agents this kit builds; Full (the spec's behavior) unless a test asks for Partial.</summary>
        public ReplanMode Mode { get; set; } = ReplanMode.Full;

        /// <summary>ID of the agents this kit builds.</summary>
        public string AgentId { get; set; } = "guard";

        /// <summary>Registry of scripted actions; filled by <see cref="Agent"/> for every reachable primitive.</summary>
        public ActionRegistry Registry { get; } = new ActionRegistry();

        /// <summary>The agent's blackboard.</summary>
        public WorldState Blackboard { get; } = new WorldState();

        /// <summary>Lifecycle calls, for example "OnStart:walk", "Tick:walk", "OnEnd:walk:Success", "OnAbort:walk".</summary>
        public List<string> Log { get; } = new List<string>();

        /// <summary>Number of validations the agent ran.</summary>
        public int Validations { get; private set; }

        /// <summary>Tick results raised by Ticked.</summary>
        public List<AgentTickResult> Ticks { get; } = new List<AgentTickResult>();

        /// <summary>Plan changes raised by PlanChanged.</summary>
        public List<PlanChange> Changes { get; } = new List<PlanChange>();

        /// <summary>Stop reasons raised by Stopped.</summary>
        public List<AgentStopReason> Stops { get; } = new List<AgentStopReason>();

        /// <summary>Snapshots raised by BlackboardChanged.</summary>
        public List<IReadOnlyWorldState> Snapshots { get; } = new List<IReadOnlyWorldState>();

        /// <summary>Patrol: [walk, look], no conditions.</summary>
        public static CompoundTask Patrol()
        {
            var patrol = new CompoundTask("patrol", "Patrol");
            patrol.AddMethod(Method("patrol.loop", null, null, Primitive("walk"), Primitive("look")));
            return patrol;
        }

        /// <summary>Enter: [walk, open_door], open_door requires door_locked false.</summary>
        public static CompoundTask Enter()
        {
            var enter = new CompoundTask("enter", "Enter");
            enter.AddMethod(Method("enter.walk_in", null, null, Primitive("walk"), Primitive("open_door", Is("door_locked", false))));
            return enter;
        }

        /// <summary>Conformance case 3: safe_route [take_detour, cross_detour] while dangerous, else [walk_direct].</summary>
        public static CompoundTask ReachExit()
        {
            var reachExit = new CompoundTask("reach_exit", "Reach exit");
            var dangerous = Is("route_is_dangerous", true);
            reachExit.AddMethod(Method("reach_exit.safe_route", dangerous, dangerous, Primitive("take_detour"), Primitive("cross_detour")));
            reachExit.AddMethod(Method("reach_exit.direct", Is("route_is_dangerous", false), null, Primitive("walk_direct")));
            return reachExit;
        }

        /// <summary>Watch: calm [idle] while alarm_raised is false (precondition and invariant), alert [run] once true.</summary>
        public static CompoundTask Watch()
        {
            var calm = Is("alarm_raised", false);
            var watch = new CompoundTask("watch", "Watch");
            watch.AddMethod(Method("watch.calm", calm, calm, Primitive("idle")));
            watch.AddMethod(Method("watch.alert", Is("alarm_raised", true), null, Primitive("run")));
            return watch;
        }

        /// <summary>A compound whose only method has the given subtasks.</summary>
        public static CompoundTask Sequence(string id, params ITask[] subtasks)
        {
            var compound = new CompoundTask(id, id);
            compound.AddMethod(Method(id + ".only", null, null, subtasks));
            return compound;
        }

        /// <summary>A compound whose only method requires a key that is never set.</summary>
        public static CompoundTask Impossible()
        {
            var compound = new CompoundTask("impossible", "Impossible");
            compound.AddMethod(Method("impossible.never", Is("never", true), null, Primitive("walk")));
            return compound;
        }

        /// <summary>A primitive with action "test.&lt;id&gt;".</summary>
        public static PrimitiveTask Primitive(string id, Constraint precondition = null, EffectSet effects = null)
        {
            return new PrimitiveTask(
                id,
                id,
                "test." + id,
                precondition == null ? null : new[] { precondition },
                effects == null ? null : new[] { effects });
        }

        /// <summary>A method with optional precondition and invariant.</summary>
        public static Method Method(string id, Constraint precondition, Constraint invariant, params ITask[] subtasks)
        {
            return new Method(
                id,
                id,
                precondition == null ? new Constraint[0] : new[] { precondition },
                subtasks,
                invariant == null ? null : new[] { invariant });
        }

        /// <summary>A constraint "key is value".</summary>
        public static Constraint Is(string key, WorldValue value)
        {
            return Constraint.Named(key + " is " + value, c => c.Is(key, value));
        }

        /// <summary>An effect set writing one key.</summary>
        public static EffectSet Set(string key, WorldValue value, EffectType type)
        {
            return new EffectSet("Set " + key, type, new Effect(key, EffectOperator.Set, value));
        }

        /// <summary>Scripts the statuses an action returns on successive ticks; afterwards it returns Success.</summary>
        public void Script(string primitiveId, params TaskStatus[] statuses)
        {
            _scripts["test." + primitiveId] = new Queue<TaskStatus>(statuses);
        }

        /// <summary>Builds an agent planning the roots depth-first, with every reachable primitive registered.</summary>
        public HtnAgent Agent(HtnAgentOptions options, params ITask[] roots)
        {
            return Agent(new DepthFirstStrategy(), options, roots);
        }

        /// <summary>Builds an agent with a given strategy.</summary>
        public HtnAgent Agent(IMethodSelectionStrategy strategy, HtnAgentOptions options, params ITask[] roots)
        {
            return Agent(new HtnGraph.Domain.Domain("test", "Test", roots.OfType<CompoundTask>()), strategy, options, roots);
        }

        /// <summary>Builds an agent over a given, possibly shared, domain.</summary>
        public HtnAgent Agent(HtnGraph.Domain.Domain domain, IMethodSelectionStrategy strategy, HtnAgentOptions options, params ITask[] roots)
        {
            RegisterReachable(roots);
            var agent = new HtnAgent(
                new Planner(domain, strategy),
                Registry,
                new AgentContext(AgentId, Blackboard, new Random(1)),
                roots,
                WithMode(options ?? new HtnAgentOptions()),
                (plan, state) =>
                {
                    Validations++;
                    return new PlanValidator().Validate(plan, state);
                });
            agent.Ticked.Subscribe(Ticks.Add);
            agent.PlanChanged.Subscribe(Changes.Add);
            agent.Stopped.Subscribe(Stops.Add);
            agent.BlackboardChanged.Subscribe(Snapshots.Add);
            return agent;
        }

        private HtnAgentOptions WithMode(HtnAgentOptions options)
        {
            return new HtnAgentOptions(options.Goal, options.StallLimit, options.ValidateOnlyWhenChanged, options.PlanningQueue, options.Authority, Mode, options.ReplanPolicy);
        }

        /// <summary>Builds an agent with default options.</summary>
        public HtnAgent Agent(params ITask[] roots)
        {
            return Agent(null, roots);
        }

        /// <summary>Ticks an agent several times and returns the last result.</summary>
        public static AgentTickResult TickTimes(HtnAgent agent, int count)
        {
            AgentTickResult result = null;
            for (var i = 0; i < count; i++)
            {
                result = agent.Tick();
            }

            return result;
        }

        private void RegisterReachable(IEnumerable<ITask> roots)
        {
            var pending = new Stack<ITask>(roots);
            var seen = new HashSet<ITask>();
            while (pending.Count > 0)
            {
                var task = pending.Pop();
                if (!seen.Add(task))
                {
                    continue;
                }

                if (task is PrimitiveTask primitive && !Registry.Contains(primitive.ActionId))
                {
                    var actionId = primitive.ActionId;
                    Registry.Register(actionId, () => new ScriptedAction(actionId, this));
                }
                else if (task is CompoundTask compound)
                {
                    foreach (var subtask in compound.Methods.SelectMany(method => method.Subtasks))
                    {
                        pending.Push(subtask);
                    }
                }
            }
        }

        private TaskStatus Next(string actionId)
        {
            return _scripts.TryGetValue(actionId, out var queue) && queue.Count > 0 ? queue.Dequeue() : TaskStatus.Success;
        }

        /// <summary>Action whose statuses come from the kit's scripts and whose calls go to its log.</summary>
        private sealed class ScriptedAction : HtnAction
        {
            private readonly string _name;
            private readonly string _actionId;
            private readonly AgentTestKit _kit;

            public ScriptedAction(string actionId, AgentTestKit kit)
            {
                _actionId = actionId;
                _name = actionId.Substring("test.".Length);
                _kit = kit;
            }

            public override void OnStart(AgentContext context)
            {
                _kit.Log.Add("OnStart:" + _name);
            }

            public override TaskStatus Tick(AgentContext context)
            {
                _kit.Log.Add("Tick:" + _name);
                var status = _kit.Next(_actionId);
                if ((int)status == -1)
                {
                    throw new InvalidOperationException("scripted failure");
                }

                return status;
            }

            public override void OnEnd(AgentContext context, TaskStatus status)
            {
                _kit.Log.Add("OnEnd:" + _name + ":" + status);
            }

            public override void OnAbort(AgentContext context)
            {
                _kit.Log.Add("OnAbort:" + _name);
            }
        }
    }
}
