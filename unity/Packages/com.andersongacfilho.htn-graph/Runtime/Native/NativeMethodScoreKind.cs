namespace HtnGraph.Native
{
    /// <summary>How a <see cref="NativeMethodScore"/> is computed.</summary>
    public enum NativeMethodScoreKind
    {
        /// <summary>A value that ignores the state.</summary>
        Constant = 0,

        /// <summary>The value of a numeric world state key.</summary>
        Key = 1,

        /// <summary>A C# delegate called back by the native core.</summary>
        Custom = 2,
    }
}
