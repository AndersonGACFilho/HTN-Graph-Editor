namespace HtnGraph.Tests.Hddl
{
    using System.Collections.Generic;
    using System.IO;
    using HtnGraph.Conditions;
    using HtnGraph.Domain;
    using HtnGraph.Effects;
    using HtnGraph.Hddl;
    using NUnit.Framework;
    using static HddlTestDomains;

    /// <summary>Tests of the HDDL domain export.</summary>
    public class HddlExporterTests
    {
        private static readonly HddlExporter NoComments = new HddlExporter(new HddlExportOptions(false));

        /// <summary>Rule 11: the guideline example byte for byte.</summary>
        [Test]
        public void ExportDomain_GuidelineExample_MatchesExpectedText()
        {
            var expected = File.ReadAllText("Packages/com.andersongacfilho.htn-graph/Tests/EditMode/Hddl/Expected/guideline-example.hddl");

            Assert.That(NoComments.ExportDomain(Guideline()).Text, Is.EqualTo(expected));
        }

        /// <summary>No method precondition, no :htn-method-prec.</summary>
        [Test]
        public void ExportDomain_NoMethodPreconditions_OmitsMethodPrecRequirement()
        {
            Assert.That(NoComments.ExportDomain(Single()).Text, Does.Contain("(:requirements :htn)"));
        }

        /// <summary>No negative literal, no :negative-preconditions.</summary>
        [Test]
        public void ExportDomain_NoNegativeLiteral_OmitsNegativePreconditionsRequirement()
        {
            Assert.That(NoComments.ExportDomain(Single(Fact("ready", true))).Text, Does.Contain("(:requirements :htn :htn-method-prec)"));
        }

        /// <summary>An invariant is written as a precondition.</summary>
        [Test]
        public void ExportDomain_Invariant_WrittenAsPrecondition()
        {
            Assert.That(NoComments.ExportDomain(Single(Fact("ready", true), Fact("lit", true))).Text, Does.Contain(":precondition (and (ready) (lit))"));
        }

        /// <summary>An invariant is reported.</summary>
        [Test]
        public void ExportDomain_Invariant_ReportsInvariantAsPrecondition()
        {
            Assert.That(Kinds(Single(invariant: Fact("lit", true))), Does.Contain(HddlLossKind.InvariantAsPrecondition));
        }

        /// <summary>An arithmetic effect is omitted and reported.</summary>
        [Test]
        public void ExportDomain_ArithmeticEffect_ReportsArithmeticEffect()
        {
            var domain = Single(effects: new EffectSet("Spend", EffectType.PlanOnly, new Effect("Ammo", EffectOperator.Add, -1)));

            Assert.That((Kinds(domain).Contains(HddlLossKind.ArithmeticEffect), NoComments.ExportDomain(domain).Text.Contains(":effect")), Is.EqualTo((true, false)));
        }

        /// <summary>A Not effect is omitted and reported.</summary>
        [Test]
        public void ExportDomain_NotEffect_ReportsNotEffect()
        {
            Assert.That(Kinds(Single(effects: new EffectSet("Flip", EffectType.PlanOnly, new Effect("lit", EffectOperator.Not)))), Does.Contain(HddlLossKind.NotEffect));
        }

        /// <summary>Ammo > 0 is omitted and reported.</summary>
        [Test]
        public void ExportDomain_NumericCondition_ReportsNonBooleanCondition()
        {
            var domain = Single(Constraint.Named("Armed", c => c.Greater("Ammo", 0)));

            Assert.That((Kinds(domain).Contains(HddlLossKind.NonBooleanCondition), NoComments.ExportDomain(domain).Text.Contains(":precondition")), Is.EqualTo((true, false)));
        }

        /// <summary>A method without subtasks has no task network.</summary>
        [Test]
        public void ExportDomain_EmptyMethod_HasNoTaskNetworkClause()
        {
            Assert.That(NoComments.ExportDomain(Single(withSubtask: false)).Text, Does.Not.Contain(":ordered-subtasks"));
        }

        /// <summary>The Behavior tag is reported.</summary>
        [Test]
        public void ExportDomain_BehaviorTag_ReportsBehaviorTag()
        {
            Assert.That(Kinds(Single(behavior: true)), Does.Contain(HddlLossKind.BehaviorTag));
        }

        /// <summary>A structural error other than action bindings blocks the export.</summary>
        [Test]
        public void ExportDomain_UnknownReference_ReturnsNotSucceeded()
        {
            var exporter = new HddlExporter(new HddlExportOptions(false), new DomainValidator(null, new IDomainValidationRule[] { new UnknownReferenceRule() }));
            var result = exporter.ExportDomain(Single());

            Assert.That((result.Succeeded, result.Text), Is.EqualTo((false, string.Empty)));
        }

        /// <summary>Unbound actions do not block the export.</summary>
        [Test]
        public void ExportDomain_OnlyUnboundActions_Succeeds()
        {
            var work = new CompoundTask("work", "work");
            work.AddMethod(new Method("work.go", "work.go", new Constraint[0], new ITask[] { new PrimitiveTask("step", "step", null) }));
            var result = NoComments.ExportDomain(new Domain("work", "work", new[] { work }));

            Assert.That((result.Succeeded, result.Validation.HasErrors), Is.EqualTo((true, true)));
        }

        /// <summary>Two exports are byte-identical.</summary>
        [Test]
        public void ExportDomain_TwoRuns_ProduceIdenticalText()
        {
            var exporter = new HddlExporter();

            Assert.That(exporter.ExportDomain(Guideline()).Text, Is.EqualTo(exporter.ExportDomain(Guideline()).Text));
        }

        private static Constraint Fact(string key, bool value)
        {
            return Constraint.Named(key + " " + value, c => c.Is(key, value));
        }

        private static List<HddlLossKind> Kinds(Domain domain)
        {
            var kinds = new List<HddlLossKind>();
            foreach (var item in NoComments.ExportDomain(domain).Losses.Items)
            {
                kinds.Add(item.Kind);
            }

            return kinds;
        }

        private sealed class UnknownReferenceRule : IDomainValidationRule
        {
            public void Check(HtnGraph.Domain.Domain domain, ICollection<ValidationIssue> issues)
            {
                issues.Add(new ValidationIssue(ValidationSeverity.Error, "unknown-reference", ValidationElementKind.Method, "work.go", "Method 'work.go' references an unknown task."));
            }
        }
    }
}
