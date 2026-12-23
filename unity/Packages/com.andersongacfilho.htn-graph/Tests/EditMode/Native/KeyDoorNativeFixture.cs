namespace HtnGraph.Tests.Native
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using HtnGraph.Effects;
    using HtnGraph.Native;
    using HtnGraph.World;

    /// <summary>
    /// Conformance fixture 01-key-door-single-plan built through the native adapter's builder: domain
    /// and expected plan transcribed from <c>conformance/fixtures/01-key-door-single-plan.json</c>, each
    /// precondition list an inline constraint and each effect list an inline effect set.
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

        private static readonly (string Id, (string Key, bool Value)[] Pre, (string Key, bool Value)[] Eff)[] Primitives =
        {
            ("go_to_key", new[] { ("has_key", false) }, new[] { ("at_key", true), ("at_door", false) }),
            ("pickup_key", new[] { ("at_key", true), ("has_key", false) }, new[] { ("has_key", true) }),
            ("go_to_door", new[] { ("has_key", true), ("door_open", false) }, new[] { ("at_door", true), ("at_key", false) }),
            ("open_door", new[] { ("at_door", true), ("has_key", true), ("door_open", false) }, new[] { ("door_open", true) }),
            ("go_to_goal", new[] { ("door_open", true), ("done", false) }, new[] { ("done", true), ("at_door", false) }),
        };

        private readonly Dictionary<string, int> _keys = new Dictionary<string, int>();
        private readonly HashSet<string> _declared = new HashSet<string>();

        /// <summary>Builds the domain through <see cref="NativeDomainBuilder"/>; with <paramref name="acquireKey"/>, the
        /// precondition of <c>ensure_has_key.acquire_key</c> is that free logic instead of <c>has_key = false</c>.</summary>
        public KeyDoorNativeFixture(Func<NativeStateView, bool> acquireKey = null)
        {
            using var builder = new NativeDomainBuilder("Key Door", "key_door");
            foreach (var key in Keys)
            {
                _keys[key] = builder.InternKey(key);
            }

            if (acquireKey != null)
            {
                builder.AddCustomConstraint("ensure_has_key.acquire_key pre", acquireKey);
            }

            var compounds = new Dictionary<string, NativeCompoundBuilder>();
            foreach (var compound in new[] { "escape", "ensure_has_key", "ensure_door_open" })
            {
                compounds[compound] = builder.Compound(compound, compound);
            }

            void Method(string id, (string Key, bool Value)[] pre, params string[] subtasks)
            {
                var method = compounds[id.Substring(0, id.IndexOf('.'))].Method(id, id);
                if (acquireKey != null && id == "ensure_has_key.acquire_key")
                {
                    method.Condition(id + " pre");
                }
                else
                {
                    method.Condition(id + " pre", c => Facts(c, pre));
                }

                foreach (var subtask in subtasks)
                {
                    Subtask(method, compounds, subtask);
                }
            }

            Method("escape.exit_through_open_door", new[] { ("done", false), ("door_open", true) }, "go_to_goal");
            Method("escape.prepare_and_exit", new[] { ("done", false), ("door_open", false) }, "ensure_has_key", "ensure_door_open", "go_to_goal");
            Method("ensure_has_key.already_has_key", new[] { ("has_key", true) });
            Method("ensure_has_key.acquire_key", new[] { ("has_key", false) }, "go_to_key", "pickup_key");
            Method("ensure_door_open.already_open", new[] { ("door_open", true) });
            Method("ensure_door_open.open_door", new[] { ("door_open", false), ("has_key", true) }, "go_to_door", "open_door");
            Domain = builder.Build();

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
        public NativeTaskRef[] Roots => new[] { NativeTasks.Compound(Domain, "escape") };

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
            return Planner.Tasks.Select(Domain.PrimitiveId).ToArray();
        }

        /// <summary>The last plan's records as "method compound [start,end) depth".</summary>
        public string[] RecordTexts()
        {
            return Planner.Records
                .Select(r => Domain.MethodId(r.Method) + " " + Domain.CompoundId(r.Compound) + " [" + r.Start + "," + r.End + ") " + r.Depth)
                .ToArray();
        }

        /// <summary>Disposes the planner, state and domain, in that order.</summary>
        public void Dispose()
        {
            Planner.Dispose();
            State.Dispose();
            Domain.Dispose();
        }

        private static void Facts(NativeConditionListBuilder conditions, (string Key, bool Value)[] facts)
        {
            foreach (var (key, value) in facts)
            {
                conditions.Is(key, WorldValue.FromBool(value));
            }
        }

        // A compound is called; a primitive is declared at its first use and reused after.
        private void Subtask(NativeMethodBuilder method, Dictionary<string, NativeCompoundBuilder> compounds, string id)
        {
            if (compounds.ContainsKey(id))
            {
                method.Call(id);
                return;
            }

            if (!_declared.Add(id))
            {
                method.UsePrimitive(id);
                return;
            }

            var spec = Primitives.Single(p => p.Id == id);
            method.Action(id, id)
                .Do("demo." + id)
                .Condition(id + " pre", c => Facts(c, spec.Pre))
                .Effect(id + " eff", EffectType.PlanOnly, e =>
                {
                    foreach (var (key, value) in spec.Eff)
                    {
                        e.Set(key, WorldValue.FromBool(value));
                    }
                });
        }
    }
}
