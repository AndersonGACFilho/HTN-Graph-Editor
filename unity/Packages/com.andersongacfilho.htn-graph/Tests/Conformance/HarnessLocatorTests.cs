namespace HtnGraph.Tests.Conformance
{
    using NUnit.Framework;

    /// <summary>Tests of the harness lookup.</summary>
    public class HarnessLocatorTests
    {
        /// <summary>Without an implementation, no harness is found.</summary>
        [Test]
        public void Find_NoImplementation_ReturnsNull()
        {
            Assert.That(HarnessLocator.Find(), Is.Null);
        }
    }
}
