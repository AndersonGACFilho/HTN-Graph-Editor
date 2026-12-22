namespace HtnGraph.Demo.Tests
{
    using System.Collections.Generic;
    using System.Linq;
    using HtnGraph.Cost;
    using HtnGraph.Domain;
    using HtnGraph.Execution;
    using HtnGraph.Hddl;
    using HtnGraph.Planning;
    using HtnGraph.Preferences;
    using HtnGraph.World;
    using NUnit.Framework;
    using UnityEngine;

    /// <summary>Tests of the courier domain (#40).</summary>
    public class CourierDomainTests
    {
        private readonly List<Object> _created = new List<Object>();

        /// <summary>Destroys the domain sources.</summary>
        [TearDown]
        public void TearDown()
        {
            foreach (var created in _created)
            {
                Object.DestroyImmediate(created);
            }

            _created.Clear();
        }

        /// <summary>The aggressive profile {time 3, risk 1} takes the short hazard route.</summary>
        [Test]
        public void Plan_AggressivePreference_ChoosesViaHazard()
        {
            Assert.That(Route(CourierPreferences.Aggressive(), State()), Is.EqualTo("reach_dropoff.via_hazard"));
        }

        /// <summary>The cautious fallback {risk 3, time 1} takes door A.</summary>
        [Test]
        public void Plan_CautiousPreference_ChoosesViaDoorA()
        {
            Assert.That(Route(CourierPreferences.Cautious(), State()), Is.EqualTo("reach_dropoff.via_door_a"));
        }

        /// <summary>Below the charged level recharge goes to the charger.</summary>
        [Test]
        public void Plan_LowBattery_ChoosesRechargeGoCharger()
        {
            var state = State();
            state.Set(CourierFacts.Battery, 20.0);
            var plan = Planner(CourierPreferences.Cautious(), state).Plan(Roots("recharge", "deliver"), state);

            Assert.That(plan.Decompositions.Single(d => d.CompoundTask.Id == "recharge").Method.Id, Is.EqualTo("recharge.go_charger"));
        }

        /// <summary>Closing door A while walking to it repairs the plan partially.</summary>
        [Test]
        public void Tick_DoorAClosedMidRoute_ReplansPartially()
        {
            Assert.That(CloseDoorMidRoute().Scope, Is.EqualTo(ReplanScope.Partial));
        }

        /// <summary>Only reach_dropoff is redecomposed, so the crate is not fetched again.</summary>
        [Test]
        public void Tick_DoorAClosedMidRoute_RedecomposesOnlyReachDropoff()
        {
            Assert.That(CloseDoorMidRoute().TargetCompoundId, Is.EqualTo("reach_dropoff"));
        }

        /// <summary>The HDDL round trip keeps the method order.</summary>
        [Test]
        public void HddlRoundTrip_CourierDomain_PreservesMethodOrder()
        {
            var original = Source().Domain;

            Assert.That(RoundTrip(original).Methods.Select(m => m.Id), Is.EqualTo(original.Methods.Select(m => m.Id)));
        }

        /// <summary>The HDDL round trip keeps the action ids, so actions re-bind.</summary>
        [Test]
        public void HddlRoundTrip_CourierDomain_PreservesActionIds()
        {
            var original = Source().Domain;

            Assert.That(ActionIds(RoundTrip(original)), Is.EqualTo(ActionIds(original)));
        }

        private static WorldState State()
        {
            var state = new WorldState();
            state.Set(CourierFacts.Battery, 100.0);
            state.Set(CourierFacts.DoorAOpen, true);
            state.Set(CourierFacts.AreaCalm, true);
            state.Set(CourierFacts.HasCrate, false);
            state.Set(CourierFacts.TimeSpent, 0);
            state.Set(CourierFacts.RiskTaken, 0);
            state.Set(CourierFacts.Delivered, 0);
            return state;
        }

        private static Domain RoundTrip(Domain domain)
        {
            return new HddlImporter().ImportDomain(new HddlExporter().ExportDomain(domain).Text).Domain;
        }

        private static List<string> ActionIds(Domain domain)
        {
            return domain.Primitives.OrderBy(p => p.Id, System.StringComparer.Ordinal).Select(p => p.Id + "=" + p.ActionId).ToList();
        }

        private CourierDomainSource Source()
        {
            var source = ScriptableObject.CreateInstance<CourierDomainSource>();
            _created.Add(source);
            return source;
        }

        private ITask[] Roots(params string[] ids)
        {
            var source = _created.OfType<CourierDomainSource>().Last();
            return ids.Select(id => (ITask)source.FindCompoundTask(id)).ToArray();
        }

        private Planner Planner(IPreferenceSource preferences, WorldState state)
        {
            var domain = Source().Domain;
            var tracker = new PreferenceTracker(preferences, CourierObjectives.Create(), state, new ExternalSignals());
            return new Planner(domain, new CostOrderedStrategy(new CostModel(CourierObjectives.Create(), new WeightedSumScalarizer(), tracker)));
        }

        private string Route(IPreferenceSource preferences, WorldState state)
        {
            var plan = Planner(preferences, state).Plan(Roots("deliver"), state);
            return plan.Decompositions.Single(d => d.CompoundTask.Id == "reach_dropoff").Method.Id;
        }

        /// <summary>Tick 1 takes the crate (the sensor then reports has_crate), tick 2 starts walking to door A, then the door closes; returns tick 3's replan.</summary>
        private ReplanRecord CloseDoorMidRoute()
        {
            var state = State();
            var planner = Planner(CourierPreferences.Cautious(), state);
            var registry = new ActionRegistry();
            foreach (var primitive in planner.Domain.Primitives)
            {
                var done = primitive.Id == "get_crate";
                registry.Register(primitive.ActionId, () => new StubAction(done));
            }

            var agent = new HtnAgent(planner, registry, new AgentContext("courier", state, new System.Random(0)), Roots("deliver"));
            agent.Tick();
            agent.Blackboard.Set(CourierFacts.HasCrate, true);
            agent.Tick();
            agent.Blackboard.Set(CourierFacts.DoorAOpen, false);
            return agent.Tick().Replan;
        }

        private sealed class StubAction : HtnAction
        {
            private readonly bool _succeeds;

            public StubAction(bool succeeds)
            {
                _succeeds = succeeds;
            }

            public override TaskStatus Tick(AgentContext context)
            {
                return _succeeds ? TaskStatus.Success : TaskStatus.Running;
            }
        }
    }
}
