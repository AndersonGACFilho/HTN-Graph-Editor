namespace HtnGraph.Tests.Execution
{
    using System;
    using HtnGraph;
    using HtnGraph.Cost;
    using HtnGraph.Domain;
    using HtnGraph.Effects;
    using HtnGraph.Execution;
    using HtnGraph.World;
    using NUnit.Framework;

    /// <summary>Tests of the gain-band replan policy.</summary>
    public class GainBandReplanPolicyTests
    {
        private static readonly ObjectiveSet Time = new ObjectiveSet(new IObjective[] { new DeltaObjective("time", "time", 1) });

        /// <summary>Without an alternative plan the agent continues.</summary>
        [Test]
        public void ShouldReplan_NoCandidate_ReturnsContinue()
        {
            Assert.That(Policy(1.0).ShouldReplan(Context(10, null)), Is.EqualTo(ReplanDecision.Continue));
        }

        /// <summary>A gain of 0.5 within a band of 1 continues.</summary>
        [Test]
        public void ShouldReplan_GainWithinBand_ReturnsContinue()
        {
            Assert.That(Policy(1.0).ShouldReplan(Context(10, 9.5)), Is.EqualTo(ReplanDecision.Continue));
        }

        /// <summary>A gain of 2 above a band of 1 replans.</summary>
        [Test]
        public void ShouldReplan_GainAboveBand_ReturnsReplan()
        {
            Assert.That(Policy(1.0).ShouldReplan(Context(10, 8)), Is.EqualTo(ReplanDecision.Replan));
        }

        /// <summary>A fact the objective needs but the state lacks is an error, never a zero.</summary>
        [Test]
        public void ShouldReplan_ObjectiveMissingFact_ThrowsObjectiveEvaluationException()
        {
            var context = new ReplanPolicyContext(null, 1, Plan(10), new WorldState(), () => new ReplanCandidate(Plan(8), ReplanScope.Full));

            Assert.Throws<ObjectiveEvaluationException>(() => Policy(1.0).ShouldReplan(context));
        }

        /// <summary>The lexicographic order has no scalar value.</summary>
        [Test]
        public void Constructor_LexicographicScalarizer_ThrowsArgumentException()
        {
            Assert.That(
                () => new GainBandReplanPolicy(new CostModel(Time, new LexicographicScalarizer(), new FixedPreference(PreferenceWeights.Uniform(1))), 1.0),
                Throws.ArgumentException.With.Message.StartsWith("The gain-band policy needs a scalar-valued scalarizer; 'Lexicographic' is not."));
        }

        /// <summary>A negative gain is rejected.</summary>
        [Test]
        public void Constructor_NegativeGain_ThrowsArgumentOutOfRange()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => Policy(-1.0));
        }

        private static GainBandReplanPolicy Policy(double gain)
        {
            return new GainBandReplanPolicy(new CostModel(Time, new WeightedSumScalarizer(), new FixedPreference(PreferenceWeights.Uniform(1))), gain);
        }

        private static ReplanPolicyContext Context(double continueTime, double? candidateTime)
        {
            var state = new WorldState();
            state.Set("time", 0);
            return new ReplanPolicyContext(null, 1, Plan(continueTime), state,
                () => candidateTime.HasValue ? new ReplanCandidate(Plan(candidateTime.Value), ReplanScope.Full) : null);
        }

        private static ExecutablePlan Plan(double time)
        {
            var step = new PrimitiveTask("step", "step", "test.step", null,
                new[] { new EffectSet("step", EffectType.PlanOnly, new Effect("time", EffectOperator.Set, time)) });
            return new ExecutablePlan(new[] { step }, new HtnGraph.Planning.MethodDecomposition[0]);
        }
    }
}
