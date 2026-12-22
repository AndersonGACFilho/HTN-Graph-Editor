namespace HtnGraph.Cost
{
    using System;

    /// <summary>
    /// Per-agent cost model: objectives, scalarizer and the source of current weights. It reads the
    /// preference on every call, so a dynamic preference takes effect on the next comparison.
    /// </summary>
    public sealed class CostModel
    {
        /// <summary>Creates the model.</summary>
        /// <param name="objectives">The objectives.</param>
        /// <param name="scalarizer">The scalarizer.</param>
        /// <param name="preference">The source of current weights.</param>
        /// <exception cref="ArgumentNullException">An argument is null.</exception>
        /// <exception cref="ArgumentException">The preference's current weights do not match the objective count.</exception>
        public CostModel(ObjectiveSet objectives, IScalarizer scalarizer, ICurrentPreference preference)
        {
            Objectives = objectives ?? throw new ArgumentNullException(nameof(objectives));
            Scalarizer = scalarizer ?? throw new ArgumentNullException(nameof(scalarizer));
            Preference = preference ?? throw new ArgumentNullException(nameof(preference));
            var count = preference.Weights.Count;
            if (count != objectives.Count)
            {
                throw new ArgumentException(MismatchMessage(count), nameof(preference));
            }
        }

        /// <summary>The objectives.</summary>
        public ObjectiveSet Objectives { get; }

        /// <summary>The scalarizer.</summary>
        public IScalarizer Scalarizer { get; }

        /// <summary>The source of current weights.</summary>
        public ICurrentPreference Preference { get; }

        /// <summary>The weights in effect at this call.</summary>
        /// <exception cref="InvalidOperationException">Current weights no longer match the objective count.</exception>
        public PreferenceWeights CurrentWeights
        {
            get
            {
                var weights = Preference.Weights;
                if (weights.Count != Objectives.Count)
                {
                    throw new InvalidOperationException(MismatchMessage(weights.Count));
                }

                return weights;
            }
        }

        /// <summary>Compares two costs under the current weights.</summary>
        /// <param name="left">A cost.</param>
        /// <param name="right">Another cost.</param>
        /// <returns>Negative when left is better, positive when worse, 0 when equivalent.</returns>
        /// <exception cref="InvalidOperationException">Current weights no longer match the objective count.</exception>
        public int Compare(CostVector left, CostVector right)
        {
            return Scalarizer.Compare(left, right, CurrentWeights);
        }

        /// <summary>Returns the scalar value when the scalarizer is scalar-valued.</summary>
        /// <param name="cost">The cost.</param>
        /// <param name="value">The scalar value, or NaN.</param>
        /// <returns>Whether the scalarizer produced a value.</returns>
        public bool TryScalarize(CostVector cost, out double value)
        {
            if (Scalarizer is IScalarValueScalarizer scalar)
            {
                value = scalar.Scalarize(cost, CurrentWeights);
                return true;
            }

            value = double.NaN;
            return false;
        }

        /// <summary>Whether a step cost keeps partial costs monotone under the current weights.</summary>
        /// <param name="stepCost">The cost of one step.</param>
        /// <returns>Whether pruning stays safe.</returns>
        public bool IsPruningSafe(CostVector stepCost)
        {
            return Scalarizer.IsPruningSafe(stepCost, CurrentWeights);
        }

        private string MismatchMessage(int weights)
        {
            return "Preference has " + weights + " weights but the objective set has " + Objectives.Count + " objectives.";
        }
    }
}
