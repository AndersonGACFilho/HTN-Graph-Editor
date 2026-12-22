namespace HtnGraph.Domain
{
    /// <summary>Answers whether an action ID is registered; implemented by the action registry.</summary>
    public interface IActionIdCatalog
    {
        /// <summary>Whether an action with this ID is registered.</summary>
        /// <param name="actionId">The action ID.</param>
        /// <returns>Whether it is registered.</returns>
        bool Contains(string actionId);
    }
}
