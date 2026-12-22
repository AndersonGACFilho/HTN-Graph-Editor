namespace HtnGraph.Tests.Unity
{
    using System;
    using System.Linq;
    using HtnGraph.Tests.Execution;
    using HtnGraph.Unity;
    using NUnit.Framework;

    /// <summary>Tests of action discovery by attribute.</summary>
    public class HtnActionDiscoveryTests
    {
        /// <summary>An attributed test action is found.</summary>
        [Test]
        public void FindActionTypes_IncludesAttributedTestAction()
        {
            Assert.That(HtnActionDiscovery.FindActionTypes(), Does.Contain(typeof(ProbeAction)));
        }

        /// <summary>Abstract attributed classes are left out.</summary>
        [Test]
        public void FindActionTypes_ExcludesAbstractTypes()
        {
            Assert.That(HtnActionDiscovery.FindActionTypes(), Has.No.Member(typeof(ActionRegistryTests.AbstractAction)));
        }

        /// <summary>The types are ordered by full name.</summary>
        [Test]
        public void FindActionTypes_OrderedByFullName()
        {
            var names = HtnActionDiscovery.FindActionTypes().Select(type => type.FullName).ToList();

            Assert.That(names, Is.EqualTo(names.OrderBy(name => name, StringComparer.Ordinal).ToList()));
        }
    }
}
