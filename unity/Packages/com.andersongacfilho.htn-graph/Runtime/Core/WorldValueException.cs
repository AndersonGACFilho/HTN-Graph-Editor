namespace HtnGraph
{
    using System;

    /// <summary>A world value operation got kinds its operator does not accept.</summary>
    public sealed class WorldValueException : Exception
    {
        /// <summary>Creates the exception with a message.</summary>
        /// <param name="message">What went wrong.</param>
        public WorldValueException(string message)
            : base(message)
        {
        }
    }
}
