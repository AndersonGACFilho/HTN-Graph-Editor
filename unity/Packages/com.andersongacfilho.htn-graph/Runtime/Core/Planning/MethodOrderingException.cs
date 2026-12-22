namespace HtnGraph
{
    using System;

    /// <summary>
    /// Thrown when a method selection strategy returns something other than a permutation of the
    /// feasible methods.
    /// </summary>
    public sealed class MethodOrderingException : InvalidOperationException
    {
        /// <summary>Creates the exception with a message naming the task and the offending method ids.</summary>
        /// <param name="message">The message.</param>
        public MethodOrderingException(string message)
            : base(message)
        {
        }
    }
}
