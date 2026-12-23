namespace HtnGraph.Native
{
    using System.Collections.Generic;

    /// <summary>
    /// Orders the methods by one uniform draw each (the C# core's <c>RandomStrategy</c>) in the native
    /// core, from .NET's seeded <c>System.Random</c> algorithm reproduced exactly: for the same seed and
    /// the same calls it returns the C# strategy's orders. Never share an instance between agents.
    /// </summary>
    public sealed class NativeRandomStrategy : NativeStrategy
    {
        /// <summary>Creates a strategy whose orders are reproducible from <paramref name="seed"/>.</summary>
        /// <param name="seed">Seed of the generator, as for <c>new System.Random(seed)</c>.</param>
        /// <exception cref="System.OutOfMemoryException">The native side could not allocate it.</exception>
        public NativeRandomStrategy(int seed)
            : base(HtnNative.StrategyCreateRandom(seed))
        {
        }

        /// <summary>The draws of the last ordering call, one per method in input order (the debugger's values).</summary>
        public IReadOnlyList<double> LastDraws => ReadValues((handle, buffer, capacity) =>
        {
            var status = HtnNative.StrategyLastDraws(handle, buffer, capacity, out var count);
            return (status, count);
        });
    }
}
