namespace HtnGraph.Cost
{
    /// <summary>Supplies the weights an agent currently holds; an extension point for dynamic sources.</summary>
    public interface ICurrentPreference
    {
        /// <summary>The weights to use now.</summary>
        PreferenceWeights Weights { get; }
    }
}
