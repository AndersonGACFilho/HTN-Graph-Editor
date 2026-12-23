namespace HtnGraph.Tests.Conformance
{
    using System.Collections.Generic;
    using System.Linq;
    using HtnGraph.Execution;
    using HtnGraph.Native;
    using HtnGraph.Tests.Support;
    using HtnGraph.World;
    using NUnit.Framework;

    /// <summary>
    /// Parity of the native plan validation with the C# core on the conformance fixtures that assert
    /// INFEASIBLE_TASK or UNJUSTIFIED_METHOD (#66): the fixture runs through the plugin harness with the C# core's
    /// agent, and every validation the agent makes (its plan at that cursor and its blackboard) is also made by
    /// <see cref="NativeCorePlanValidator"/> through a native plan at the same cursor; both give the same outcome,
    /// and the agent keeps the C# outcome, so the episode is the fixture's.
    /// </summary>
    public class ValidationFixtureParityTests
    {
        /// <summary>Every validation of the fixture's episode gives the same text through both validators.</summary>
        /// <param name="scenario">The fixture.</param>
        [TestCaseSource(nameof(Cases))]
        public void Validations_NativeCore_MatchTheCSharpCore(Scenario scenario)
        {
            var managed = new List<string>();
            var native = new List<string>();
            NativeCorePlanValidator validator = null;
            var harness = new PluginConformanceHarness
            {
                ValidatorFactory = domain =>
                {
                    validator = new NativeCorePlanValidator(domain);
                    return (plan, state) =>
                    {
                        var copy = state.Copy();
                        managed.Add(ValidationParity.Validate(null, plan, copy));
                        native.Add(ValidationParity.Validate(validator, plan, copy));
                        return new PlanValidator().Validate(plan, state);
                    };
                },
            };
            try
            {
                harness.Run(scenario);
            }
            finally
            {
                validator?.Dispose();
            }

            // Equal texts, and at least one violation among them.
            Assert.That(string.Join("\n", native), Is.EqualTo(string.Join("\n", managed)).And.Contains(" index="));
        }

        private static IEnumerable<TestCaseData> Cases()
        {
            return ScenarioLoader.LoadAll()
                .Where(scenario => scenario.Expected?.TickLog != null && scenario.Expected.TickLog.Any(tick => tick.Violation != null))
                .Select(scenario => new TestCaseData(scenario).SetName("Validations_NativeCore_MatchTheCSharpCore(" + scenario.Id + ")"));
        }
    }
}
