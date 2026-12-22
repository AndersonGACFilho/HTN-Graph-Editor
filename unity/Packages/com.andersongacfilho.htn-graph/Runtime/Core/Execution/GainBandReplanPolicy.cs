namespace HtnGraph.Execution
{
    using System;
    using System.Globalization;
    using HtnGraph.Cost;

    /// <summary>Replans only if the alternative plan improves the scalarized cost by more than a margin.</summary>
    public sealed class GainBandReplanPolicy : IReplanPolicy
    {
        private readonly PlanCostCalculator _calculator;

        /// <summary>Creates the policy.</summary>
        /// <param name="costModel">Agent cost model; its scalarizer must be scalar-valued.</param>
        /// <param name="minimumGain">Required improvement in scalarized cost units; finite and non-negative.</param>
        /// <exception cref="ArgumentNullException">costModel is null.</exception>
        /// <exception cref="ArgumentException">The scalarizer is not an IScalarValueScalarizer.</exception>
        /// <exception cref="ArgumentOutOfRangeException">minimumGain is negative or not finite.</exception>
        public GainBandReplanPolicy(CostModel costModel, double minimumGain)
        {
            CostModel = costModel ?? throw new ArgumentNullException(nameof(costModel));
            if (!(costModel.Scalarizer is IScalarValueScalarizer))
            {
                throw new ArgumentException("The gain-band policy needs a scalar-valued scalarizer; '" + costModel.Scalarizer.Name + "' is not.", nameof(costModel));
            }

            if (double.IsNaN(minimumGain) || double.IsInfinity(minimumGain) || minimumGain < 0)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(minimumGain), minimumGain, "Minimum gain must be finite and non-negative, got " + minimumGain.ToString("R", CultureInfo.InvariantCulture) + ".");
            }

            MinimumGain = minimumGain;
            _calculator = new PlanCostCalculator(costModel.Objectives);
            LastComparison = (double.NaN, double.NaN);
        }

        /// <summary>The agent's cost model.</summary>
        public CostModel CostModel { get; }

        /// <summary>Required improvement in scalarized cost units.</summary>
        public double MinimumGain { get; }

        /// <summary>Scalarized cost of continuing and of the candidate at the last decision; NaN when not computed.</summary>
        public (double Continue, double Candidate) LastComparison { get; private set; }

        /// <inheritdoc/>
        public ReplanDecision ShouldReplan(ReplanPolicyContext context)
        {
            if (context == null)
            {
                throw new ArgumentNullException(nameof(context));
            }

            var continueCost = Scalar(context.CurrentPlan, context);
            var candidate = context.GetCandidate();
            if (candidate == null)
            {
                LastComparison = (continueCost, double.NaN);
                context.Explain("no alternative plan");
                return ReplanDecision.Continue;
            }

            var candidateCost = Scalar(candidate.Plan, context);
            LastComparison = (continueCost, candidateCost);
            var gain = continueCost - candidateCost;
            var text = gain.ToString("R", CultureInfo.InvariantCulture);
            if (gain > MinimumGain)
            {
                context.Explain("gain " + text + " above band " + MinimumGain.ToString("R", CultureInfo.InvariantCulture));
                return ReplanDecision.Replan;
            }

            context.Explain("gain " + text + " within band " + MinimumGain.ToString("R", CultureInfo.InvariantCulture));
            return ReplanDecision.Continue;
        }

        /// <inheritdoc/>
        public void Reset()
        {
            LastComparison = (double.NaN, double.NaN);
        }

        private double Scalar(ExecutablePlan plan, ReplanPolicyContext context)
        {
            CostModel.TryScalarize(_calculator.Calculate(plan.RemainingTasks, context.CurrentState).Total, out var value);
            return value;
        }
    }
}
