namespace SpikeBench
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using HtnGraph.Conditions;
    using HtnGraph.Domain;
    using HtnGraph.Effects;
    using HtnGraph.World;

    /// <summary>Builds the key-door domain of fixture 01 with the real C# core (as ScenarioDomainFactory does).</summary>
    public static class CoreDomain
    {
        /// <summary>0: data conditions; 1: acquire_key precondition is Constraint.Custom; 2: every method precondition is.</summary>
        public static (Domain Domain, IReadOnlyList<ITask> Roots, WorldState State) Build(int mode)
        {
            PrimitiveTask Prim(string id, (string, bool)[] pre, (string, bool)[] eff) => new PrimitiveTask(
                id, id, "conformance." + id,
                new[] { new Constraint(id + " pre", pre.Select(p => new Condition(p.Item1, ConditionOperator.Equal, p.Item2))) },
                new[] { new EffectSet(id + " effects", EffectType.PlanOnly, eff.Select(e => new Effect(e.Item1, EffectOperator.Set, e.Item2))) });

            var goToKey = Prim("go_to_key", new[] { ("has_key", false) }, new[] { ("at_key", true), ("at_door", false) });
            var pickupKey = Prim("pickup_key", new[] { ("at_key", true), ("has_key", false) }, new[] { ("has_key", true) });
            var goToDoor = Prim("go_to_door", new[] { ("has_key", true), ("door_open", false) }, new[] { ("at_door", true), ("at_key", false) });
            var openDoor = Prim("open_door", new[] { ("at_door", true), ("has_key", true), ("door_open", false) }, new[] { ("door_open", true) });
            var goToGoal = Prim("go_to_goal", new[] { ("door_open", true), ("done", false) }, new[] { ("done", true), ("at_door", false) });

            var escape = new CompoundTask("escape", "escape");
            var ensureHasKey = new CompoundTask("ensure_has_key", "ensure_has_key");
            var ensureDoorOpen = new CompoundTask("ensure_door_open", "ensure_door_open");

            Method M(string id, (string, bool)[] pre, params ITask[] subtasks)
            {
                var custom = mode == 2 || (mode == 1 && id == "ensure_has_key.acquire_key");
                Constraint constraint;
                if (custom)
                {
                    var keys = pre.Select(p => p.Item1).ToArray();
                    var expected = pre.Select(p => p.Item2).ToArray();
                    constraint = Constraint.Custom(id + " pre", state =>
                    {
                        for (var i = 0; i < keys.Length; i++)
                        {
                            if (!state.TryGetValue(keys[i], out var v) || v.Kind != WorldValueKind.Bool || v.AsBool() != expected[i])
                            {
                                return false;
                            }
                        }

                        return true;
                    });
                }
                else
                {
                    constraint = new Constraint(id + " pre", pre.Select(p => new Condition(p.Item1, ConditionOperator.Equal, p.Item2)));
                }

                return new Method(id, id, new[] { constraint }, subtasks);
            }

            escape.AddMethod(M("escape.exit_through_open_door", new[] { ("done", false), ("door_open", true) }, goToGoal));
            escape.AddMethod(M("escape.prepare_and_exit", new[] { ("done", false), ("door_open", false) }, ensureHasKey, ensureDoorOpen, goToGoal));
            ensureHasKey.AddMethod(M("ensure_has_key.already_has_key", new[] { ("has_key", true) }));
            ensureHasKey.AddMethod(M("ensure_has_key.acquire_key", new[] { ("has_key", false) }, goToKey, pickupKey));
            ensureDoorOpen.AddMethod(M("ensure_door_open.already_open", new[] { ("door_open", true) }));
            ensureDoorOpen.AddMethod(M("ensure_door_open.open_door", new[] { ("door_open", false), ("has_key", true) }, goToDoor, openDoor));

            var domain = new Domain("conformance", "key_door", new[] { escape, ensureHasKey, ensureDoorOpen });
            var state = new WorldState(new[]
            {
                new KeyValuePair<string, WorldValue>("has_key", false),
                new KeyValuePair<string, WorldValue>("at_key", false),
                new KeyValuePair<string, WorldValue>("at_door", false),
                new KeyValuePair<string, WorldValue>("door_open", false),
                new KeyValuePair<string, WorldValue>("done", false),
            });
            return (domain, new ITask[] { escape }, state);
        }
    }
}
