namespace HtnGraph.Tests.Execution
{
    using HtnGraph.Domain;
    using HtnGraph.Effects;
    using HtnGraph.Execution;
    using HtnGraph.Planning;
    using HtnGraph.World;
    using static AgentTestKit;

    /// <summary>Domains of the partial replanning worked examples.</summary>
    internal static class ReplanDomains
    {
        /// <summary>
        /// Deliver: by_hand = [get_package, carry, drop] (and by_drone = [fly] when asked);
        /// get_package: from_shelf = [go_shelf (shelf_blocked false), pick], from_truck (truck_away false) = [go_truck, pick].
        /// </summary>
        public static CompoundTask Deliver(bool withDrone = false, bool carryNeedsShelf = false, bool shelfInvariant = false)
        {
            var pick = Primitive("pick");
            var getPackage = new CompoundTask("get_package", "Get package");
            getPackage.AddMethod(Method(
                "get_package.from_shelf", null, shelfInvariant ? Is("shelf_lit", true) : null,
                new PrimitiveTask("go_shelf", "go_shelf", "test.go_shelf", new[] { Is("shelf_blocked", false) },
                    new[] { Set("used_shelf", true, EffectType.PlanOnly) }),
                pick));
            getPackage.AddMethod(Method("get_package.from_truck", Is("truck_away", false), null, Primitive("go_truck"), pick));
            var deliver = new CompoundTask("deliver", "Deliver");
            deliver.AddMethod(Method("deliver.by_hand", null, null, getPackage, Primitive("carry", carryNeedsShelf ? Is("used_shelf", true) : null), Primitive("drop")));
            if (withDrone)
            {
                deliver.AddMethod(Method("deliver.by_drone", null, null, Primitive("fly")));
            }

            return deliver;
        }

        public static WorldState DeliverState(bool truckAway = false)
        {
            var state = new WorldState();
            state.Set("shelf_blocked", false);
            state.Set("truck_away", truckAway);
            state.Set("used_shelf", false);
            state.Set("shelf_lit", true);
            return state;
        }

        /// <summary>
        /// Door: through = [prepare, pass, leave]; prepare: already (unlocked true) = [], unlock (unlocked false) = [unlock];
        /// pass: push = [open, enter (jammed false)], kick (unlocked true) = [kick, shove, heave]; leave: go = [exit].
        /// </summary>
        public static CompoundTask Door()
        {
            var prepare = new CompoundTask("prepare", "Prepare");
            prepare.AddMethod(Method("prepare.already", Is("unlocked", true), null));
            prepare.AddMethod(Method("prepare.unlock", Is("unlocked", false), null,
                new PrimitiveTask("unlock", "unlock", "test.unlock", null, new[] { Set("unlocked", true, EffectType.PlanOnly) })));
            var pass = new CompoundTask("pass", "Pass");
            pass.AddMethod(Method("pass.push", null, null, Primitive("open"), Primitive("enter", Is("jammed", false))));
            pass.AddMethod(Method("pass.kick", Is("unlocked", true), null, Primitive("kick"), Primitive("shove"), Primitive("heave")));
            var leave = new CompoundTask("leave", "Leave");
            leave.AddMethod(Method("leave.go", null, null, Primitive("exit")));
            var door = new CompoundTask("door", "Door");
            door.AddMethod(Method("door.through", null, null, prepare, pass, leave));
            return door;
        }

        public static WorldState DoorState(bool unlocked = false)
        {
            var state = new WorldState();
            state.Set("unlocked", unlocked);
            state.Set("jammed", false);
            return state;
        }

        public static Planner Planner(CompoundTask root)
        {
            return new Planner(new HtnGraph.Domain.Domain("replan", "Replan", new[] { root }), new DepthFirstStrategy());
        }

        public static ExecutablePlan PlanFor(Planner planner, CompoundTask root, IReadOnlyWorldState state)
        {
            return ExecutablePlan.FromResult(planner.Plan(new ITask[] { root }, state));
        }
    }
}
