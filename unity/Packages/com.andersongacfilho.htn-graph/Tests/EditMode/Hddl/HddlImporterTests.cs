namespace HtnGraph.Tests.Hddl
{
    using System.IO;
    using System.Linq;
    using HtnGraph.Conditions;
    using HtnGraph.Effects;
    using HtnGraph.Hddl;
    using NUnit.Framework;

    /// <summary>Tests of the HDDL domain import.</summary>
    public class HddlImporterTests
    {
        private const string Folder = "Packages/com.andersongacfilho.htn-graph/Tests/EditMode/Hddl/";

        /// <summary>The #37 example has three Primitives.</summary>
        [Test]
        public void ImportDomain_ExportedExampleWithoutComments_CreatesThreePrimitives()
        {
            Assert.That(Example().Domain.Primitives.Count, Is.EqualTo(3));
        }

        /// <summary>Every imported Primitive is left to bind.</summary>
        [Test]
        public void ImportDomain_ExportedExampleWithoutComments_ListsEveryPrimitiveAsUnbound()
        {
            Assert.That(Example().UnboundPrimitiveIds, Is.EqualTo(new[] { "acquire_a", "acquire_b", "acquire_c" }));
        }

        /// <summary>A hyphen becomes an underscore in the id.</summary>
        [Test]
        public void ImportDomain_HyphenatedName_SanitizesId()
        {
            var result = Import("(:task work :parameters ()) (:method work-go :parameters () :task (work) :ordered-subtasks (and (pick-up))) (:action pick-up :parameters ())");

            Assert.That(result.Domain.Primitives[0].Id, Is.EqualTo("pick_up"));
        }

        /// <summary>Methods keep their file order as port order.</summary>
        [Test]
        public void ImportDomain_MethodOrder_FollowsFileOrder()
        {
            Assert.That(Example().Domain.Compounds[0].Methods.Select(m => m.Id), Is.EqualTo(new[] { "get_c.get_c_has_a_and_b", "get_c.get_c_fetch_a_and_b" }));
        }

        /// <summary>(not (p)) is p Equal false.</summary>
        [Test]
        public void ImportDomain_NegativeLiteral_CreatesEqualFalseCondition()
        {
            var condition = Example().Domain.Compounds[0].Methods[0].Preconditions[0].Conditions[2];

            Assert.That((condition.Key, condition.Operator, condition.Expected.AsBool()), Is.EqualTo(("hasc", ConditionOperator.Equal, false)));
        }

        /// <summary>Without a comment an effect set gets the default type.</summary>
        [Test]
        public void ImportDomain_EffectWithoutComment_UsesDefaultEffectType()
        {
            var result = new HddlImporter(new HddlImportOptions(EffectType.PlanAndExecute)).ImportDomain(File.ReadAllText(Folder + "Expected/guideline-example.hddl"));

            Assert.That(result.Domain.Primitives[0].Effects[0].Type, Is.EqualTo(EffectType.PlanAndExecute));
        }

        /// <summary>A parameterized task is lifted HDDL.</summary>
        [Test]
        public void ImportDomain_ParameterizedTask_ReportsHddlParameters()
        {
            Assert.That(Codes(Import("(:task work :parameters (?x - place))")), Does.Contain(HddlIssueCodes.Parameters));
        }

        /// <summary>An import Error leaves no domain.</summary>
        [Test]
        public void ImportDomain_ParameterizedTask_ReturnsNullDomain()
        {
            Assert.That(Import("(:task work :parameters (?x - place))").Domain, Is.Null);
        }

        /// <summary>'or' is outside the fragment and the issue names its line.</summary>
        [Test]
        public void ImportDomain_OrInPrecondition_ReportsHddlUnsupportedConstruct()
        {
            var result = Import("(:task work :parameters ())\n(:method work-go :parameters () :task (work)\n  :precondition (or (p) (q)))");
            var issue = result.Report.Issues.First(i => i.Code == HddlIssueCodes.UnsupportedConstruct);

            Assert.That(issue.Message, Does.StartWith("line 6,"));
        }

        /// <summary>'when' effects are outside the fragment.</summary>
        [Test]
        public void ImportDomain_WhenEffect_ReportsHddlUnsupportedConstruct()
        {
            Assert.That(Codes(Import("(:action a :parameters () :effect (when (p) (q)))")), Does.Contain(HddlIssueCodes.UnsupportedConstruct));
        }

        /// <summary>A subtask must name a task or an action.</summary>
        [Test]
        public void ImportDomain_UnknownSubtask_ReportsHddlUnknownTask()
        {
            Assert.That(Codes(Import("(:task work :parameters ()) (:method work-go :parameters () :task (work) :ordered-subtasks (and (fly)))")), Does.Contain(HddlIssueCodes.UnknownTask));
        }

        /// <summary>An action defined twice is a duplicate.</summary>
        [Test]
        public void ImportDomain_DuplicateAction_ReportsHddlDuplicate()
        {
            Assert.That(Codes(Import("(:action a :parameters ()) (:action a :parameters ())")), Does.Contain(HddlIssueCodes.Duplicate));
        }

        /// <summary>A predicate used without declaration is declared with a warning.</summary>
        [Test]
        public void ImportDomain_UndeclaredPredicate_ReportsHddlUndeclaredPredicate()
        {
            Assert.That(Codes(Import("(:action a :parameters () :effect (and (z)))")), Does.Contain(HddlIssueCodes.UndeclaredPredicate));
        }

        /// <summary>A method precondition without :htn-method-prec is noted.</summary>
        [Test]
        public void ImportDomain_MethodPreconditionWithoutRequirement_ReportsHddlMethodPrecUndeclared()
        {
            var text = "(define (domain d) (:requirements :htn) (:predicates (p)) (:task work :parameters ()) (:method work-go :parameters () :task (work) :precondition (p)))";

            Assert.That(Codes(new HddlImporter().ImportDomain(text)), Does.Contain(HddlIssueCodes.MethodPrecUndeclared));
        }

        /// <summary>:effects is read as :effect.</summary>
        [Test]
        public void ImportDomain_EffectsKeyword_ReadAsEffect()
        {
            var result = Import("(:task work :parameters ()) (:method work-go :parameters () :task (work) :ordered-subtasks (and (a))) (:action a :parameters () :effects (and (p)))");

            Assert.That(result.Domain.Primitives[0].Effects[0].Effects[0].Key, Is.EqualTo("p"));
        }

        /// <summary>A syntax error names line and column.</summary>
        [Test]
        public void ImportDomain_UnbalancedParenthesis_ReportsLineAndColumn()
        {
            var result = new HddlImporter().ImportDomain("(define (domain d)\n  (:predicates (p))\n  (:task work :parameters ()\n");

            Assert.That(result.Report.Issues[0].Message, Does.StartWith("line 3, column 3:"));
        }

        internal static HddlImportResult Import(string body)
        {
            return new HddlImporter().ImportDomain("(define (domain d)\n  (:requirements :htn :htn-method-prec :negative-preconditions)\n  (:predicates (p) (q))\n" + body + ")");
        }

        internal static System.Collections.Generic.List<string> Codes(HddlImportResult result)
        {
            return result.Report.Issues.Select(i => i.Code).ToList();
        }

        private static HddlImportResult Example()
        {
            return new HddlImporter().ImportDomain(File.ReadAllText(Folder + "Expected/guideline-example.hddl"));
        }
    }
}
