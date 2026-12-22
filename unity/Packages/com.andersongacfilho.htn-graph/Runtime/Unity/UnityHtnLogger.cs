namespace HtnGraph.Unity
{
    using HtnGraph.Diagnostics;
    using UnityEngine;

    /// <summary>Writes plugin log lines to the Unity console.</summary>
    public sealed class UnityHtnLogger : IHtnLogger
    {
        private readonly HtnLogLevel _minimumLevel;
        private readonly Object _context;

        /// <summary>Creates a logger with a minimum level and the object the console selects on click.</summary>
        /// <param name="minimumLevel">Lowest level written.</param>
        /// <param name="context">Object selected when the line is clicked; may be null.</param>
        public UnityHtnLogger(HtnLogLevel minimumLevel, Object context)
        {
            _minimumLevel = minimumLevel;
            _context = context;
        }

        /// <summary>True when <paramref name="level"/> is at or above the minimum level.</summary>
        /// <param name="level">The level.</param>
        /// <returns>Whether it is written.</returns>
        public bool IsEnabled(HtnLogLevel level)
        {
            return level >= _minimumLevel;
        }

        /// <summary>Writes the line to the Unity console with the matching severity.</summary>
        /// <param name="level">The level.</param>
        /// <param name="message">The line.</param>
        public void Log(HtnLogLevel level, string message)
        {
            var line = "[HTN] " + message;
            switch (level)
            {
                case HtnLogLevel.Warning:
                    Debug.LogWarning(line, _context);
                    break;
                case HtnLogLevel.Error:
                    Debug.LogError(line, _context);
                    break;
                default:
                    Debug.Log(line, _context);
                    break;
            }
        }
    }
}
