namespace HtnGraph.Tests.Diagnostics
{
    using System.Collections.Generic;
    using HtnGraph.Diagnostics;

    /// <summary>Logger double that stores every line at or above a minimum level.</summary>
    internal sealed class RecordingHtnLogger : IHtnLogger
    {
        private readonly HtnLogLevel _minimum;

        public RecordingHtnLogger(HtnLogLevel minimum = HtnLogLevel.Info)
        {
            _minimum = minimum;
        }

        /// <summary>Lines written, in order.</summary>
        public List<(HtnLogLevel Level, string Message)> Entries { get; } = new List<(HtnLogLevel Level, string Message)>();

        /// <inheritdoc/>
        public bool IsEnabled(HtnLogLevel level)
        {
            return level >= _minimum;
        }

        /// <inheritdoc/>
        public void Log(HtnLogLevel level, string message)
        {
            Entries.Add((level, message));
        }
    }
}
