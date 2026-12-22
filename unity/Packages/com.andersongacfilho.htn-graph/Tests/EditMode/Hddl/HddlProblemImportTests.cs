namespace HtnGraph.Tests.Hddl
{
    using System.IO;
    using System.Linq;
    using HtnGraph.Hddl;
    using HtnGraph.World;
    using NUnit.Framework;

    /// <summary>Tests of the HDDL problem import.</summary>
    public class HddlProblemImportTests
    {
        /// <summary>A literal of :init is true.</summary>
        [Test]
        public void ImportProblem_InitLiteral_SetsTrue()
        {
            Assert.That(Fact(Problem("(:domain two) (:htn :parameters () :ordered-subtasks (and (first))) (:init (ready))"), "ready"), Is.EqualTo(WorldValue.FromBool(true)));
        }

        /// <summary>A declared predicate missing from :init is false (closed world).</summary>
        [Test]
        public void ImportProblem_DeclaredPredicateAbsent_SetsFalse()
        {
            Assert.That(Fact(Problem("(:domain two) (:htn :parameters () :ordered-subtasks (and (first))) (:init (ready))"), "lit"), Is.EqualTo(WorldValue.FromBool(false)));
        }

        /// <summary>The roots keep their written order.</summary>
        [Test]
        public void ImportProblem_HtnTasks_ReturnsRootsInOrder()
        {
            var result = Problem("(:domain two) (:htn :parameters () :ordered-subtasks (and (second) (first))) (:init)");

            Assert.That(result.Roots.Select(r => r.Id), Is.EqualTo(new[] { "second", "first" }));
        }

        /// <summary>:goal is ignored with a warning.</summary>
        [Test]
        public void ImportProblem_Goal_ReportsHddlGoalIgnored()
        {
            Assert.That(Codes(Problem("(:domain two) (:htn :parameters () :ordered-subtasks (and (first))) (:init) (:goal (and (ready)))")), Does.Contain(HddlIssueCodes.GoalIgnored));
        }

        /// <summary>A problem for another domain is rejected.</summary>
        [Test]
        public void ImportProblem_OtherDomain_ReportsHddlDomainMismatch()
        {
            Assert.That(Codes(Problem("(:domain other) (:htn :parameters () :ordered-subtasks (and (first))) (:init)")), Does.Contain(HddlIssueCodes.DomainMismatch));
        }

        /// <summary>Objects are lifted HDDL.</summary>
        [Test]
        public void ImportProblem_NonEmptyObjects_ReportsHddlParameters()
        {
            Assert.That(Codes(Problem("(:domain two) (:objects home - place) (:htn :parameters () :ordered-subtasks (and (first))) (:init)")), Does.Contain(HddlIssueCodes.Parameters));
        }

        private static HddlProblemImportResult Problem(string body)
        {
            var importer = new HddlImporter();
            var domain = importer.ImportDomain(File.ReadAllText("Packages/com.andersongacfilho.htn-graph/Tests/EditMode/Hddl/Input/two-tasks.hddl"));
            return importer.ImportProblem("(define (problem p) " + body + ")", domain);
        }

        private static WorldValue Fact(HddlProblemImportResult result, string key)
        {
            result.InitialState.TryGetValue(key, out var value);
            return value;
        }

        private static System.Collections.Generic.List<string> Codes(HddlProblemImportResult result)
        {
            return result.Report.Issues.Select(i => i.Code).ToList();
        }
    }
}
