namespace HtnGraph.Tests.Conformance
{
    using System;
    using System.Linq;
    using NUnit.Framework;

    /// <summary>
    /// Smoke test for the conformance assembly: it compiles against the core and sees it loaded.
    /// </summary>
    public class ConformanceSmokeTests
    {
        /// <summary>The core assembly is loaded when the conformance tests run.</summary>
        [Test]
        public void RuntimeAssembly_FromConformanceAssembly_IsLoaded()
        {
            var isLoaded = AppDomain.CurrentDomain.GetAssemblies()
                .Any(assembly => assembly.GetName().Name == "HtnGraph.Runtime");

            Assert.That(isLoaded, Is.True);
        }
    }
}
