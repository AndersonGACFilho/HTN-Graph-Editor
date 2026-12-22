namespace HtnGraph.Tests.Hddl
{
    using System;
    using System.Linq;
    using HtnGraph.Domain;
    using HtnGraph.Hddl;
    using HtnGraph.World;
    using NUnit.Framework;
    using static HddlTestDomains;

    /// <summary>Tests of the HDDL problem export.</summary>
    public class HddlProblemExportTests
    {
        private static readonly HddlExporter Exporter = new HddlExporter(new HddlExportOptions(false));

        /// <summary>A true fact is in :init.</summary>
        [Test]
        public void ExportProblem_TrueFact_WrittenInInit()
        {
            Assert.That(Export(("HasA", true)).Text, Does.Contain("(:init\n    (hasa)))"));
        }

        /// <summary>A false fact is omitted.</summary>
        [Test]
        public void ExportProblem_FalseFact_Omitted()
        {
            Assert.That(Export(("HasA", false)).Text, Does.Contain("(:init))"));
        }

        /// <summary>A numeric fact is reported.</summary>
        [Test]
        public void ExportProblem_NumericFact_ReportsNonBooleanFact()
        {
            Assert.That(Export(("Ammo", 3)).Losses.Items.Select(i => i.Kind), Does.Contain(HddlLossKind.NonBooleanFact));
        }

        /// <summary>The roots are written in order.</summary>
        [Test]
        public void ExportProblem_Roots_WrittenInOrder()
        {
            var domain = Guideline();
            var getC = domain.GetCompound("get_c");

            Assert.That(Exporter.ExportProblem(domain, "p", new[] { getC, getC }, new WorldState()).Text, Does.Contain(":ordered-subtasks (and (get_c) (get_c)))"));
        }

        /// <summary>A root outside the domain is rejected.</summary>
        [Test]
        public void ExportProblem_UnknownRoot_ThrowsArgumentException()
        {
            Assert.That(
                () => Exporter.ExportProblem(Guideline(), "p", new[] { new CompoundTask("stray", "Stray") }, new WorldState()),
                Throws.ArgumentException.With.Message.StartsWith("Root 'stray' is not a Compound of domain 'MyDomain'."));
        }

        private static HddlExportResult Export(params (string Key, WorldValue Value)[] facts)
        {
            var state = new WorldState();
            foreach (var (key, value) in facts)
            {
                state.Set(key, value);
            }

            var domain = Guideline();
            return Exporter.ExportProblem(domain, "p", new[] { domain.GetCompound("get_c") }, state);
        }
    }
}
