namespace HtnGraph.Tests.Conformance
{
    using NUnit.Framework;

    /// <summary>Tests of the harness lookup.</summary>
    public class HarnessLocatorTests
    {
        /// <summary>The plugin's harness is the one found.</summary>
        [Test]
        public void Find_PluginHarness_ReturnsIt()
        {
            Assert.That(HarnessLocator.Find(), Is.InstanceOf<PluginConformanceHarness>());
        }
    }
}
