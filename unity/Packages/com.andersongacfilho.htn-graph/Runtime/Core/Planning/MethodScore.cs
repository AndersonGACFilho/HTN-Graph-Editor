namespace HtnGraph.Planning
{
    using HtnGraph.World;

    /// <summary>Score of one method in a simulated state; lower scores are tried first.</summary>
    /// <param name="state">The simulated state at the point of decomposition.</param>
    /// <returns>The score.</returns>
    public delegate double MethodScore(IReadOnlyWorldState state);
}
