namespace HtnGraph.Tests.Domain
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using HtnGraph.Conditions;
    using HtnGraph.Domain;
    using HtnGraph.Effects;
    using NUnit.Framework;

    /// <summary>Tests of the built-in validation rules and the validator.</summary>
    public class DomainValidatorTests
    {
        /// <summary>A valid domain with every action registered has no issues.</summary>
        [Test]
        public void Validate_ValidDomainAllActionsRegistered_ReturnsEmptyReport()
        {
            var builder = new DomainBuilder("D");
            builder.Compound("Attack").Method("Fire").Condition("Can Shoot", c => c.Greater("Ammo", 0)).Action("Shoot").Do("demo.shoot");

            Assert.That(Validate(builder.Build(), "demo.shoot").Issues, Is.Empty);
        }

        /// <summary>A primitive without an action is an error.</summary>
        [Test]
        public void Validate_PrimitiveWithoutAction_ReportsError()
        {
            var builder = new DomainBuilder("D");
            builder.Compound("Attack").Method("Fire").Action("Shoot");

            Assert.That(Codes(Validate(builder.Build())), Is.EqualTo(new[] { "Error primitive-without-action shoot" }));
        }

        /// <summary>An action unknown to the catalog is an error.</summary>
        [Test]
        public void Validate_UnregisteredActionWithCatalog_ReportsError()
        {
            var builder = new DomainBuilder("D");
            builder.Compound("Attack").Method("Fire").Action("Shoot").Do("demo.shoot");

            Assert.That(Codes(Validate(builder.Build(), "demo.other")), Is.EqualTo(new[] { "Error unregistered-action shoot" }));
        }

        /// <summary>Without a catalog, action registration is not checked.</summary>
        [Test]
        public void Validate_UnregisteredActionWithoutCatalog_ReportsNothing()
        {
            var builder = new DomainBuilder("D");
            builder.Compound("Attack").Method("Fire").Action("Shoot").Do("demo.shoot");

            Assert.That(new DomainValidator().Validate(builder.Build()).Issues, Is.Empty);
        }

        /// <summary>A method ID whose prefix is not its compound warns.</summary>
        [Test]
        public void Validate_MethodPrefixDiffersFromCompound_ReportsWarning()
        {
            var builder = new DomainBuilder("D");
            builder.Compound("Combat").Method("Reload", "attack.reload").Action("Reload").Do("demo.reload");

            Assert.That(
                Validate(builder.Build(), "demo.reload").Issues.Single().Message,
                Is.EqualTo("Method 'attack.reload' belongs to compound 'combat' but its ID prefix is 'attack'."));
        }

        /// <summary>A qualified method under its qualified compound does not warn.</summary>
        [Test]
        public void Validate_QualifiedMethodMatchingQualifiedCompound_ReportsNothing()
        {
            var combat = new DomainBuilder("Combat");
            combat.Compound("Attack").Method("Fire").Action("Shoot").Do("demo.shoot");
            var host = new DomainBuilder("Host").Include(combat.Build()).Build();

            Assert.That(Validate(host, "demo.shoot").Issues, Is.Empty);
        }

        /// <summary>A key in a precondition and in an invariant warns.</summary>
        [Test]
        public void Validate_SameKeyInPreconditionAndInvariant_ReportsWarning()
        {
            var builder = new DomainBuilder("D");
            builder.Compound("Route").Method("Safe")
                .Condition("Danger seen", c => c.Is("danger", true))
                .Invariant("Danger stays", c => c.Is("danger", true))
                .Action("Walk").Do("demo.walk");

            Assert.That(Codes(Validate(builder.Build(), "demo.walk")), Is.EqualTo(new[] { "Warning precondition-invariant-same-key route.safe" }));
        }

        /// <summary>Two shared keys give one warning each.</summary>
        [Test]
        public void Validate_TwoSharedKeys_ReportsOneWarningPerKey()
        {
            var builder = new DomainBuilder("D");
            builder.Compound("Route").Method("Safe")
                .Condition("Seen", c => c.Is("a", true).Is("b", true))
                .Invariant("Stays", c => c.Is("b", true).Is("a", true))
                .Action("Walk").Do("demo.walk");

            Assert.That(Validate(builder.Build(), "demo.walk").Count(ValidationSeverity.Warning), Is.EqualTo(2));
        }

        /// <summary>A method without subtasks is reported as info.</summary>
        [Test]
        public void Validate_MethodWithoutSubtasks_ReportsInfo()
        {
            var builder = new DomainBuilder("D");
            builder.Compound("Ensure Has Key").Method("Already Has Key").Condition("Has Key", c => c.Is("has_key", true));

            Assert.That(Codes(Validate(builder.Build())), Is.EqualTo(new[] { "Info method-without-subtasks ensure_has_key.already_has_key" }));
        }

        /// <summary>An invariant written by a direct subtask warns.</summary>
        [Test]
        public void Validate_InvariantWrittenByDirectSubtask_ReportsWarning()
        {
            Assert.That(Codes(Validate(SafeRoute(writeInvariant: true), "demo.walk")), Does.Contain("Warning invariant-written-in-subtree route.safe"));
        }

        /// <summary>An invariant written through a nested compound warns.</summary>
        [Test]
        public void Validate_InvariantWrittenThroughNestedCompound_ReportsWarning()
        {
            var builder = new DomainBuilder("D");
            builder.Compound("Route").Method("Safe")
                .Invariant("Dangerous", c => c.Is("route_is_dangerous", true))
                .Call("Cross");
            builder.Compound("Cross").Method("Jump")
                .Action("Jump").Do("demo.jump").Effect("Clear danger", EffectType.PlanAndExecute, e => e.Set("route_is_dangerous", false));

            Assert.That(Codes(Validate(builder.Build(), "demo.jump")), Does.Contain("Warning invariant-written-in-subtree route.safe"));
        }

        /// <summary>A PlanOnly effect also counts as a write.</summary>
        [Test]
        public void Validate_InvariantWrittenByPlanOnlyEffect_ReportsWarning()
        {
            var builder = new DomainBuilder("D");
            builder.Compound("Route").Method("Safe")
                .Invariant("Dangerous", c => c.Is("route_is_dangerous", true))
                .Action("Walk").Do("demo.walk").Effect("Predict", EffectType.PlanOnly, e => e.Set("route_is_dangerous", false));

            Assert.That(Codes(Validate(builder.Build(), "demo.walk")), Does.Contain("Warning invariant-written-in-subtree route.safe"));
        }

        /// <summary>An invariant nobody in the subtree writes does not warn.</summary>
        [Test]
        public void Validate_InvariantNotWrittenInSubtree_ReportsNothing()
        {
            Assert.That(Validate(SafeRoute(writeInvariant: false), "demo.walk").Issues, Is.Empty);
        }

        /// <summary>The warning names the writing primitive.</summary>
        [Test]
        public void Validate_InvariantWrittenInSubtree_MessageNamesPrimitive()
        {
            Assert.That(
                Validate(SafeRoute(writeInvariant: true), "demo.walk").Issues.Single().Message,
                Is.EqualTo("Invariant key 'route_is_dangerous' of method 'route.safe' is written by primitive 'walk' in the method's own subtree; the method would invalidate itself."));
        }

        /// <summary>A recursive subtree terminates.</summary>
        [Test]
        public void Validate_RecursiveSubtreeForInvariant_Terminates()
        {
            var builder = new DomainBuilder("D");
            builder.Compound("Patrol").Method("Loop")
                .Invariant("Awake", c => c.Is("awake", true))
                .Action("Walk").Do("demo.walk").End()
                .Call("Patrol");

            Assert.That(Validate(builder.Build(), "demo.walk").Issues, Is.Empty);
        }

        /// <summary>A self recursion with no condition warns.</summary>
        [Test]
        public void Validate_SelfRecursionWithoutConditions_ReportsWarning()
        {
            Assert.That(Codes(Validate(Attack(null, null), "demo.aim", "demo.shoot")), Is.EqualTo(new[] { "Warning unguarded-recursion attack" }));
        }

        /// <summary>A method precondition guards the recursion.</summary>
        [Test]
        public void Validate_SelfRecursionWithMethodPrecondition_ReportsNothing()
        {
            var hasAmmo = Constraint.Named("Has Ammo", c => c.Greater("Ammo", 0));

            Assert.That(Validate(Attack(hasAmmo, null), "demo.aim", "demo.shoot").Issues, Is.Empty);
        }

        /// <summary>A primitive with a precondition before the call guards the recursion.</summary>
        [Test]
        public void Validate_SelfRecursionAfterPrimitiveWithPrecondition_ReportsNothing()
        {
            var hasAmmo = Constraint.Named("Has Ammo", c => c.Greater("Ammo", 0));

            Assert.That(Validate(Attack(null, hasAmmo), "demo.aim", "demo.shoot").Issues, Is.Empty);
        }

        /// <summary>A constraint with no conditions does not guard.</summary>
        [Test]
        public void Validate_SelfRecursionWithEmptyConstraint_ReportsWarning()
        {
            Assert.That(Codes(Validate(Attack(new Constraint("Always"), null), "demo.aim", "demo.shoot")), Is.EqualTo(new[] { "Warning unguarded-recursion attack" }));
        }

        /// <summary>A mutual recursion gives one warning.</summary>
        [Test]
        public void Validate_MutualRecursionWithoutConditions_ReportsOneWarning()
        {
            Assert.That(Validate(MutualLoop()).Count(ValidationSeverity.Warning), Is.EqualTo(1));
        }

        /// <summary>The warning points at the smallest compound ID.</summary>
        [Test]
        public void Validate_MutualRecursion_ElementIsSmallestCompoundId()
        {
            Assert.That(Validate(MutualLoop()).Issues.Single(i => i.Code == ValidationCodes.UnguardedRecursion).ElementId, Is.EqualTo("loop_a"));
        }

        /// <summary>An additional rule runs after the built-in rules.</summary>
        [Test]
        public void Validate_AdditionalRule_RunsAfterBuiltInRules()
        {
            var builder = new DomainBuilder("D");
            builder.Compound("Attack").Method("Fire").Action("Shoot");
            var validator = new DomainValidator(null, new[] { new FixedRule() });

            Assert.That(validator.Validate(builder.Build()).Issues.Select(i => i.Code), Is.EqualTo(new[] { "primitive-without-action", "custom" }));
        }

        /// <summary>The same domain always gives the same text.</summary>
        [Test]
        public void Validate_SameDomainTwice_ProducesIdenticalText()
        {
            var domain = MutualLoop();

            Assert.That(Validate(domain).ToString(), Is.EqualTo(Validate(domain).ToString()));
        }

        /// <summary>A null domain is rejected.</summary>
        [Test]
        public void Validate_NullDomain_ThrowsArgumentNullException()
        {
            Assert.Throws<ArgumentNullException>(() => new DomainValidator().Validate(null));
        }

        private static ValidationReport Validate(HtnGraph.Domain.Domain domain, params string[] registered)
        {
            return new DomainValidator(new Catalog(registered)).Validate(domain);
        }

        private static string[] Codes(ValidationReport report)
        {
            return report.Issues.Select(i => i.Severity + " " + i.Code + " " + i.ElementId).ToArray();
        }

        private static HtnGraph.Domain.Domain SafeRoute(bool writeInvariant)
        {
            var builder = new DomainBuilder("D");
            var walk = builder.Compound("Route").Method("Safe")
                .Invariant("Dangerous", c => c.Is("route_is_dangerous", true))
                .Action("Walk").Do("demo.walk");
            walk.Effect("Move", EffectType.PlanAndExecute, e => e.Set(writeInvariant ? "route_is_dangerous" : "position", 1));
            return builder.Build();
        }

        private static HtnGraph.Domain.Domain Attack(Constraint methodCondition, Constraint aimCondition)
        {
            var builder = new DomainBuilder("D");
            var fire = builder.Compound("Attack").Method("Fire");
            if (methodCondition != null)
            {
                fire.Condition(methodCondition);
            }

            var aim = fire.Action("Aim").Do("demo.aim");
            if (aimCondition != null)
            {
                aim.Condition(aimCondition);
            }

            fire.Action("Shoot").Do("demo.shoot").End().Call("Attack");
            return builder.Build();
        }

        private static HtnGraph.Domain.Domain MutualLoop()
        {
            var builder = new DomainBuilder("D");
            builder.Compound("Loop B").Method("Go").Call("Loop A");
            builder.Compound("Loop A").Method("Go").Call("Loop B");
            return builder.Build();
        }

        private sealed class Catalog : IActionIdCatalog
        {
            private readonly HashSet<string> _ids;

            public Catalog(IEnumerable<string> ids)
            {
                _ids = new HashSet<string>(ids, StringComparer.Ordinal);
            }

            public bool Contains(string actionId)
            {
                return _ids.Contains(actionId);
            }
        }

        private sealed class FixedRule : IDomainValidationRule
        {
            public void Check(HtnGraph.Domain.Domain domain, ICollection<ValidationIssue> issues)
            {
                issues.Add(new ValidationIssue(ValidationSeverity.Error, "custom", ValidationElementKind.Domain, domain.Id, "Custom finding."));
            }
        }
    }
}
