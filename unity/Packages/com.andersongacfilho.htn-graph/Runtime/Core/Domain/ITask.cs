namespace HtnGraph.Domain
{
    /// <summary>A task of a domain: a PrimitiveTask or a CompoundTask.</summary>
    public interface ITask
    {
        /// <summary>Stable ID, unique among tasks of the same kind in a domain.</summary>
        string Id { get; }

        /// <summary>Display name.</summary>
        string Name { get; }
    }
}
