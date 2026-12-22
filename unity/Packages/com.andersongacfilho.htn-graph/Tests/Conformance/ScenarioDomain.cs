namespace HtnGraph.Tests.Conformance
{
    using System.Collections.Generic;

    /// <summary>The domain of a scenario in data form.</summary>
    public sealed class ScenarioDomain
    {
        /// <summary>Creates the value with every field.</summary>
        /// <param name="primitives">Primitive tasks in file order.</param>
        /// <param name="compounds">Compound tasks in file order.</param>
        /// <param name="roots">Ordered root task IDs given to the agent.</param>
        public ScenarioDomain(IReadOnlyList<ScenarioPrimitive> primitives, IReadOnlyList<ScenarioCompound> compounds, IReadOnlyList<string> roots)
        {
            Primitives = primitives;
            Compounds = compounds;
            Roots = roots;
        }

        /// <summary>Primitive tasks in file order.</summary>
        public IReadOnlyList<ScenarioPrimitive> Primitives { get; }

        /// <summary>Compound tasks in file order.</summary>
        public IReadOnlyList<ScenarioCompound> Compounds { get; }

        /// <summary>Ordered root task IDs given to the agent.</summary>
        public IReadOnlyList<string> Roots { get; }
    }
}
