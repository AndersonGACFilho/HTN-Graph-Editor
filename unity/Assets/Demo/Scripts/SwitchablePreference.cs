namespace HtnGraph.Demo
{
    using HtnGraph.Cost;

    /// <summary>Preference the strategy reads before the agent exists; pointed at the robot's PreferenceTracker by CourierBrain.</summary>
    public sealed class SwitchablePreference : ICurrentPreference
    {
        private readonly PreferenceWeights _initial;
        private ICurrentPreference _target;

        /// <summary>Creates the preference.</summary>
        /// <param name="initial">Weights used until a target is set.</param>
        public SwitchablePreference(PreferenceWeights initial)
        {
            _initial = initial;
        }

        /// <summary>The target's weights, or the initial ones.</summary>
        public PreferenceWeights Weights => _target != null ? _target.Weights : _initial;

        /// <summary>Reads the weights from <paramref name="target"/> from now on.</summary>
        /// <param name="target">The preference to follow, or null for the initial weights.</param>
        public void Use(ICurrentPreference target)
        {
            _target = target;
        }
    }
}
