namespace HtnGraph.Native
{
    using System;
    using HtnGraph.Planning;

    /// <summary>Factory of native method scores (the C# core's <c>MethodScores</c>).</summary>
    public static class NativeMethodScores
    {
        /// <summary>Returns a score that ignores the state.</summary>
        /// <param name="value">The score.</param>
        /// <returns>The score.</returns>
        public static NativeMethodScore Constant(double value)
        {
            return new NativeMethodScore(NativeMethodScoreKind.Constant, value, null, null);
        }

        /// <summary>
        /// Returns a score that reads a numeric world state key (Int or Float) as a double; a missing key
        /// throws <c>KeyNotFoundException</c> and a Bool or String value <c>WorldValueException</c> when the
        /// strategy orders.
        /// </summary>
        /// <param name="key">The world state key.</param>
        /// <returns>The score.</returns>
        /// <exception cref="ArgumentException"><paramref name="key"/> is null or blank.</exception>
        public static NativeMethodScore FromKey(string key)
        {
            if (string.IsNullOrWhiteSpace(key))
            {
                throw new ArgumentException("The score key must not be blank", nameof(key));
            }

            return new NativeMethodScore(NativeMethodScoreKind.Key, 0, key, null);
        }

        /// <summary>
        /// Returns a score computed by a C# delegate, called back by the native core with a read-only view
        /// of the simulated state that is valid only during the call.
        /// </summary>
        /// <param name="score">The delegate.</param>
        /// <returns>The score.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="score"/> is null.</exception>
        public static NativeMethodScore Custom(MethodScore score)
        {
            return new NativeMethodScore(NativeMethodScoreKind.Custom, 0, null, score ?? throw new ArgumentNullException(nameof(score)));
        }
    }
}
