namespace HtnGraph.Tests.Native
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using HtnGraph.Conditions;
    using HtnGraph.Effects;
    using HtnGraph.Native;
    using HtnGraph.World;
    using NUnit.Framework;

    /// <summary>
    /// Parity of the native core with the C# core while both exist (#61): the worked examples of #9
    /// (conditions, constraints, evaluation and its reports, the builder, libraries), #10 (effects,
    /// the Default, effect sets, libraries) and the condition and effect free logic of #59, evaluated
    /// by the C# core and through the native adapter, give the same results, reports, exception
    /// types and messages.
    /// </summary>
    public class ConditionEffectParityTests
    {
        private const string Origin = "/src/Npc/Domain.cs";
        private const int Line = 42;

        /// <summary>A worked example gives the same outcome (result, or exception type and message) in both cores.</summary>
        /// <param name="managed">The example in the C# core.</param>
        /// <param name="native">The example through the native adapter.</param>
        [TestCaseSource(nameof(ConditionCases))]
        [TestCaseSource(nameof(ConstraintCases))]
        [TestCaseSource(nameof(LibraryCases))]
        [TestCaseSource(nameof(EffectCases))]
        [TestCaseSource(nameof(EffectSetCases))]
        [TestCaseSource(nameof(FreeLogicCases))]
        public void WorkedExample_NativeCore_MatchesTheCSharpCore(Func<string> managed, Func<string> native)
        {
            Assert.That(Outcome(native), Is.EqualTo(Outcome(managed)));
        }

        // #9 rules 1 to 3 and the condition errors.
        private static IEnumerable<TestCaseData> ConditionCases()
        {
            yield return Case(
                "Condition_MissingKey_Fails",
                () => Bool(new Condition("Ammo", ConditionOperator.Greater, 0).IsSatisfied(new WorldState())),
                () => Native(d =>
                {
                    var c = d.AddConstraint("c", b => b.Greater("Ammo", 0));
                    return s => Bool(s.IsSatisfied(c));
                }));
            yield return Case(
                "Condition_EqualValue_Holds",
                () => Bool(new Condition("HasA", ConditionOperator.Equal, true).IsSatisfied(State(("HasA", true)))),
                () => Native(d =>
                {
                    var c = d.AddConstraint("c", b => b.Is("HasA", true));
                    return s => Bool(Set(d, s, ("HasA", true)).IsSatisfied(c));
                }));
            yield return Case(
                "Condition_BoolKeyComparedWithOne_Fails",
                () => Bool(new Condition("Flag", ConditionOperator.Equal, 1).IsSatisfied(State(("Flag", true)))),
                () => Native(d =>
                {
                    var c = d.AddConstraint("c", b => b.Is("Flag", 1));
                    return s => Bool(Set(d, s, ("Flag", true)).IsSatisfied(c));
                }));
            yield return Case(
                "Condition_GreaterOnBoolKey_ThrowsNamingTheCondition",
                () => Bool(new Condition("Flag", ConditionOperator.Greater, 0).IsSatisfied(State(("Flag", true)))),
                () => Native(d =>
                {
                    var c = d.AddConstraint("c", b => b.Greater("Flag", 0));
                    return s => Bool(Set(d, s, ("Flag", true)).IsSatisfied(c));
                }));
            yield return Case(
                "Condition_GreaterWithStringExpected_Throws",
                () => new Condition("a", ConditionOperator.Greater, "x").ToString(),
                () => Native(d => Name(d, d.AddConstraint("c", b => b.Greater("a", "x")))));
            yield return Case(
                "Condition_GreaterWithBoolExpected_Throws",
                () => new ConditionListBuilder().Greater("a", true).ToList().Count.ToString(),
                () => Native(d => Name(d, d.AddConstraint("c", b => b.Greater("a", true)))));
            yield return Case(
                "Condition_UndefinedOperator_Throws",
                () => new Condition("a", (ConditionOperator)99, 1).ToString(),
                () => Native(d => Name(d, d.AddConstraint("c", b => b.AddCondition("a", (ConditionOperator)99, 1)))));
            yield return Case(
                "Condition_StringExpected_TextQuotesIt",
                () => new Condition("Name", ConditionOperator.Equal, "Bob").ToString(),
                () => Native(d => Texts(d, d.AddConstraint("c", b => b.Is("Name", "Bob")))));
            yield return Case(
                "Condition_LessOrEqual_TextUsesTheSpecSymbol",
                () => new Condition("Speed", ConditionOperator.LessOrEqual, 2.5).ToString(),
                () => Native(d => Texts(d, d.AddConstraint("c", b => b.LessOrEqual("Speed", 2.5)))));
            yield return Case(
                "Condition_GreaterAndBool_Texts",
                () => new Condition("Ammo", ConditionOperator.Greater, 0) + ", " + new Condition("HasA", ConditionOperator.Equal, true),
                () => Native(d => Texts(d, d.AddConstraint("c", b => b.Greater("Ammo", 0).Is("HasA", true)))));
        }

        // #9 rules 4 to 12: constraints, the builder, reports and lists.
        private static IEnumerable<TestCaseData> ConstraintCases()
        {
            yield return Case(
                "Constraint_BlankName_Throws",
                () => new Constraint("   ").Name,
                () => Native(d => Name(d, d.AddConstraint("   ", b => { }))));
            yield return Case(
                "Constraint_NullName_Throws",
                () => new Constraint(null).Name,
                () => Native(d => Name(d, d.AddConstraint(null, b => { }))));
            yield return Case(
                "Constraint_NameWithSpaces_IsTrimmed",
                () => new Constraint("  Has A  ").Name,
                () => Native(d => Name(d, d.AddConstraint("  Has A  ", b => { }))));
            yield return Case(
                "Constraint_NoConditions_Holds",
                () => Bool(new Constraint("Always").IsSatisfied(new WorldState())),
                () => Native(d =>
                {
                    var c = d.AddConstraint("Always", b => { });
                    return s => Bool(s.IsSatisfied(c));
                }));
            yield return Case(
                "Constraint_AllHold_Holds",
                () => Bool(HasAAndB().IsSatisfied(State(("HasA", true), ("HasB", true)))),
                () => Native(d =>
                {
                    var c = NativeHasAAndB(d);
                    return s => Bool(Set(d, s, ("HasA", true), ("HasB", true)).IsSatisfied(c));
                }));
            yield return Case(
                "Constraint_OneFails_Fails",
                () => Bool(HasAAndB().IsSatisfied(State(("HasA", true), ("HasB", false)))),
                () => Native(d =>
                {
                    var c = NativeHasAAndB(d);
                    return s => Bool(Set(d, s, ("HasA", true), ("HasB", false)).IsSatisfied(c));
                }));
            yield return Case(
                "Constraint_FirstFailsSecondWouldThrow_Fails",
                () => Bool(Constraint.Named("c", c => c.Is("Missing", true).Greater("Flag", 0)).IsSatisfied(State(("Flag", true)))),
                () => Native(d =>
                {
                    var c = d.AddConstraint("c", b => b.Is("Missing", true).Greater("Flag", 0));
                    return s => Bool(Set(d, s, ("Flag", true)).IsSatisfied(c));
                }));
            yield return Case(
                "Constraint_RangeOnSameKey_EvaluatesBoth",
                () => Bool(Constraint.Named("Hurt", c => c.Greater("Health", 20).Less("Health", 50)).IsSatisfied(State(("Health", 60)))),
                () => Native(d =>
                {
                    var c = d.AddConstraint("Hurt", b => b.Greater("Health", 20).Less("Health", 50));
                    return s => Bool(Set(d, s, ("Health", 60)).IsSatisfied(c));
                }));
            yield return Case(
                "Constraint_TwoFail_ReportsBothInOrder",
                () => Report(HasAAndB().FindUnsatisfied(State(("HasA", false)))),
                () => Native(d =>
                {
                    var c = NativeHasAAndB(d);
                    return s => Report(Set(d, s, ("HasA", false)).FindUnsatisfied(new[] { c }));
                }));
            yield return Case(
                "Constraint_LaterConditionTypeError_ReportThrows",
                () => Report(Constraint.Named("c", c => c.Is("Missing", true).Greater("Flag", 0)).FindUnsatisfied(State(("Flag", true)))),
                () => Native(d =>
                {
                    var c = d.AddConstraint("c", b => b.Is("Missing", true).Greater("Flag", 0));
                    return s => Report(Set(d, s, ("Flag", true)).FindUnsatisfied(new[] { c }));
                }));
            yield return Case(
                "Constraint_AllHold_ReportIsEmpty",
                () => Report(HasAAndB().FindUnsatisfied(State(("HasA", true), ("HasB", true)))),
                () => Native(d =>
                {
                    var c = NativeHasAAndB(d);
                    return s => Report(Set(d, s, ("HasA", true), ("HasB", true)).FindUnsatisfied(new[] { c }));
                }));
            yield return Case(
                "Constraint_StringActual_ReportQuotesIt",
                () => Report(Constraint.Named("Is Bob", c => c.Is("Name", "Bob")).FindUnsatisfied(State(("Name", "Al")))),
                () => Native(d =>
                {
                    var c = d.AddConstraint("Is Bob", b => b.Is("Name", "Bob"));
                    return s => Report(Set(d, s, ("Name", "Al")).FindUnsatisfied(new[] { c }));
                }));
            yield return Case(
                "Constraint_NamedCanShoot_BuildsTwoConditionsInOrder",
                () => string.Join(", ", Constraint.Named("Can Shoot", c => c.Greater("Ammo", 0).IsNot("Reloading", true)).Conditions),
                () => Native(d => Texts(d, d.AddConstraint("Can Shoot", b => b.Greater("Ammo", 0).IsNot("Reloading", true)))));
            yield return Case(
                "Builder_FirstFaultyCall_Wins",
                () => Constraint.Named("c", c => c.Is("a", 1).Greater("b", "x").Less("c", true)).Name,
                () => Native(d => Name(d, d.AddConstraint("c", b => b.Is("a", 1).Greater("b", "x").Less("c", true)))));
            yield return Case(
                "Builder_FaultyCallAndBlankName_ReportsTheCall",
                () => Constraint.Named(" ", c => c.Greater("a", "x")).Name,
                () => Native(d => Name(d, d.AddConstraint(" ", b => b.Greater("a", "x")))));
            yield return Case(
                "Evaluation_EmptyList_Holds",
                () => Bool(ConstraintEvaluation.AreSatisfied(new Constraint[0], new WorldState())),
                () => Native(d => s => Bool(s.AreSatisfied(new int[0]))));
            yield return Case(
                "Evaluation_SecondConstraintFails_Fails",
                () => Bool(ConstraintEvaluation.AreSatisfied(
                    new[] { Constraint.Named("A", c => c.Is("a", 1)), Constraint.Named("B", c => c.Is("b", 2)) }, State(("a", 1), ("b", 3)))),
                () => Native(d =>
                {
                    var ids = new[] { d.AddConstraint("A", b => b.Is("a", 1)), d.AddConstraint("B", b => b.Is("b", 2)) };
                    return s => Bool(Set(d, s, ("a", 1), ("b", 3)).AreSatisfied(ids));
                }));
            yield return Case(
                "Evaluation_TwoConstraints_ReportKeepsTheirOrder",
                () => Report(ConstraintEvaluation.FindUnsatisfied(
                    new[] { Constraint.Named("First", c => c.Is("a", 1)), Constraint.Named("Second", c => c.Is("b", 2)) }, new WorldState())),
                () => Native(d =>
                {
                    var ids = new[] { d.AddConstraint("First", b => b.Is("a", 1)), d.AddConstraint("Second", b => b.Is("b", 2)) };
                    return s => Report(s.FindUnsatisfied(ids));
                }));
            yield return Case(
                "Evaluation_RuleTwelveFirstExample_Keys",
                () => Keys(ConstraintEvaluation.FindUnsatisfiedKeys(RuleTwelve(), State(("y", 2)))),
                () => Native(d =>
                {
                    var ids = NativeRuleTwelve(d);
                    return s => Keys(Set(d, s, ("y", 2)).FindUnsatisfiedKeys(ids));
                }));
            yield return Case(
                "Evaluation_RuleTwelveSecondExample_Keys",
                () => Keys(ConstraintEvaluation.FindUnsatisfiedKeys(RuleTwelve(), State(("x", 5), ("y", 0)))),
                () => Native(d =>
                {
                    var ids = NativeRuleTwelve(d);
                    return s => Keys(Set(d, s, ("x", 5), ("y", 0)).FindUnsatisfiedKeys(ids));
                }));
            yield return Case(
                "Evaluation_RuleTwelveSecondExample_Report",
                () => Report(ConstraintEvaluation.FindUnsatisfied(RuleTwelve(), State(("x", 5), ("y", 0)))),
                () => Native(d =>
                {
                    var ids = NativeRuleTwelve(d);
                    return s => Report(Set(d, s, ("x", 5), ("y", 0)).FindUnsatisfied(ids));
                }));
        }

        // #9 rule 14 and #10 rule 14: names unique (ordinal), order kept, unknown names.
        private static IEnumerable<TestCaseData> LibraryCases()
        {
            yield return Case(
                "ConstraintLibrary_DuplicateName_Throws",
                () => new ConstraintLibrary(new[] { Constraint.Named("Ready", c => c.Is("a", 1)), Constraint.Named("Ready", c => c.Is("b", 2)) }).Count.ToString(),
                () => Native(d =>
                {
                    d.AddConstraint("Ready", b => b.Is("a", 1));
                    d.AddConstraint("Ready", b => b.Is("b", 2));
                    return s => d.ConstraintCount.ToString();
                }));
            yield return Case(
                "ConstraintLibrary_EqualDuplicate_Throws",
                () =>
                {
                    var ready = Constraint.Named("Ready", c => c.Is("a", 1));
                    return new ConstraintLibrary(new[] { ready, ready }).Count.ToString();
                },
                () => Native(d =>
                {
                    d.AddConstraint("Ready", b => b.Is("a", 1));
                    d.AddConstraint("Ready", b => b.Is("a", 1));
                    return s => d.ConstraintCount.ToString();
                }));
            yield return Case(
                "ConstraintLibrary_KnownName_IsFound",
                () => new ConstraintLibrary(new[] { Constraint.Named("Ready", c => c.Is("a", 1)) }).TryGet("Ready", out var found) + " " + found.Name,
                () => Native(d =>
                {
                    d.AddConstraint("Ready", b => b.Is("a", 1));
                    return s => d.TryGetConstraint("Ready", out var found) + " " + d.ConstraintAt(found).Name;
                }));
            yield return Case(
                "ConstraintLibrary_NameDifferingInCase_IsNotFound",
                () => Bool(new ConstraintLibrary(new[] { Constraint.Named("Ready", c => c.Is("a", 1)) }).TryGet("ready", out _)),
                () => Native(d =>
                {
                    d.AddConstraint("Ready", b => b.Is("a", 1));
                    return s => Bool(d.TryGetConstraint("ready", out _));
                }));
            yield return Case(
                "ConstraintLibrary_UnknownName_GetThrows",
                () => ConstraintLibrary.Empty.Get("Ready").Name,
                () => Native(d => s => d.GetConstraint("Ready").ToString()));
            yield return Case(
                "ConstraintLibrary_Constraints_KeepGivenOrder",
                () => string.Join(", ", new ConstraintLibrary(new[] { Constraint.Named("Zeta", c => c.Is("a", 1)), Constraint.Named("Alpha", c => c.Is("b", 1)) })
                    .Constraints.Select(c => c.Name)),
                () => Native(d =>
                {
                    d.AddConstraint("Zeta", b => b.Is("a", 1));
                    d.AddConstraint("Alpha", b => b.Is("b", 1));
                    return s => string.Join(", ", Enumerable.Range(0, d.ConstraintCount).Select(i => d.ConstraintAt(i).Name));
                }));
            yield return Case(
                "ConstraintLibrary_Empty_CountIsZero",
                () => ConstraintLibrary.Empty.Count.ToString(),
                () => Native(d => s => d.ConstraintCount.ToString()));
            yield return Case(
                "EffectLibrary_DuplicateName_Throws",
                () => new EffectLibrary(new[] { new EffectSet("Shoot", EffectType.PlanOnly), new EffectSet("Shoot", EffectType.PlanAndExecute) }).Count.ToString(),
                () => Native(d =>
                {
                    d.AddEffectSet("Shoot", EffectType.PlanOnly, e => { });
                    d.AddEffectSet("Shoot", EffectType.PlanAndExecute, e => { });
                    return s => d.EffectSetCount.ToString();
                }));
            yield return Case(
                "EffectLibrary_KnownName_IsFound",
                () => new EffectLibrary(new[] { new EffectSet("Shoot", EffectType.PlanOnly) }).TryGet("Shoot", out var found) + " " + found.Name,
                () => Native(d =>
                {
                    d.AddEffectSet("Shoot", EffectType.PlanOnly, e => { });
                    return s => d.TryGetEffectSet("Shoot", out var found) + " " + d.EffectSetAt(found).Name;
                }));
            yield return Case(
                "EffectLibrary_UnknownName_GetThrows",
                () => EffectLibrary.Empty.Get("Shoot").Name,
                () => Native(d => s => d.GetEffectSet("Shoot").ToString()));
            yield return Case(
                "EffectLibrary_EffectSets_KeepGivenOrder",
                () => string.Join(", ", new EffectLibrary(new[] { new EffectSet("Zeta", EffectType.PlanOnly), new EffectSet("Alpha", EffectType.PlanOnly) })
                    .EffectSets.Select(e => e.Name)),
                () => Native(d =>
                {
                    d.AddEffectSet("Zeta", EffectType.PlanOnly, e => { });
                    d.AddEffectSet("Alpha", EffectType.PlanOnly, e => { });
                    return s => string.Join(", ", Enumerable.Range(0, d.EffectSetCount).Select(i => d.EffectSetAt(i).Name));
                }));
        }

        // #10 rules 1 to 8 and 15: creating and applying effects, the Default, texts.
        private static IEnumerable<TestCaseData> EffectCases()
        {
            yield return EffectCase("Effect_SetOnMissingKey_WritesValue", "HasC", EffectOperator.Set, true, null, null);
            yield return EffectCase("Effect_SetOnExistingKey_Overwrites", "HasC", EffectOperator.Set, true, null, false);
            yield return EffectCase("Effect_AddOnExistingKey_AddsOperand", "Ammo", EffectOperator.Add, 2, null, 3);
            yield return EffectCase("Effect_AddWithDefaultOnMissingKey_StartsFromDefault", "Ammo", EffectOperator.Add, -1, 10, null);
            yield return EffectCase("Effect_AddWithDefaultOnExistingKey_IgnoresDefault", "Ammo", EffectOperator.Add, -1, 10, 3);
            yield return EffectCase("Effect_AddWithoutDefaultOnMissingKey_Throws", "Ammo", EffectOperator.Add, -1, null, null);
            yield return EffectCase("Effect_NotWithDefaultOnMissingKey_NegatesDefault", "WeaponReady", EffectOperator.Not, default, true, null);
            yield return EffectCase("Effect_NotWithoutDefaultOnMissingKey_Throws", "WeaponReady", EffectOperator.Not, default, null, null);
            yield return EffectCase("Effect_NotOnTrue_WritesFalse", "WeaponReady", EffectOperator.Not, default, null, true);
            yield return EffectCase("Effect_AddOnBool_ThrowsNamingTheEffect", "Ammo", EffectOperator.Add, 1, null, true);
            yield return EffectCase("Effect_FloorDivideOnNegativeKey_Floors", "x", EffectOperator.FloorDivide, 2, null, -7);
            yield return EffectCase("Effect_ZeroToANegativePower_ThrowsDivideByZero", "Gold", EffectOperator.Power, -1, null, 0);
            yield return EffectCase("Effect_IntOverflow_ThrowsOverflow", "Gold", EffectOperator.Add, 1, null, long.MaxValue);
            yield return EffectCase("Effect_FloatDivision_IsFloat", "Gold", EffectOperator.Divide, 2, null, 7);
            yield return EffectCase("Effect_SetWithDefault_Throws", "a", EffectOperator.Set, 1, 2, null);
            yield return EffectCase("Effect_AddWithStringValue_Throws", "a", EffectOperator.Add, "1", null, null);
            yield return EffectCase("Effect_AddWithBoolDefault_Throws", "a", EffectOperator.Add, 1, true, null);
            yield return EffectCase("Effect_NotWithIntDefault_Throws", "a", EffectOperator.Not, default, 1, null);
            yield return EffectCase("Effect_DivideByZeroValue_Throws", "a", EffectOperator.Divide, 0, null, null);
            yield return EffectCase("Effect_ModuloByZeroValue_Throws", "a", EffectOperator.Modulo, 0, null, null);
            yield return EffectCase("Effect_FloorDivideByNegativeZero_Throws", "a", EffectOperator.FloorDivide, -0.0, null, null);
            yield return EffectCase("Effect_UndefinedOperator_Throws", "a", (EffectOperator)12, 1, null, null);
            yield return EffectTextCase("Effect_SubtractWithDefault_TextShowsDefault", "Ammo", EffectOperator.Subtract, 1, 10);
            yield return EffectTextCase("Effect_Not_TextHasNotPrefix", "WeaponReady", EffectOperator.Not, default, null);
            yield return EffectTextCase("Effect_FloorDivide_TextUsesTheSpecSymbol", "Gold", EffectOperator.FloorDivide, 2, null);
            yield return EffectTextCase("Effect_SetBool_Text", "HasC", EffectOperator.Set, true, null);
            yield return EffectTextCase("Effect_SetString_TextQuotesIt", "Name", EffectOperator.Set, "Bob", null);
            yield return EffectTextCase("Effect_PowerFloatWithDefault_Text", "Speed", EffectOperator.Power, 0.5, 1e15);
        }

        // #10 rules 9 to 12: effect sets.
        private static IEnumerable<TestCaseData> EffectSetCases()
        {
            yield return Case(
                "EffectSet_TwoEffects_ApplyInOrder",
                () => Applied(new WorldState(), EffectSet.Named("s", EffectType.PlanOnly, e => e.Set("a", 1).Set("b", 2))),
                () => Native(d =>
                {
                    var set = d.AddEffectSet("s", EffectType.PlanOnly, e => e.Set("a", 1).Set("b", 2));
                    return s => Applied(s, set);
                }));
            yield return Case(
                "EffectSet_TwoEffectsOnSameKey_ApplySequentially",
                () => Applied(State(("x", 1)), EffectSet.Named("s", EffectType.PlanOnly, e => e.Add("x", 1).Multiply("x", 2))),
                () => Native(d =>
                {
                    var set = d.AddEffectSet("s", EffectType.PlanOnly, e => e.Add("x", 1).Multiply("x", 2));
                    return s => Applied(Set(d, s, ("x", 1)), set);
                }));
            yield return Case(
                "EffectSet_SecondEffectThrows_KeepsFirstWrite",
                () => Applied(new WorldState(), EffectSet.Named("s", EffectType.PlanOnly, e => e.Set("a", 1).Add("missing", 1))),
                () => Native(d =>
                {
                    var set = d.AddEffectSet("s", EffectType.PlanOnly, e => e.Set("a", 1).Add("missing", 1));
                    return s => Applied(s, set);
                }));
            yield return Case(
                "EffectSet_InsideRolledBackTrial_RestoresState",
                () =>
                {
                    var state = State(("x", 1));
                    using (state.BeginTrial())
                    {
                        EffectSet.Named("s", EffectType.PlanOnly, e => e.Add("x", 1).Set("y", true)).Apply(state);
                    }

                    return state.ToString();
                },
                () => Native(d =>
                {
                    var set = d.AddEffectSet("s", EffectType.PlanOnly, e => e.Add("x", 1).Set("y", true));
                    return s =>
                    {
                        Set(d, s, ("x", 1));
                        using (s.BeginTrial())
                        {
                            s.ApplyEffectSet(set);
                        }

                        return s.ToString();
                    };
                }));
            yield return Case(
                "EffectSet_BlankName_Throws",
                () => new EffectSet(" ", EffectType.PlanOnly).Name,
                () => Native(d => AtEffectSet(d, d.AddEffectSet(" ", EffectType.PlanOnly, e => { }), x => x.Name)));
            yield return Case(
                "EffectSet_UndefinedType_Throws",
                () => new EffectSet("s", (EffectType)9).Name,
                () => Native(d => AtEffectSet(d, d.AddEffectSet("s", (EffectType)9, e => { }), x => x.Name)));
            yield return Case(
                "EffectSet_NoEffects_IsAllowed",
                () => new EffectSet("Nothing", EffectType.PlanOnly).Effects.Count.ToString(),
                () => Native(d => AtEffectSet(d, d.AddEffectSet("Nothing", EffectType.PlanOnly, e => { }), x => x.Effects.Count.ToString())));
            yield return Case(
                "EffectSet_PlanOnly_DoesNotApplyAtExecution",
                () => Bool(new EffectSet("s", EffectType.PlanOnly).AppliesAtExecution),
                () => Native(d => AtEffectSet(d, d.AddEffectSet("s", EffectType.PlanOnly, e => { }), x => Bool(x.AppliesAtExecution))));
            yield return Case(
                "EffectSet_PlanAndExecute_AppliesAtExecution",
                () => Bool(new EffectSet("s", EffectType.PlanAndExecute).AppliesAtExecution),
                () => Native(d => AtEffectSet(d, d.AddEffectSet("s", EffectType.PlanAndExecute, e => { }), x => Bool(x.AppliesAtExecution))));
            yield return Case(
                "EffectSet_NamedShoot_BuildsTwoEffectsInOrder",
                () => string.Join(", ", EffectSet.Named("Shoot", EffectType.PlanAndExecute, e => e.Add("Ammo", -1).Not("WeaponReady")).Effects),
                () => Native(d => EffectTexts(d, d.AddEffectSet("Shoot", EffectType.PlanAndExecute, e => e.Add("Ammo", -1).Not("WeaponReady")))));
            yield return Case(
                "EffectSet_FaultyCallAndBlankName_ReportsTheCall",
                () => EffectSet.Named(" ", (EffectType)9, e => e.Set("a", 1).Divide("a", 0).Add("b", true)).Name,
                () => Native(d => AtEffectSet(d, d.AddEffectSet(" ", (EffectType)9, e => e.Set("a", 1).Divide("a", 0).Add("b", true)), x => x.Name)));
        }

        // #59: free-logic constraints and effect sets (conditions rules 16 to 26, effects rules 17 to 21).
        private static IEnumerable<TestCaseData> FreeLogicCases()
        {
            yield return Case(
                "Custom_CheckReturnsTrue_Holds",
                () => Bool(Constraint.Custom("x", s => true).IsSatisfied(new WorldState())),
                () => Native(d =>
                {
                    var c = d.AddCustomConstraint("x", v => true);
                    return s => Bool(s.IsSatisfied(c));
                }));
            yield return Case(
                "Custom_CheckReturnsFalse_Fails",
                () => Bool(Constraint.Custom("x", s => false).IsSatisfied(new WorldState())),
                () => Native(d =>
                {
                    var c = d.AddCustomConstraint("x", v => false);
                    return s => Bool(s.IsSatisfied(c));
                }));
            yield return Case(
                "Custom_CheckWritesTheState_ThrowsNamingIt",
                () => Bool(Constraint.Custom("Sneaky", s => { ((WorldState)s).Set("x", 1); return true; }, Origin, Line).IsSatisfied(new WorldState())),
                () => Native(d =>
                {
                    var x = d.InternKey("x");
                    var c = d.AddCustomConstraint(
                        "Sneaky",
                        v =>
                        {
                            var one = new HtnNativeValue { Kind = (int)WorldValueKind.Int, Int = 1 };
                            HtnNative.StateSet(v.Handle, x, ref one);
                            return true;
                        },
                        Origin,
                        Line);
                    return s => Bool(s.IsSatisfied(c));
                }));
            yield return Case(
                "Custom_CheckThrows_PropagatesTheException",
                () => Bool(Constraint.Custom("x", s => throw new FormatException("boom")).IsSatisfied(new WorldState())),
                () => Native(d =>
                {
                    var c = d.AddCustomConstraint("x", v => throw new FormatException("boom"));
                    return s => Bool(s.IsSatisfied(c));
                }));
            yield return Case(
                "Custom_FailingCheck_ReportsOneOpaqueEntry",
                () => Report(Constraint.Custom("Has A or B", s => false, Origin, Line).FindUnsatisfied(new WorldState())),
                () => Native(d =>
                {
                    var c = d.AddCustomConstraint("Has A or B", v => false, Origin, Line);
                    return s => Report(s.FindUnsatisfied(new[] { c }));
                }));
            yield return Case(
                "Custom_RuleEightExample_NoKeyAndOneEntry",
                () =>
                {
                    var constraints = new[] { new Constraint("A", new Condition("x", ConditionOperator.Equal, 1)), Constraint.Custom("Has A or B", s => false, Origin, Line) };
                    var state = State(("x", 1));
                    return Keys(ConstraintEvaluation.FindUnsatisfiedKeys(constraints, state)) + " / " + Report(ConstraintEvaluation.FindUnsatisfied(constraints, state));
                },
                () => Native(d =>
                {
                    var ids = new[] { d.AddConstraint("A", b => b.Is("x", 1)), d.AddCustomConstraint("Has A or B", v => false, Origin, Line) };
                    return s =>
                    {
                        Set(d, s, ("x", 1));
                        return Keys(s.FindUnsatisfiedKeys(ids)) + " / " + Report(s.FindUnsatisfied(ids));
                    };
                }));
            yield return Case(
                "Custom_FailingDataBeforeCustom_DoesNotCallIt",
                () =>
                {
                    var calls = 0;
                    ConstraintEvaluation.AreSatisfied(
                        new[] { new Constraint("A", new Condition("x", ConditionOperator.Equal, 2)), Constraint.Custom("C", s => ++calls > 0) }, State(("x", 1)));
                    return calls.ToString();
                },
                () =>
                {
                    var calls = 0;
                    Native(d =>
                    {
                        var ids = new[] { d.AddConstraint("A", b => b.Is("x", 2)), d.AddCustomConstraint("C", v => ++calls > 0) };
                        return s => Bool(Set(d, s, ("x", 1)).AreSatisfied(ids));
                    });
                    return calls.ToString();
                });
            yield return Case(
                "Custom_BlankName_Throws",
                () => Constraint.Custom(" ", s => true).Name,
                () => Native(d => Name(d, d.AddCustomConstraint(" ", v => true))));
            yield return Case(
                "Custom_NegativeLine_Throws",
                () => Constraint.Custom("x", s => true, Origin, -1).Name,
                () => Native(d => Name(d, d.AddCustomConstraint("x", v => true, Origin, -1))));
            yield return Case(
                "Custom_UnknownSource_Origin",
                () => Constraint.Custom("x", s => true, string.Empty, 0).Origin.ToString(),
                () => Native(d => AtConstraint(d, d.AddCustomConstraint("x", v => true, string.Empty, 0), x => x.Origin)));
            yield return Case(
                "Custom_Lambda_OriginUsesTheFileNameOnly",
                () => Constraint.Custom("x", s => true, Origin, Line).Origin.ToString(),
                () => Native(d => AtConstraint(d, d.AddCustomConstraint("x", v => true, Origin, Line), x => x.Origin)));
            yield return Case(
                "ConstraintClass_Instance_UsesItsName",
                () => Constraint.FromClass(new LowHealth()).Name,
                () => Native(d => Name(d, d.AddConstraintClass(new NativeLowHealth(d.InternKey("Health"))))));
            yield return Case(
                "CustomEffectSet_SetsKey_WritesIt",
                () => Applied(new WorldState(), EffectSet.Custom("Has C", EffectType.PlanOnly, s => s.Set("HasC", true))),
                () => Native(d =>
                {
                    var hasC = d.InternKey("HasC");
                    var set = d.AddCustomEffectSet("Has C", EffectType.PlanOnly, w => w.Set(hasC, true));
                    return s => Applied(s, set);
                }));
            yield return Case(
                "CustomEffectSet_InsideRolledBackTrial_RestoresState",
                () =>
                {
                    var state = new WorldState();
                    using (state.BeginTrial())
                    {
                        EffectSet.Custom("Has C", EffectType.PlanOnly, s => s.Set("HasC", true)).Apply(state);
                    }

                    return state.ToString();
                },
                () => Native(d =>
                {
                    var hasC = d.InternKey("HasC");
                    var set = d.AddCustomEffectSet("Has C", EffectType.PlanOnly, w => w.Set(hasC, true));
                    return s =>
                    {
                        using (s.BeginTrial())
                        {
                            s.ApplyEffectSet(set);
                        }

                        return s.ToString();
                    };
                }));
            yield return Case(
                "CustomEffectSet_OpensATrial_ThrowsNamingIt",
                () => Applied(new WorldState(), EffectSet.Custom("Leaky", EffectType.PlanOnly, s => s.BeginTrial(), Origin, Line)),
                () => Native(d =>
                {
                    var set = d.AddCustomEffectSet("Leaky", EffectType.PlanOnly, w => HtnNative.StateBeginTrial(w.Handle, out _), Origin, Line);
                    return s => Applied(s, set);
                }));
            yield return Case(
                "CustomEffectSet_ThrowsAfterWrite_KeepsTheWrite",
                () => Applied(new WorldState(), EffectSet.Custom("Half", EffectType.PlanOnly, s => { s.Set("a", 1); throw new FormatException("half"); })),
                () => Native(d =>
                {
                    var a = d.InternKey("a");
                    var set = d.AddCustomEffectSet("Half", EffectType.PlanOnly, w => { w.Set(a, 1); throw new FormatException("half"); });
                    return s => Applied(s, set);
                }));
            yield return Case(
                "CustomEffectSet_UndefinedType_Throws",
                () => EffectSet.Custom("x", (EffectType)9, s => { }).Name,
                () => Native(d => AtEffectSet(d, d.AddCustomEffectSet("x", (EffectType)9, w => { }), x => x.Name)));
            yield return Case(
                "CustomEffectSet_BlankName_Throws",
                () => EffectSet.Custom(" ", EffectType.PlanOnly, s => { }).Name,
                () => Native(d => AtEffectSet(d, d.AddCustomEffectSet(" ", EffectType.PlanOnly, w => { }), x => x.Name)));
            yield return Case(
                "EffectSetClass_PlanAndExecute_AppliesAtExecution",
                () => EffectSet.FromClass(new Heal()).Name + " " + EffectSet.FromClass(new Heal()).AppliesAtExecution,
                () => Native(d =>
                {
                    var set = d.AddEffectSetClass(new NativeHeal(d.InternKey("Health")));
                    return s => d.EffectSetAt(set).Name + " " + d.EffectSetAt(set).AppliesAtExecution;
                }));
            yield return Case(
                "EffectSetClass_UndefinedType_Throws",
                () => EffectSet.FromClass(new TypedEffect((EffectType)9)).Name,
                () => Native(d => AtEffectSet(d, d.AddEffectSetClass(new NativeTypedEffect((EffectType)9)), x => x.Name)));
        }

        private static TestCaseData Case(string name, Func<string> managed, Func<string> native)
        {
            return new TestCaseData(managed, native).SetName(name);
        }

        // One effect applied to a state holding `start` at `key` (nothing when null): the state text, or the exception.
        private static TestCaseData EffectCase(string name, string key, EffectOperator op, WorldValue value, WorldValue? defaultValue, WorldValue? start)
        {
            return Case(
                name,
                () =>
                {
                    var effect = new Effect(key, op, value, defaultValue);
                    var state = start.HasValue ? State((key, start.Value)) : new WorldState();
                    return Applied(state, effect);
                },
                () => Native(d =>
                {
                    var set = d.AddEffectSet("s", EffectType.PlanOnly, e => e.AddEffect(key, op, value, defaultValue));
                    return s => Applied(start.HasValue ? Set(d, s, (key, start.Value)) : s, set);
                }));
        }

        // The text of one effect.
        private static TestCaseData EffectTextCase(string name, string key, EffectOperator op, WorldValue value, WorldValue? defaultValue)
        {
            return Case(
                name,
                () => new Effect(key, op, value, defaultValue).ToString(),
                () => Native(d => EffectTexts(d, d.AddEffectSet("s", EffectType.PlanOnly, e => e.AddEffect(key, op, value, defaultValue)))));
        }

        // Builds a native domain, then runs the returned step on a new state of it (creating the state freezes the domain).
        private static string Native(Func<NativeDomain, Func<NativeWorldState, string>> build)
        {
            using var domain = new NativeDomain();
            var run = build(domain);
            using var state = new NativeWorldState(domain);
            return run(state);
        }

        private static Func<NativeWorldState, string> AtConstraint(NativeDomain domain, int constraint, Func<NativeConstraint, string> describe)
        {
            return s => describe(domain.ConstraintAt(constraint));
        }

        private static Func<NativeWorldState, string> AtEffectSet(NativeDomain domain, int effectSet, Func<NativeEffectSet, string> describe)
        {
            return s => describe(domain.EffectSetAt(effectSet));
        }

        private static Func<NativeWorldState, string> Name(NativeDomain domain, int constraint)
        {
            return s => domain.ConstraintAt(constraint).Name;
        }

        private static Func<NativeWorldState, string> Texts(NativeDomain domain, int constraint)
        {
            return s =>
            {
                var read = domain.ConstraintAt(constraint);
                return string.Join(", ", Enumerable.Range(0, read.Conditions.Count).Select(read.ConditionText));
            };
        }

        private static Func<NativeWorldState, string> EffectTexts(NativeDomain domain, int effectSet)
        {
            return s =>
            {
                var read = domain.EffectSetAt(effectSet);
                return string.Join(", ", Enumerable.Range(0, read.Effects.Count).Select(read.EffectText));
            };
        }

        private static Constraint HasAAndB()
        {
            return Constraint.Named("Has A and B", c => c.Is("HasA", true).Is("HasB", true));
        }

        private static int NativeHasAAndB(NativeDomain domain)
        {
            return domain.AddConstraint("Has A and B", b => b.Is("HasA", true).Is("HasB", true));
        }

        // #9 rule 12: [A: {x = 1, y = 2}, B: {x = 3}].
        private static Constraint[] RuleTwelve()
        {
            return new[] { Constraint.Named("A", c => c.Is("x", 1).Is("y", 2)), Constraint.Named("B", c => c.Is("x", 3)) };
        }

        private static int[] NativeRuleTwelve(NativeDomain domain)
        {
            return new[] { domain.AddConstraint("A", b => b.Is("x", 1).Is("y", 2)), domain.AddConstraint("B", b => b.Is("x", 3)) };
        }

        private static WorldState State(params (string Key, WorldValue Value)[] entries)
        {
            var state = new WorldState();
            foreach (var (key, value) in entries)
            {
                state.Set(key, value);
            }

            return state;
        }

        private static NativeWorldState Set(NativeDomain domain, NativeWorldState state, params (string Key, WorldValue Value)[] entries)
        {
            foreach (var (key, value) in entries)
            {
                state.Set(domain.InternKey(key), value);
            }

            return state;
        }

        // Applies and describes the state; an exception thrown on the way is described with the state it left.
        private static string Applied(WorldState state, Effect effect)
        {
            return Described(() => effect.Apply(state), state.ToString);
        }

        private static string Applied(WorldState state, EffectSet effectSet)
        {
            return Described(() => effectSet.Apply(state), state.ToString);
        }

        private static string Applied(NativeWorldState state, int effectSet)
        {
            return Described(() => state.ApplyEffectSet(effectSet), state.ToString);
        }

        private static string Described(Action apply, Func<string> describe)
        {
            var thrown = Outcome(() =>
            {
                apply();
                return string.Empty;
            });
            return describe() + (thrown.Length > 0 ? " after " + thrown : string.Empty);
        }

        private static string Bool(bool value)
        {
            return value ? "true" : "false";
        }

        private static string Report(IReadOnlyList<UnsatisfiedCondition> entries)
        {
            return "[" + string.Join(" | ", entries.Select(entry => entry.ToString())) + "]";
        }

        private static string Report(IReadOnlyList<NativeUnsatisfiedCondition> entries)
        {
            return "[" + string.Join(" | ", entries.Select(entry => entry.ToString())) + "]";
        }

        private static string Keys(IReadOnlyList<string> keys)
        {
            return "[" + string.Join(", ", keys) + "]";
        }

        private static string Outcome(Func<string> call)
        {
            try
            {
                return call();
            }
            catch (Exception exception)
            {
                return exception.GetType().FullName + ": " + exception.Message;
            }
        }
    }
}
