namespace HtnGraph.Tests.Unity
{
    using System;
    using System.Collections.Generic;
    using HtnGraph.Domain;
    using HtnGraph.Planning;
    using HtnGraph.World;

    /// <summary>Serializable user strategy with a parameterless constructor: listed by the drawer.</summary>
    [Serializable]
    public sealed class SerializableTestStrategy : IMethodSelectionStrategy // hook-allow: csharp-conventions paired drawer test doubles
    {
        /// <summary>A serialized setting.</summary>
        public int Bias = 3;

        /// <inheritdoc/>
        public IReadOnlyList<Method> OrderMethods(CompoundTask task, IReadOnlyList<Method> feasibleMethods, int depth, IReadOnlyWorldState state)
        {
            return feasibleMethods;
        }
    }

    /// <summary>Serializable strategy without a parameterless constructor: not listed.</summary>
    [Serializable]
    public sealed class ParameterizedTestStrategy : IMethodSelectionStrategy // hook-allow: csharp-conventions paired drawer test doubles
    {
        /// <summary>Creates the strategy.</summary>
        /// <param name="bias">A setting.</param>
        public ParameterizedTestStrategy(int bias)
        {
            Bias = bias;
        }

        /// <summary>A setting.</summary>
        public int Bias;

        /// <inheritdoc/>
        public IReadOnlyList<Method> OrderMethods(CompoundTask task, IReadOnlyList<Method> feasibleMethods, int depth, IReadOnlyWorldState state)
        {
            return feasibleMethods;
        }
    }
}
