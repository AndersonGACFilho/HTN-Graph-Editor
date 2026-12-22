namespace HtnGraph.Execution
{
    /// <summary>Tells an agent whether this instance may plan and execute for its NPC.</summary>
    public interface IAuthority
    {
        /// <summary>True when this instance has authority over the NPC now.</summary>
        bool HasAuthority { get; }
    }
}
