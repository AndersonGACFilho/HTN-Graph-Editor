namespace HtnGraph.Preferences
{
    using System.Collections.Generic;
    using HtnGraph.World;

    /// <summary>What a source reads: the agent's blackboard and the external signals.</summary>
    public readonly struct PreferenceContext
    {
        /// <summary>Creates a context.</summary>
        /// <param name="blackboard">The agent's blackboard.</param>
        /// <param name="signals">The external signals.</param>
        public PreferenceContext(IReadOnlyWorldState blackboard, IReadOnlyDictionary<string, double> signals)
        {
            Blackboard = blackboard;
            Signals = signals;
        }

        /// <summary>The agent's blackboard.</summary>
        public IReadOnlyWorldState Blackboard { get; }

        /// <summary>The external signals.</summary>
        public IReadOnlyDictionary<string, double> Signals { get; }
    }
}
