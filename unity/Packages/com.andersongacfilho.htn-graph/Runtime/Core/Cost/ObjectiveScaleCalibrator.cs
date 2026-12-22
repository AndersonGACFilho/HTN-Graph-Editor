namespace HtnGraph.Cost
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using HtnGraph.World;

    /// <summary>Estimates one fixed scale per objective from observed transitions; calibrate once and keep the scales.</summary>
    public sealed class ObjectiveScaleCalibrator
    {
        /// <summary>Scale given to an objective that never reported a non-zero cost.</summary>
        public const double UnobservedScale = 1.0;

        private readonly ObjectiveSet _objectives;
        private readonly double[] _largest;

        /// <summary>Creates a calibrator.</summary>
        /// <param name="objectives">The objectives to calibrate.</param>
        /// <exception cref="ArgumentNullException">objectives is null.</exception>
        public ObjectiveScaleCalibrator(ObjectiveSet objectives)
        {
            _objectives = objectives ?? throw new ArgumentNullException(nameof(objectives));
            _largest = new double[objectives.Count];
        }

        /// <summary>Largest magnitude seen per objective, in vector order.</summary>
        public IReadOnlyList<double> LargestMagnitudes => _largest;

        /// <summary>Records the magnitude of every objective over one transition.</summary>
        /// <param name="before">State before the transition.</param>
        /// <param name="after">State after the transition.</param>
        public void Observe(IReadOnlyWorldState before, IReadOnlyWorldState after)
        {
            var measured = _objectives.Measure(before, after);
            for (var i = 0; i < _largest.Length; i++)
            {
                _largest[i] = Math.Max(_largest[i], Math.Abs(measured[i]));
            }
        }

        /// <summary>Returns a new set with each objective wrapped in a ScaledObjective of its largest magnitude (1 when never observed).</summary>
        /// <returns>The scaled set.</returns>
        public ObjectiveSet BuildScaledSet()
        {
            return new ObjectiveSet(_objectives.Select(
                (objective, i) => (IObjective)new ScaledObjective(objective, _largest[i] > 0 ? _largest[i] : UnobservedScale)));
        }
    }
}
