namespace HtnGraph.Cost
{
    using System.Collections.Generic;
    using HtnGraph.World;

    /// <summary>Cost proportional to the signed change of a numeric key: costPerUnit * (after - before).</summary>
    public sealed class DeltaObjective : IObjective
    {
        /// <summary>Creates the objective.</summary>
        /// <param name="name">Unique component name.</param>
        /// <param name="key">The numeric key whose change is measured.</param>
        /// <param name="costPerUnit">Cost of one unit of increase; negative when an increase is a gain or a decrease is the cost (for example ammunition spent).</param>
        /// <exception cref="System.ArgumentException">name or key is blank.</exception>
        public DeltaObjective(string name, string key, double costPerUnit)
        {
            Name = NumericFactReader.RequireText(name, nameof(name));
            Key = NumericFactReader.RequireText(key, nameof(key));
            Keys = new[] { Key };
            CostPerUnit = costPerUnit;
        }

        /// <inheritdoc/>
        public string Name { get; }

        /// <inheritdoc/>
        public IReadOnlyList<string> Keys { get; }

        /// <summary>The key whose change is measured.</summary>
        public string Key { get; }

        /// <summary>Cost of one unit of increase of <see cref="Key"/>.</summary>
        public double CostPerUnit { get; }

        /// <inheritdoc/>
        public double Measure(IReadOnlyWorldState before, IReadOnlyWorldState after)
        {
            var from = NumericFactReader.Read(Name, before, Key);
            var to = NumericFactReader.Read(Name, after, Key);
            return NumericFactReader.PositiveZero(CostPerUnit * (to - from));
        }
    }
}
