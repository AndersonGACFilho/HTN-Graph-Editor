namespace HtnGraph.Cost
{
    using System.Collections.Generic;
    using HtnGraph.World;

    /// <summary>Scores one transition between two world states on one named axis; lower is better.</summary>
    public interface IObjective
    {
        /// <summary>Unique name of the cost component this objective fills.</summary>
        string Name { get; }

        /// <summary>World-state keys this objective reads, in a stable order.</summary>
        IReadOnlyList<string> Keys { get; }

        /// <summary>Returns the cost of moving from <paramref name="before"/> to <paramref name="after"/>.</summary>
        /// <param name="before">State before the transition.</param>
        /// <param name="after">State after the transition.</param>
        /// <returns>The cost; a gain is negative.</returns>
        /// <exception cref="HtnGraph.ObjectiveEvaluationException">A key is missing or not numeric, or a counter decreased.</exception>
        double Measure(IReadOnlyWorldState before, IReadOnlyWorldState after);
    }
}
