namespace HtnGraph.Diagnostics
{
    /// <summary>Logger that discards everything.</summary>
    public sealed class NullHtnLogger : IHtnLogger
    {
        private NullHtnLogger()
        {
        }

        /// <summary>The shared stateless instance.</summary>
        public static NullHtnLogger Instance { get; } = new NullHtnLogger();

        /// <summary>Always false.</summary>
        /// <param name="level">The level.</param>
        /// <returns>False.</returns>
        public bool IsEnabled(HtnLogLevel level)
        {
            return false;
        }

        /// <summary>Does nothing.</summary>
        /// <param name="level">The level.</param>
        /// <param name="message">The line.</param>
        public void Log(HtnLogLevel level, string message)
        {
        }
    }
}
