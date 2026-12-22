namespace HtnGraph.Tests.Preferences
{
    using HtnGraph;
    using HtnGraph.Conditions;
    using HtnGraph.Preferences;
    using HtnGraph.World;
    using NUnit.Framework;
    using static PreferenceTestData;

    /// <summary>Tests of the ordered rule source.</summary>
    public class RulePreferenceSourceTests
    {
        /// <summary>When two rules match, the first declared wins.</summary>
        [Test]
        public void Evaluate_TwoRulesMatch_ReturnsFirstDeclared()
        {
            var source = new RulePreferenceSource("Guard", new[] { HurtRule("hurt", Cautious), HurtRule("also_hurt", Aggressive) }, Balanced);

            Assert.That(source.Evaluate(Context(State(("health", 10))), Objectives).Weights, Is.EqualTo(Cautious.Resolve(Objectives)));
        }

        /// <summary>No match gives the fallback.</summary>
        [Test]
        public void Evaluate_NoRuleMatches_ReturnsFallback()
        {
            var decision = new RulePreferenceSource("Guard", new[] { HurtRule("hurt", Cautious) }, Balanced).Evaluate(Context(State(("health", 90))), Objectives);

            Assert.That((decision.Weights, decision.Reason), Is.EqualTo((Balanced.Resolve(Objectives), "fallback 'Balanced'")));
        }

        /// <summary>The reason names the matching rule.</summary>
        [Test]
        public void Evaluate_RuleMatches_ReasonNamesRule()
        {
            var source = new RulePreferenceSource("Guard", new[] { HurtRule("hurt", Cautious) }, Balanced);

            Assert.That(source.Evaluate(Context(State(("health", 10))), Objectives).Reason, Is.EqualTo("rule 'hurt'"));
        }

        /// <summary>A missing blackboard key fails the fact condition.</summary>
        [Test]
        public void Evaluate_FactKeyMissing_RuleDoesNotMatch()
        {
            var source = new RulePreferenceSource("Guard", new[] { HurtRule("hurt", Cautious) }, Balanced);

            Assert.That(source.Evaluate(Context(State()), Objectives).Reason, Is.EqualTo("fallback 'Balanced'"));
        }

        /// <summary>A missing signal fails the signal condition.</summary>
        [Test]
        public void Evaluate_SignalMissing_RuleDoesNotMatch()
        {
            var source = new RulePreferenceSource("Guard", new[] { HardRule() }, Balanced);

            Assert.That(source.Evaluate(Context(State()), Objectives).Reason, Is.EqualTo("fallback 'Balanced'"));
        }

        /// <summary>A signal above the threshold matches.</summary>
        [Test]
        public void Evaluate_SignalAboveThreshold_RuleMatches()
        {
            var signals = new ExternalSignals();
            signals.Set("difficulty", 3);

            Assert.That(new RulePreferenceSource("Guard", new[] { HardRule() }, Balanced).Evaluate(Context(State(), signals), Objectives).Reason, Is.EqualTo("rule 'hard'"));
        }

        /// <summary>A fact of the wrong type throws.</summary>
        [Test]
        public void Evaluate_FactTypeError_ThrowsWorldValueException()
        {
            var source = new RulePreferenceSource("Guard", new[] { HurtRule("hurt", Cautious) }, Balanced);

            Assert.Throws<WorldValueException>(() => source.Evaluate(Context(State(("health", "low"))), Objectives));
        }

        /// <summary>Duplicate rule names are rejected.</summary>
        [Test]
        public void Constructor_DuplicateRuleNames_ThrowsArgumentException()
        {
            Assert.That(
                () => new RulePreferenceSource("Guard", new[] { HurtRule("hurt", Cautious), HurtRule("hurt", Aggressive) }, Balanced),
                Throws.ArgumentException.With.Message.StartsWith("Rule names must be unique; repeated: hurt."));
        }

        /// <summary>Validation resolves every rule profile.</summary>
        [Test]
        public void Validate_RuleProfileWithUnknownObjective_ThrowsArgumentException()
        {
            var source = new RulePreferenceSource("Guard", new[] { HurtRule("hurt", Profile("Typo", ("rsik", 1))) }, Balanced);

            Assert.Throws<System.ArgumentException>(() => source.Validate(Objectives));
        }

        private static PreferenceRule HardRule()
        {
            return new PreferenceRule("hard", null, new[] { new SignalCondition("difficulty", ConditionOperator.Greater, 2) }, Aggressive);
        }
    }
}
