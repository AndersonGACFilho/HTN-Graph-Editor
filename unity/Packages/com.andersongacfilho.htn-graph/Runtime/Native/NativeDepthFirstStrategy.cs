namespace HtnGraph.Native
{
    /// <summary>Keeps port order (the C# core's <c>DepthFirstStrategy</c>) in the native core; the default strategy.</summary>
    public sealed class NativeDepthFirstStrategy : NativeStrategy
    {
        /// <summary>Creates the strategy.</summary>
        /// <exception cref="System.OutOfMemoryException">The native side could not allocate it.</exception>
        public NativeDepthFirstStrategy()
            : base(HtnNative.StrategyCreateDepthFirst())
        {
        }
    }
}
