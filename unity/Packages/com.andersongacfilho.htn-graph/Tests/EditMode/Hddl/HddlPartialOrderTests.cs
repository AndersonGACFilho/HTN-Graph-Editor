namespace HtnGraph.Tests.Hddl
{
    using System.IO;
    using System.Linq;
    using HtnGraph.Hddl;
    using NUnit.Framework;
    using static HddlImporterTests;

    /// <summary>Tests of partially ordered task networks.</summary>
    public class HddlPartialOrderTests
    {
        /// <summary>(t3 &lt; t1) puts c before a; b, ready first and written first, leads.</summary>
        [Test]
        public void ImportDomain_SubtasksWithOrdering_LinearizesTopologically()
        {
            Assert.That(Subtasks(PartialOrder()), Is.EqualTo(new[] { "b", "c", "a" }));
        }

        /// <summary>The linearization is reported.</summary>
        [Test]
        public void ImportDomain_SubtasksWithOrdering_ReportsHddlPartialOrder()
        {
            Assert.That(Codes(PartialOrder()), Does.Contain(HddlIssueCodes.PartialOrder));
        }

        /// <summary>Without ordering constraints the written order stays.</summary>
        [Test]
        public void ImportDomain_UnorderedSubtasks_KeepsWrittenOrder()
        {
            Assert.That(Subtasks(Network(":subtasks (and (c) (a) (b))")), Is.EqualTo(new[] { "c", "a", "b" }));
        }

        /// <summary>A cycle cannot be linearized.</summary>
        [Test]
        public void ImportDomain_OrderingCycle_ReportsHddlOrderingCycle()
        {
            Assert.That(Codes(Network(":subtasks (and (t1 (a)) (t2 (b))) :ordering (and (t1 < t2) (t2 < t1))")), Does.Contain(HddlIssueCodes.OrderingCycle));
        }

        /// <summary>One unordered subtask is not partial order.</summary>
        [Test]
        public void ImportDomain_SingleUnorderedSubtask_DoesNotWarn()
        {
            Assert.That(Codes(Network(":subtasks (a)")), Does.Not.Contain(HddlIssueCodes.PartialOrder));
        }

        /// <summary>Method constraints are outside the fragment.</summary>
        [Test]
        public void ImportDomain_NonEmptyConstraints_ReportsHddlMethodConstraints()
        {
            Assert.That(Codes(Network(":ordered-subtasks (and (a)) :constraints (and (p))")), Does.Contain(HddlIssueCodes.MethodConstraints));
        }

        private static HddlImportResult PartialOrder()
        {
            return new HddlImporter().ImportDomain(File.ReadAllText("Packages/com.andersongacfilho.htn-graph/Tests/EditMode/Hddl/Input/partial-order.hddl"));
        }

        private static HddlImportResult Network(string network)
        {
            return Import("(:task work :parameters ()) (:method work-go :parameters () :task (work) " + network + ") (:action a :parameters ()) (:action b :parameters ()) (:action c :parameters ())");
        }

        private static string[] Subtasks(HddlImportResult result)
        {
            return result.Domain.Compounds[0].Methods[0].Subtasks.Select(s => s.Id).ToArray();
        }
    }
}
