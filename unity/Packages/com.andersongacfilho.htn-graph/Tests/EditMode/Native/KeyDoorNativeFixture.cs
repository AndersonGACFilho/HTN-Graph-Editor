namespace HtnGraph.Tests.Native
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using HtnGraph.Effects;
    using HtnGraph.Native;
    using HtnGraph.World;

    /// <summary>
    /// Conformance fixture 01-key-door-single-plan built through the native adapter: domain and
    /// expected plan transcribed from <c>conformance/fixtures/01-key-door-single-plan.json</c>, each
    /// precondition list a constraint and each effect list an effect set referenced by its task.
    /// </summary>
    internal sealed class KeyDoorNativeFixture : IDisposable
    {
        /// <summary>The fixture's plan (<c>ticksLog[0].planned</c>).</summary>
        public static readonly string[] ExpectedTasks = { "go_to_key", "pickup_key", "go_to_door", "open_door", "go_to_goal" };

        /// <summary>The fixture's decomposition records (<c>plans[0]</c>): method, compound, span, depth.</summary>
        public static readonly string[] ExpectedRecords =
        {
            "ensure_has_key.acquire_key ensure_has_key [0,2) 1",
            "ensure_door_open.open_door ensure_door_open [2,4) 1",
            "escape.prepare_and_exit escape [0,5) 0",
        };

        private static readonly string[] Keys = { "has_key", "at_key", "at_door", "door_open", "done" };

        private readonly Dictionary<string, int> _keys = new Dictionary<string, int>();
        private readonly Dictionary<string, int> _tasks = new Dictionary<string, int>();

        /// <summary>Builds the domain; with <paramref name="acquireKey"/>, the precondition of
        /// <c>ensure_has_key.acquire_key</c> is that free logic instead of <c>has_key = false</c>.</summary>
        public KeyDoorNativeFixture(Func<NativeStateView, bool> acquireKey = null)
        {
            Domain = new NativeDomain();
            foreach (var key in Keys)
            {
                _keys[key] = Domain.InternKey(key);
            }

            Primitive("go_to_key", new[] { ("has_key", false) }, new[] { ("at_key", true), ("at_door", false) });
            Primitive("pickup_key", new[] { ("at_key", true), ("has_key", false) }, new[] { ("has_key", true) });
            Primitive("go_to_door", new[] { ("has_key", true), ("door_open", false) }, new[] { ("at_door", true), ("at_key", false) });
            Primitive("open_door", new[] { ("at_door", true), ("has_key", true), ("door_open", false) }, new[] { ("door_open", true) });
            Primitive("go_to_goal", new[] { ("door_open", true), ("done", false) }, new[] { ("done", true), ("at_door", false) });
            foreach (var compound in new[] { "escape", "ensure_has_key", "ensure_door_open" })
            {
                _tasks[compound] = Domain.AddCompound(compound);
            }

            Method("escape.exit_through_open_door", new[] { ("done", false), ("door_open", true) }, null, "go_to_goal");
            Method("escape.prepare_and_exit", new[] { ("done", false), ("door_open", false) }, null, "ensure_has_key", "ensure_door_open", "go_to_goal");
            Method("ensure_has_key.already_has_key", new[] { ("has_key", true) }, null);
            Method("ensure_has_key.acquire_key", new[] { ("has_key", false) }, acquireKey, "go_to_key", "pickup_key");
            Method("ensure_door_open.already_open", new[] { ("door_open", true) }, null);
            Method("ensure_door_open.open_door", new[] { ("door_open", false), ("has_key", true) }, null, "go_to_door", "open_door");

            State = new NativeWorldState(Domain);
            foreach (var key in _keys.Values)
            {
                State.Set(key, WorldValue.FromBool(false));
            }

            Planner = new NativePlanner(Domain);
        }

        /// <summary>The native domain.</summary>
        public NativeDomain Domain { get; }

        /// <summary>The fixture's initial state.</summary>
        public NativeWorldState State { get; }

        /// <summary>A planner over the domain.</summary>
        public NativePlanner Planner { get; }

        /// <summary>The root, <c>escape</c>.</summary>
        public int[] Roots => new[] { _tasks["escape"] };

        /// <summary>Key id by name.</summary>
        public int Key(string name)
        {
            return _keys[name];
        }

        /// <summary>Plans the root from the initial state.</summary>
        public bool Plan()
        {
            return Planner.Plan(State, Roots);
        }

        /// <summary>The last plan as task IDs.</summary>
        public string[] TaskIds()
        {
            return Planner.Tasks.Select(Domain.TaskId).ToArray();
        }

        /// <summary>The last plan's records as "method compound [start,end) depth".</summary>
        public string[] RecordTexts()
        {
            return Planner.Records
                .Select(r => Domain.MethodId(r.Method) + " " + Domain.TaskId(r.Compound) + " [" + r.Start + "," + r.End + ") " + r.Depth)
                .ToArray();
        }

        /// <summary>Disposes the planner, state and domain, in that order.</summary>
        public void Dispose()
        {
            Planner.Dispose();
            State.Dispose();
            Domain.Dispose();
        }

        private void Primitive(string id, (string Key, bool Value)[] pre, (string Key, bool Value)[] eff)
        {
            var task = Domain.AddPrimitive(id);
            _tasks[id] = task;
            Domain.AddPrimitiveConstraint(task, Facts(id + " pre", pre));
            Domain.AddPrimitiveEffectSet(task, Domain.AddEffectSet(id + " eff", EffectType.PlanOnly, e =>
            {
                foreach (var (key, value) in eff)
                {
                    e.Set(key, WorldValue.FromBool(value));
                }
            }));
        }

        private void Method(string id, (string Key, bool Value)[] pre, Func<NativeStateView, bool> freeLogic, params string[] subtasks)
        {
            var method = Domain.AddMethod(_tasks[id.Substring(0, id.IndexOf('.'))], id);
            Domain.AddMethodConstraint(method, freeLogic != null ? Domain.AddCustomConstraint(id + " pre", freeLogic) : Facts(id + " pre", pre));
            foreach (var subtask in subtasks)
            {
                Domain.AddSubtask(method, _tasks[subtask]);
            }
        }

        private int Facts(string name, (string Key, bool Value)[] facts)
        {
            return Domain.AddConstraint(name, c =>
            {
                foreach (var (key, value) in facts)
                {
                    c.Is(key, WorldValue.FromBool(value));
                }
            });
        }
    }
}
