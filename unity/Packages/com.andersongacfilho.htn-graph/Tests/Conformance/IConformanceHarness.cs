namespace HtnGraph.Tests.Conformance
{
    using System.Collections.Generic;

    /// <summary>Runs a scenario against the plugin; implemented by a later issue.</summary>
    public interface IConformanceHarness
    {
        /// <summary>Features this harness can run (values of ConformanceFeatures).</summary>
        IReadOnlyCollection<string> Features { get; }

        /// <summary>Runs the scenario and returns its result in the fixture shape.</summary>
        /// <param name="scenario">The scenario to run.</param>
        /// <returns>The observed result.</returns>
        ScenarioResult Run(Scenario scenario);
    }
}
