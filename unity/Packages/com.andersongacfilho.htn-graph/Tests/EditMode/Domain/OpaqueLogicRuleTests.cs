namespace HtnGraph.Tests.Domain
{
    using System.Linq;
    using HtnGraph.Conditions;
    using HtnGraph.Domain;
    using HtnGraph.Effects;
    using NUnit.Framework;

    /// <summary>Tests of the opaque-logic rule (#59).</summary>
    public class OpaqueLogicRuleTests
    {
        /// <summary>A custom constraint is reported.</summary>
        [Test]
        public void Validate_CustomConstraint_ReportsOpaqueInfo()
        {
            Assert.That(Opaque(Domain(Constraint.Custom("C", s => true), null)).Select(i => (i.ElementKind, i.Severity)), Is.EqualTo(new[] { (ValidationElementKind.Constraint, ValidationSeverity.Info) }));
        }

        /// <summary>A custom effect set is reported.</summary>
        [Test]
        public void Validate_CustomEffectSet_ReportsOpaqueInfo()
        {
            Assert.That(Opaque(Domain(null, EffectSet.Custom("E", EffectType.PlanOnly, s => { }))).Select(i => i.ElementKind), Is.EqualTo(new[] { ValidationElementKind.EffectSet }));
        }

        /// <summary>The message names the origin.</summary>
        [Test]
        public void Validate_OpaqueInfo_MessageNamesOrigin()
        {
            var issue = Opaque(Domain(Constraint.Custom("C", s => true, "/x/Domain.cs", 7), null)).Single();

            Assert.That(issue.Message, Is.EqualTo("Constraint 'C' is free logic (lambda at Domain.cs:7); its conditions are opaque to the graph, HDDL export and learning features."));
        }

        /// <summary>Constraints come before effect sets.</summary>
        [Test]
        public void Validate_ConstraintsBeforeEffectSets_KeepsLibraryOrder()
        {
            var issues = Opaque(Domain(Constraint.Custom("C", s => true), EffectSet.Custom("E", EffectType.PlanOnly, s => { })));

            Assert.That(issues.Select(i => i.ElementId), Is.EqualTo(new[] { "C", "E" }));
        }

        /// <summary>A data-only domain reports nothing.</summary>
        [Test]
        public void Validate_DataOnlyDomain_ReportsNoOpaqueInfo()
        {
            Assert.That(Opaque(Domain(new Constraint("D", new Condition("x", ConditionOperator.Equal, 1)), null)), Is.Empty);
        }

        /// <summary>A recursion guarded only by free logic is guarded.</summary>
        [Test]
        public void Validate_RecursionGuardedByCustom_ReportsNoUnguardedRecursion()
        {
            var step = new PrimitiveTask("step", "step", "test.step");
            var loop = new CompoundTask("loop", "loop");
            loop.AddMethod(new Method("loop.again", "again", new[] { Constraint.Custom("More", s => false) }, new ITask[] { step, loop }));
            var report = new DomainValidator().Validate(new HtnGraph.Domain.Domain("d", "d", new[] { loop }));

            Assert.That(report.Issues.Select(i => i.Code), Does.Not.Contain(ValidationCodes.UnguardedRecursion));
        }

        private static HtnGraph.Domain.Domain Domain(Constraint constraint, EffectSet effectSet)
        {
            var step = new PrimitiveTask("step", "step", "test.step", null, effectSet == null ? null : new[] { effectSet });
            var work = new CompoundTask("work", "work");
            work.AddMethod(new Method("work.go", "go", constraint == null ? new Constraint[0] : new[] { constraint }, new ITask[] { step }));
            return new HtnGraph.Domain.Domain("d", "d", new[] { work });
        }

        private static System.Collections.Generic.List<ValidationIssue> Opaque(HtnGraph.Domain.Domain domain)
        {
            return new DomainValidator().Validate(domain).Issues.Where(i => i.Code == ValidationCodes.OpaqueLogic).ToList();
        }
    }
}
