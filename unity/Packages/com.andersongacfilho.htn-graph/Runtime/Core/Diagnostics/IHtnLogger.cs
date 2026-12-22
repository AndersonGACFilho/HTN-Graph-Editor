namespace HtnGraph.Diagnostics
{
    /// <summary>Sink for log lines produced by the plugin.</summary>
    public interface IHtnLogger
    {
        /// <summary>Whether lines of <paramref name="level"/> are written; checked before formatting.</summary>
        /// <param name="level">The level.</param>
        /// <returns>Whether the level is written.</returns>
        bool IsEnabled(HtnLogLevel level);

        /// <summary>Writes one line.</summary>
        /// <param name="level">The level.</param>
        /// <param name="message">The line.</param>
        void Log(HtnLogLevel level, string message);
    }
}
