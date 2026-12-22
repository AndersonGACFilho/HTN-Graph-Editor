namespace HtnGraph.Cost
{
    using System;
    using HtnGraph.World;

    /// <summary>Reads a numeric fact for an objective: missing and non-numeric values throw.</summary>
    internal static class NumericFactReader
    {
        public static double Read(string objectiveName, IReadOnlyWorldState state, string key)
        {
            if (state == null)
            {
                throw new ArgumentNullException(nameof(state));
            }

            if (!state.TryGetValue(key, out var value))
            {
                throw new ObjectiveEvaluationException(objectiveName, key, "Objective '" + objectiveName + "' requires the missing fact '" + key + "'.");
            }

            switch (value.Kind)
            {
                case WorldValueKind.Int:
                    return value.AsInt();
                case WorldValueKind.Float:
                    return value.AsFloat();
                default:
                    throw new ObjectiveEvaluationException(
                        objectiveName, key, "Objective '" + objectiveName + "' requires '" + key + "' to be numeric; got " + value.Kind + ".");
            }
        }

        /// <summary>Turns -0.0 into 0.0.</summary>
        public static double PositiveZero(double value)
        {
            return value == 0.0 ? 0.0 : value;
        }

        public static string RequireText(string value, string name)
        {
            if (value == null)
            {
                throw new ArgumentNullException(name);
            }

            if (string.IsNullOrWhiteSpace(value))
            {
                throw new ArgumentException("Must not be blank", name);
            }

            return value;
        }
    }
}
