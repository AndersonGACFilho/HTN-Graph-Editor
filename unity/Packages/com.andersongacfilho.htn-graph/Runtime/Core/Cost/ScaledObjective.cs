namespace HtnGraph.Cost
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using HtnGraph.World;

    /// <summary>Divides another objective by a fixed positive scale, keeping its name and keys.</summary>
    public sealed class ScaledObjective : IObjective
    {
        /// <summary>Wraps an objective.</summary>
        /// <param name="inner">The objective to scale.</param>
        /// <param name="scale">Positive divisor, fixed for the object's lifetime.</param>
        /// <exception cref="ArgumentNullException">inner is null.</exception>
        /// <exception cref="ArgumentOutOfRangeException">Scale is not finite or not positive.</exception>
        public ScaledObjective(IObjective inner, double scale)
        {
            Inner = inner ?? throw new ArgumentNullException(nameof(inner));
            if (double.IsNaN(scale) || double.IsInfinity(scale) || scale <= 0)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(scale), scale, "Scale must be a finite positive number, got " + scale.ToString("R", CultureInfo.InvariantCulture) + ".");
            }

            Scale = scale;
        }

        /// <inheritdoc/>
        public string Name => Inner.Name;

        /// <inheritdoc/>
        public IReadOnlyList<string> Keys => Inner.Keys;

        /// <summary>The wrapped objective.</summary>
        public IObjective Inner { get; }

        /// <summary>The divisor applied to every measurement.</summary>
        public double Scale { get; }

        /// <inheritdoc/>
        public double Measure(IReadOnlyWorldState before, IReadOnlyWorldState after)
        {
            return NumericFactReader.PositiveZero(Inner.Measure(before, after) / Scale);
        }
    }
}
