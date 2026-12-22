namespace HtnGraph.Preferences
{
    using HtnGraph.Cost;

    /// <summary>Maps context to normalized weights over an objective set; a public extension point.</summary>
    public interface IPreferenceSource
    {
        /// <summary>Display name of the source.</summary>
        string Name { get; }

        /// <summary>Checks the configuration against the objectives; throws on any problem.</summary>
        /// <param name="objectives">The objective set.</param>
        /// <exception cref="System.ArgumentException">A profile cannot be resolved against the objectives.</exception>
        void Validate(ObjectiveSet objectives);

        /// <summary>Returns the weights for the context; pure: same context, same result.</summary>
        /// <param name="context">The context.</param>
        /// <param name="objectives">The objective set.</param>
        /// <returns>The decision.</returns>
        PreferenceDecision Evaluate(PreferenceContext context, ObjectiveSet objectives);
    }
}
