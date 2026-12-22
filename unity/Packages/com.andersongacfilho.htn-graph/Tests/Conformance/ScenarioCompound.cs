namespace HtnGraph.Tests.Conformance
{
    using System.Collections.Generic;

    /// <summary>A compound task of a fixture domain with its methods in port order.</summary>
    public sealed class ScenarioCompound
    {
        /// <summary>Creates the value with every field.</summary>
        /// <param name="id">Task identifier.</param>
        /// <param name="methods">Methods in declaration (port) order.</param>
        public ScenarioCompound(string id, IReadOnlyList<ScenarioMethod> methods)
        {
            Id = id;
            Methods = methods;
        }

        /// <summary>Task identifier.</summary>
        public string Id { get; }

        /// <summary>Methods in declaration (port) order.</summary>
        public IReadOnlyList<ScenarioMethod> Methods { get; }
    }
}
