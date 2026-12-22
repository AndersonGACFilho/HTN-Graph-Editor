namespace HtnGraph.Tests.Cost
{
    using HtnGraph.Cost;

    /// <summary>The worked example: objectives (time, risk), plan A (4, 1), plan B (2, 3).</summary>
    internal static class ScalarizationTestData
    {
        public static readonly CostVector PlanA = new CostVector(new[] { 4.0, 1.0 });
        public static readonly CostVector PlanB = new CostVector(new[] { 2.0, 3.0 });
        public static readonly PreferenceWeights Cautious = PreferenceWeights.Normalize(new[] { 0.2, 0.8 });
        public static readonly PreferenceWeights Aggressive = PreferenceWeights.Normalize(new[] { 0.8, 0.2 });

        public static CostVector Vector(params double[] components)
        {
            return new CostVector(components);
        }

        public static PreferenceWeights Weights(params double[] raw)
        {
            return PreferenceWeights.Normalize(raw);
        }
    }
}
