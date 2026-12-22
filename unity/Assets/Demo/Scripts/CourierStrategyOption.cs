namespace HtnGraph.Demo
{
    using System;
    using HtnGraph.Cost;
    using HtnGraph.Planning;
    using HtnGraph.Unity;

    /// <summary>Inspector strategy option (a MethodSelectionOption of #26) creating a CostOrderedStrategy over a weighted-sum CostModel.</summary>
    [Serializable]
    public sealed class CourierStrategyOption : MethodSelectionOption
    {
        [NonSerialized]
        private SwitchablePreference _preference;

        /// <summary>The preference the created strategy reads; set by CourierBrain.</summary>
        public SwitchablePreference Preference => _preference ??= new SwitchablePreference(PreferenceWeights.Uniform(3));

        /// <inheritdoc/>
        public override IMethodSelectionStrategy CreateStrategy(int agentSeed)
        {
            return new CostOrderedStrategy(new CostModel(CourierObjectives.Create(), new WeightedSumScalarizer(), Preference));
        }
    }
}
