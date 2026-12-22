namespace HtnGraph.Preferences
{
    using System;
    using HtnGraph.Cost;

    /// <summary>Always returns the same profile.</summary>
    [PreferenceSource("Fixed profile")]
    public sealed class FixedProfileSource : IPreferenceSource
    {
        /// <summary>Creates the source.</summary>
        /// <param name="profile">The profile.</param>
        /// <exception cref="ArgumentNullException">profile is null.</exception>
        public FixedProfileSource(PreferenceProfile profile)
        {
            Profile = profile ?? throw new ArgumentNullException(nameof(profile));
        }

        /// <summary>The profile.</summary>
        public PreferenceProfile Profile { get; }

        /// <inheritdoc/>
        public string Name => Profile.Name;

        /// <inheritdoc/>
        public void Validate(ObjectiveSet objectives)
        {
            Profile.Resolve(objectives);
        }

        /// <inheritdoc/>
        public PreferenceDecision Evaluate(PreferenceContext context, ObjectiveSet objectives)
        {
            return new PreferenceDecision(Profile.Resolve(objectives), Profile.Name);
        }
    }
}
