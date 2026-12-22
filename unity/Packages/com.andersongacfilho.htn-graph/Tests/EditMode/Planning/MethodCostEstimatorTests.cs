namespace HtnGraph.Tests.Planning
{
    using HtnGraph;
    using HtnGraph.Conditions;
    using HtnGraph.Cost;
    using HtnGraph.Domain;
    using HtnGraph.Effects;
    using HtnGraph.Planning;
    using NUnit.Framework;
    using static CostTestDomains;

    /// <summary>Tests of the bounded cost lookahead.</summary>
    public class MethodCostEstimatorTests
    {
        /// <summary>Two primitives add their costs.</summary>
        [Test]
        public void Estimate_TwoPrimitives_SumsTheirCosts()
        {
            var estimate = Estimator().Estimate(Method("m.two", null, Step("a", 1, 2), Step("b", 3, 4)), Start());

            Assert.That(estimate.Cost.ToArray(), Is.EqualTo(new[] { 4.0, 6.0 }));
        }

        /// <summary>The second primitive is measured on the state the first produced.</summary>
        [Test]
        public void Estimate_SecondPrimitiveReadsFirstEffect_MeasuredOnUpdatedState()
        {
            var arm = new PrimitiveTask("arm", "arm", "test.arm", null, new[] { new EffectSet("arm", EffectType.PlanOnly, new Effect("armed", EffectOperator.Set, true)) });
            var strike = Step("strike", 1, 1, Constraint.Named("armed", c => c.Is("armed", true)));
            var state = Start();
            state.Set("armed", false);

            Assert.That(Estimator().Estimate(Method("m.attack", null, arm, strike), state).Kind, Is.EqualTo(MethodCostEstimateKind.Complete));
        }

        /// <summary>A primitive whose preconditions fail makes the estimate infeasible.</summary>
        [Test]
        public void Estimate_InfeasiblePrimitive_ReturnsInfeasible()
        {
            Assert.That(Estimator().Estimate(Method("m.blocked", null, Step("blocked", 1, 1, Never())), Start()).Kind, Is.EqualTo(MethodCostEstimateKind.Infeasible));
        }

        /// <summary>A method without subtasks is complete at zero.</summary>
        [Test]
        public void Estimate_EmptyMethod_ReturnsCompleteZero()
        {
            var estimate = Estimator().Estimate(Method("m.empty", null), Start());

            Assert.That((estimate.Kind, estimate.Cost), Is.EqualTo((MethodCostEstimateKind.Complete, CostVector.Zero(2))));
        }

        /// <summary>A nested compound whose first method fails uses its second.</summary>
        [Test]
        public void Estimate_NestedCompoundFirstMethodFails_UsesSecondMethod()
        {
            var nested = new CompoundTask("nested", "Nested");
            nested.AddMethod(Method("nested.first", null, Step("blocked", 9, 9, Never())));
            nested.AddMethod(Method("nested.second", null, Step("ok", 1, 2)));

            Assert.That(Estimator().Estimate(Method("m.outer", null, nested), Start()).Cost.ToArray(), Is.EqualTo(new[] { 1.0, 2.0 }));
        }

        /// <summary>A compound deeper than the lookahead gives a partial estimate of the prefix.</summary>
        [Test]
        public void Estimate_NestedCompoundBeyondMaxDepth_ReturnsPartial()
        {
            var nested = new CompoundTask("nested", "Nested");
            nested.AddMethod(Method("nested.only", null, Step("later", 5, 5)));
            var estimate = Estimator(new CostLookaheadOptions(maxDepth: 0)).Estimate(Method("m.outer", null, Step("first", 1, 1), nested, Step("after", 7, 7)), Start());

            Assert.That((estimate.Kind, estimate.Cost), Is.EqualTo((MethodCostEstimateKind.Partial, new CostVector(new[] { 1.0, 1.0 }))));
        }

        /// <summary>Running out of expansions gives a partial estimate.</summary>
        [Test]
        public void Estimate_ExpansionBudgetSpent_ReturnsPartial()
        {
            var nested = new CompoundTask("nested", "Nested");
            nested.AddMethod(Method("nested.first", null, Step("blocked", 9, 9, Never())));
            nested.AddMethod(Method("nested.second", null, Step("ok", 1, 2)));

            Assert.That(Estimator(new CostLookaheadOptions(maxExpansions: 1)).Estimate(Method("m.outer", null, nested), Start()).Kind, Is.EqualTo(MethodCostEstimateKind.Partial));
        }

        /// <summary>The scratch state is left as it was.</summary>
        [Test]
        public void Estimate_AfterCall_ScratchStateUnchanged()
        {
            var state = Start();
            Estimator().Estimate(Method("m.two", null, Step("a", 1, 2), Step("b", 3, 4)), state);

            Assert.That(state.ContentEquals(Start()), Is.True);
        }

        /// <summary>An effect that throws still leaves the scratch state as it was.</summary>
        [Test]
        public void Estimate_EffectThrows_ScratchStateUnchanged()
        {
            var state = Start();
            var broken = new PrimitiveTask("broken", "broken", "test.broken", null, new[] { new EffectSet("broken", EffectType.PlanOnly, new Effect("fuel", EffectOperator.Subtract, 1)) });
            try
            {
                Estimator().Estimate(Method("m.broken", null, Step("a", 1, 2), broken), state);
            }
            catch (MissingWorldKeyException)
            {
            }

            Assert.That(state.ContentEquals(Start()), Is.True);
        }

        private static MethodCostEstimator Estimator(CostLookaheadOptions options = null)
        {
            return new MethodCostEstimator(new PrimitiveCostEstimator(TimeAndRisk), options);
        }
    }
}
