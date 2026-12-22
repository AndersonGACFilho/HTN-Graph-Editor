namespace HtnGraph.Tests.Planning
{
    using System.Collections.Generic;
    using System.Linq;
    using HtnGraph.Conditions;
    using HtnGraph.Domain;
    using HtnGraph.Effects;
    using HtnGraph.World;

    /// <summary>Small domains for the planning tests, built with the model constructors.</summary>
    internal static class TestDomains
    {
        /// <summary>One compound "pick" with methods pick.m0 ... pick.m(n-1), each calling one primitive.</summary>
        public static CompoundTask CompoundWithMethods(int count)
        {
            var compound = new CompoundTask("pick", "Pick");
            for (var i = 0; i < count; i++)
            {
                var primitive = new PrimitiveTask("step" + i, "Step " + i, "test.step");
                compound.AddMethod(new Method("pick.m" + i, "M" + i, new Constraint[0], new ITask[] { primitive }));
            }

            return compound;
        }

        public static IReadOnlyList<Method> Methods(CompoundTask compound)
        {
            return compound.Methods.ToList();
        }

        /// <summary>The key-door domain of conformance case 1: escape = ensure key, ensure door, go to goal.</summary>
        public static HtnGraph.Domain.Domain KeyDoor()
        {
            var goToKey = Primitive("go_to_key");
            var pickupKey = Primitive("pickup_key", effects: Set("has_key", true));
            var goToDoor = Primitive("go_to_door");
            var openDoor = Primitive("open_door", Is("has_key", true), Set("door_open", true));
            var goToGoal = Primitive("go_to_goal", Is("door_open", true), Set("at_goal", true));

            var ensureHasKey = new CompoundTask("ensure_has_key", "Ensure has key");
            ensureHasKey.AddMethod(Method("ensure_has_key.already_has_key", Is("has_key", true)));
            ensureHasKey.AddMethod(Method("ensure_has_key.acquire_key", Is("has_key", false), goToKey, pickupKey));
            var ensureDoorOpen = new CompoundTask("ensure_door_open", "Ensure door open");
            ensureDoorOpen.AddMethod(Method("ensure_door_open.already_open", Is("door_open", true)));
            ensureDoorOpen.AddMethod(Method("ensure_door_open.open_door", Is("door_open", false), goToDoor, openDoor));
            var escape = new CompoundTask("escape", "Escape");
            escape.AddMethod(Method("escape.prepare_and_exit", null, ensureHasKey, ensureDoorOpen, goToGoal));
            return new HtnGraph.Domain.Domain("key_door", "Key door", new[] { escape });
        }

        public static WorldState KeyDoorState()
        {
            return State(("has_key", false), ("door_open", false), ("at_goal", false));
        }

        /// <summary>A compound "loop" whose only method is [step, loop].</summary>
        public static HtnGraph.Domain.Domain Loop()
        {
            var loop = new CompoundTask("loop", "Loop");
            loop.AddMethod(Method("loop.again", null, Primitive("step"), loop));
            return new HtnGraph.Domain.Domain("loop", "Loop", new[] { loop });
        }

        /// <summary>A counter loop: count while counter &lt; limit, stop when it reaches it.</summary>
        public static HtnGraph.Domain.Domain CounterLoop()
        {
            var count = new CompoundTask("count", "Count");
            var step = Primitive("step", effects: new EffectSet("Increment", EffectType.PlanOnly, new Effect("counter", EffectOperator.Add, 1)));
            count.AddMethod(Method("count.stop", Constraint.Named("Reached", c => c.GreaterOrEqual("counter", 5))));
            count.AddMethod(Method("count.again", Constraint.Named("Below", c => c.Less("counter", 5)), step, count));
            return new HtnGraph.Domain.Domain("counter", "Counter", new[] { count });
        }

        public static PrimitiveTask Primitive(string id, Constraint precondition = null, EffectSet effects = null)
        {
            return new PrimitiveTask(
                id,
                id,
                "test." + id,
                precondition == null ? null : new[] { precondition },
                effects == null ? null : new[] { effects });
        }

        public static Method Method(string id, Constraint precondition, params ITask[] subtasks)
        {
            return new Method(id, id, precondition == null ? new Constraint[0] : new[] { precondition }, subtasks);
        }

        public static Constraint Is(string key, WorldValue value)
        {
            return Constraint.Named(key + " is " + value, c => c.Is(key, value));
        }

        public static EffectSet Set(string key, WorldValue value)
        {
            return new EffectSet("Set " + key + " " + value, EffectType.PlanOnly, new Effect(key, EffectOperator.Set, value));
        }

        public static WorldState State(params (string Key, WorldValue Value)[] entries)
        {
            var state = new WorldState();
            foreach (var (key, value) in entries)
            {
                state.Set(key, value);
            }

            return state;
        }
    }
}
