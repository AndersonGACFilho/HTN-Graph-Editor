namespace HtnGraph
{
    using System;

    /// <summary>An objective could not score a transition.</summary>
    public sealed class ObjectiveEvaluationException : Exception
    {
        /// <summary>Creates the exception.</summary>
        /// <param name="objectiveName">Name of the objective that failed.</param>
        /// <param name="key">Key involved in the failure.</param>
        /// <param name="message">The message.</param>
        public ObjectiveEvaluationException(string objectiveName, string key, string message)
            : base(message)
        {
            ObjectiveName = objectiveName;
            Key = key;
        }

        /// <summary>Name of the objective that failed.</summary>
        public string ObjectiveName { get; }

        /// <summary>Key involved in the failure.</summary>
        public string Key { get; }
    }
}
