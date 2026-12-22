namespace HtnGraph.Demo
{
    using System;
    using HtnGraph.Demo.Robots;
    using HtnGraph.Domain;
    using HtnGraph.Effects;
    using HtnGraph.Execution;
    using HtnGraph.Unity;
    using UnityEngine;

    /// <summary>Code domain source of the courier demo (a DomainSource of #26; asset "Courier Domain.asset").</summary>
    [CreateAssetMenu(menuName = "HTN Graph Demo/Courier Domain")]
    public sealed class CourierDomainSource : DomainSource
    {
        /// <summary>Id prefix of the courier's actions.</summary>
        public const string ActionPrefix = "demo.courier.";

        /// <summary>Path steps of each leg; time and battery effects follow them.</summary>
        public const int CrateSteps = 4;

        /// <summary>Steps to the hazard gate.</summary>
        public const int HazardGateSteps = 3;

        /// <summary>Steps across the hazard strip.</summary>
        public const int HazardCrossSteps = 2;

        /// <summary>Hazard cells crossed on the hazard strip.</summary>
        public const int HazardCells = 3;

        /// <summary>Steps to door A.</summary>
        public const int DoorASteps = 6;

        /// <summary>Steps to door B (the long detour).</summary>
        public const int DoorBSteps = 10;

        /// <summary>Steps through a door.</summary>
        public const int PassSteps = 1;

        /// <summary>Steps from any route's end to the dropoff.</summary>
        public const int DropoffSteps = 4;

        /// <summary>Steps to the charger.</summary>
        public const int ChargerSteps = 5;

        /// <inheritdoc/>
        public override void RegisterActions(ActionRegistry registry)
        {
            base.RegisterActions(registry);
            Register(registry, "get_crate", () => new CourierArriveAction(s => s.Crate, services => services.PickCrate()));
            Register(registry, "move_to_hazard_gate", () => new CourierArriveAction(s => s.HazardGate));
            Register(registry, "cross_hazard", () => new CourierArriveAction(s => s.HazardExit));
            Register(registry, "move_to_door_a", () => new CourierArriveAction(s => s.DoorA));
            Register(registry, "pass_door_a", () => new CourierArriveAction(s => s.DoorAExit));
            Register(registry, "move_to_door_b", () => new CourierArriveAction(s => s.DoorB));
            Register(registry, "pass_door_b", () => new CourierArriveAction(s => s.DoorBExit));
            Register(registry, "move_to_dropoff", () => new CourierArriveAction(s => s.Dropoff));
            Register(registry, "drop_crate", () => new CourierArriveAction(s => s.Dropoff, services => services.DropCrate()));
            Register(registry, "move_to_charger", () => new NavigateAction(RobotTargets.StationDock, 0.5f));
        }

        /// <inheritdoc/>
        protected override Domain BuildDomain()
        {
            var builder = CreateBuilder("courier");
            var deliver = builder.Compound("deliver").Method("standard", "deliver.standard");
            Leg(deliver.Action("get_crate", "get_crate"), "get_crate", CrateSteps, 0).Effect("Crate taken", EffectType.PlanOnly, e => e.Set(CourierFacts.HasCrate, true)).End();
            deliver.Call("reach_dropoff");
            Leg(deliver.Action("drop_crate", "drop_crate"), "drop_crate", 0, 0)
                .Condition("Carrying", c => c.Is(CourierFacts.HasCrate, true))
                .Effect("Crate dropped", EffectType.PlanOnly, e => e.Set(CourierFacts.HasCrate, false).Add(CourierFacts.Delivered, 1, 0)).End();

            var reach = builder.Compound("reach_dropoff");
            var hazard = reach.Method("via_hazard", "reach_dropoff.via_hazard");
            Leg(hazard.Action("move_to_hazard_gate", "move_to_hazard_gate"), "move_to_hazard_gate", HazardGateSteps, 0).End();
            Leg(hazard.Action("cross_hazard", "cross_hazard"), "cross_hazard", HazardCrossSteps, HazardCells).End();
            Leg(hazard.Action("move_to_dropoff", "move_to_dropoff"), "move_to_dropoff", DropoffSteps, 0).End();
            var doorA = reach.Method("via_door_a", "reach_dropoff.via_door_a")
                .Condition("Door A open", c => c.Is(CourierFacts.DoorAOpen, true))
                .Invariant("Area calm", c => c.Is(CourierFacts.AreaCalm, true));
            Leg(doorA.Action("move_to_door_a", "move_to_door_a"), "move_to_door_a", DoorASteps, 0).End();
            Leg(doorA.Action("pass_door_a", "pass_door_a"), "pass_door_a", PassSteps, 0).Condition("Door A open").End();
            doorA.UsePrimitive("move_to_dropoff");
            var doorB = reach.Method("via_door_b", "reach_dropoff.via_door_b");
            Leg(doorB.Action("move_to_door_b", "move_to_door_b"), "move_to_door_b", DoorBSteps, 0).End();
            Leg(doorB.Action("pass_door_b", "pass_door_b"), "pass_door_b", PassSteps, 0).End();
            doorB.UsePrimitive("move_to_dropoff");

            var recharge = builder.Compound("recharge");
            recharge.Method("already_charged", "recharge.already_charged").Condition("Charged", c => c.GreaterOrEqual(CourierFacts.Battery, CourierFacts.ChargedLevel));
            var charger = recharge.Method("go_charger", "recharge.go_charger");
            Leg(charger.Action("move_to_charger", "move_to_charger"), "move_to_charger", ChargerSteps, 0).End();
            charger.Action("charge", "charge").Do(RobotActionIds.Charge)
                .Effect("Charged", EffectType.PlanOnly, e => e.Set(CourierFacts.Battery, 100.0)).End();
            return builder.Build();
        }

        /// <summary>Binds the primitive to its courier action and predicts time, risk and battery for <paramref name="steps"/> steps.</summary>
        private static PrimitiveBuilder Leg(PrimitiveBuilder primitive, string id, int steps, int hazardCells)
        {
            primitive.Do(ActionPrefix + id);
            if (steps == 0 && hazardCells == 0)
            {
                return primitive;
            }

            return primitive.Effect(id + " cost", EffectType.PlanOnly, e =>
            {
                e.Add(CourierFacts.TimeSpent, steps, 0).Subtract(CourierFacts.Battery, steps * CourierFacts.DrainPerStep, 100.0);
                if (hazardCells > 0)
                {
                    e.Add(CourierFacts.RiskTaken, hazardCells, 0);
                }
            });
        }

        private static void Register(ActionRegistry registry, string primitiveId, Func<HtnAction> create)
        {
            if (!registry.Contains(ActionPrefix + primitiveId))
            {
                registry.Register(ActionPrefix + primitiveId, create);
            }
        }
    }
}
