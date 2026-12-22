namespace HtnGraph.Cost
{
    using System.Collections.Generic;
    using System.Globalization;
    using HtnGraph.World;

    /// <summary>Cost of the growth of a cumulative counter that may only grow: costPerUnit * growth.</summary>
    public sealed class CounterObjective : IObjective
    {
        /// <summary>Creates the objective.</summary>
        /// <param name="name">Unique component name.</param>
        /// <param name="counterKey">The counter key.</param>
        /// <param name="costPerUnit">Positive for consumption (fuel spent), negative for gains (ore delivered).</param>
        /// <exception cref="System.ArgumentException">name or counterKey is blank.</exception>
        public CounterObjective(string name, string counterKey, double costPerUnit)
        {
            Name = NumericFactReader.RequireText(name, nameof(name));
            CounterKey = NumericFactReader.RequireText(counterKey, nameof(counterKey));
            Keys = new[] { CounterKey };
            CostPerUnit = costPerUnit;
        }

        /// <inheritdoc/>
        public string Name { get; }

        /// <inheritdoc/>
        public IReadOnlyList<string> Keys { get; }

        /// <summary>The counter key.</summary>
        public string CounterKey { get; }

        /// <summary>Cost of one unit of growth.</summary>
        public double CostPerUnit { get; }

        /// <inheritdoc/>
        public double Measure(IReadOnlyWorldState before, IReadOnlyWorldState after)
        {
            var from = NumericFactReader.Read(Name, before, CounterKey);
            var to = NumericFactReader.Read(Name, after, CounterKey);
            var growth = to - from;
            if (growth < 0)
            {
                throw new ObjectiveEvaluationException(Name, CounterKey, "Cumulative fact '" + CounterKey + "' decreased from "
                    + from.ToString("R", CultureInfo.InvariantCulture) + " to " + to.ToString("R", CultureInfo.InvariantCulture)
                    + "; a cumulative counter must be monotonic.");
            }

            return NumericFactReader.PositiveZero(CostPerUnit * growth);
        }
    }
}
