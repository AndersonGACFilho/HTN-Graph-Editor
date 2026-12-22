namespace HtnGraph.Planning
{
    using System;
    using System.Collections.Generic;
    using HtnGraph.World;

    /// <summary>Factory of common method scores.</summary>
    public static class MethodScores
    {
        /// <summary>Returns a score that ignores the state.</summary>
        /// <param name="value">The score.</param>
        /// <returns>The delegate.</returns>
        public static MethodScore Constant(double value)
        {
            return state => value;
        }

        /// <summary>Returns a score that reads a numeric world-state key (Int or Float) as a double.</summary>
        /// <param name="key">The world state key.</param>
        /// <returns>The delegate.</returns>
        /// <exception cref="ArgumentException"><paramref name="key"/> is null or blank.</exception>
        public static MethodScore FromKey(string key)
        {
            if (string.IsNullOrWhiteSpace(key))
            {
                throw new ArgumentException("The score key must not be blank", nameof(key));
            }

            return state =>
            {
                if (!state.TryGetValue(key, out var value))
                {
                    throw new KeyNotFoundException("Score key '" + key + "' is missing from the world state.");
                }

                if (!value.IsNumber)
                {
                    throw new WorldValueException("Score key '" + key + "' holds " + value.Kind + "; expected Int or Float.");
                }

                return value.ToDouble();
            };
        }
    }
}
