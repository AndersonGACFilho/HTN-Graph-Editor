namespace HtnGraph.Tests.Native
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using HtnGraph.Conditions;
    using HtnGraph.Domain;
    using HtnGraph.Effects;
    using HtnGraph.Native;
    using HtnGraph.World;
    using NUnit.Framework;

    /// <summary>
    /// Parity of the native domain builder and validator with the C# core while both exist (#62): every
    /// script below runs once against the C# core's <c>DomainBuilder</c> and once against
    /// <see cref="NativeDomainBuilder"/>, and both give the same element IDs, names and order (compounds,
    /// methods, primitives, constraint and effect set libraries), the same exception types and messages
    /// (builder problems, argument errors, misuse) and the same validation reports. The worked examples
    /// of #11, #12 and #13, the free logic of #59 and every validation rule are covered.
    /// </summary>
    public class DomainParityTests
    {
        private const string Origin = "/src/Npc/Domain.cs";
        private const int Line = 42;

        private interface IDomainScript
        {
            void AddConstraint(Constraint constraint);

            void AddEffectSet(EffectSet effectSet);

            void AddCustomConstraint(string name, bool answer);

            void AddCustomEffectSet(string name, EffectType type);

            ICompoundScript Compound(string name, string id = null);

            object Built(string name, Action<IDomainScript> script);

            void Include(object built);
        }

        private interface ICompoundScript
        {
            ICompoundScript Behavior();

            IMethodScript Method(string name, string id = null);
        }

        private interface IMethodScript
        {
            IMethodScript Condition(Constraint constraint);

            IMethodScript Condition(string constraintName);

            IMethodScript Condition(string name, params Condition[] conditions);

            IMethodScript ConditionClass();

            IMethodScript Invariant(Constraint constraint);

            IMethodScript Invariant(string constraintName);

            IMethodScript Invariant(string name, params Condition[] conditions);

            IPrimitiveScript Action(string name, string id = null);

            IMethodScript UsePrimitive(string nameOrId);

            IMethodScript Call(string compoundNameOrId);
        }

        private interface IPrimitiveScript
        {
            IPrimitiveScript Do(string actionId);

            IPrimitiveScript Condition(Constraint constraint);

            IPrimitiveScript Condition(string constraintName);

            IPrimitiveScript Condition(string name, params Condition[] conditions);

            IPrimitiveScript Effect(EffectSet effectSet);

            IPrimitiveScript Effect(string effectSetName);

            IPrimitiveScript Effect(string name, EffectType type, params Effect[] effects);

            IPrimitiveScript EffectClass();

            IMethodScript End();
        }

        /// <summary>A script gives the same outcome (domain, report, or exception type and message) in both cores.</summary>
        /// <param name="managed">The script in the C# core.</param>
        /// <param name="native">The script through the native adapter.</param>
        [TestCaseSource(nameof(ModelCases))]
        [TestCaseSource(nameof(BuilderCases))]
        [TestCaseSource(nameof(ProblemCases))]
        [TestCaseSource(nameof(IncludeCases))]
        [TestCaseSource(nameof(ValidatorCases))]
        [TestCaseSource(nameof(FreeLogicCases))]
        public void Script_NativeCore_MatchesTheCSharpCore(Func<string> managed, Func<string> native)
        {
            Assert.That(native(), Is.EqualTo(managed()));
        }

        // #11: discovery order, recursion, reuse, shared IDs, domain-level problems.
        private static IEnumerable<TestCaseData> ModelCases()
        {
            yield return Case("Domain_RecursiveCombatExample_Describes", b =>
            {
                var attack = b.Compound("Attack", "attack").Behavior();
                var fire = attack.Method("Fire", "attack.fire").Condition(HasAmmo());
                fire.Action("Aim", "aim").Do("htn.aim");
                fire.Action("Shoot", "shoot").Do("htn.shoot");
                fire.Call("attack");
                attack.Method("Reload", "attack.reload").Condition(HasNoAmmo()).Action("Reload", "reload").Do("htn.reload");
            });
            yield return Case("Domain_NestedCompound_AppendedAfterDeclaredInDeclarationOrder", b =>
            {
                b.Compound("Root").Method("Go").Call("Inner");
                b.Compound("Other");
                b.Compound("Inner").Method("Go").Action("Step");
            });
            yield return Case("Domain_PrimitivesUsedEarlier_AreDiscoveredFirst", b =>
            {
                b.Compound("Root").Method("A").UsePrimitive("Third").Call("Inner");
                b.Compound("Inner").Method("Go").Action("Third").End().Action("First");
            });
            yield return Case("Domain_ReusedPrimitive_ListedOnce", b =>
            {
                var root = b.Compound("Root");
                root.Method("A").Action("Step").End().UsePrimitive("Step");
                root.Method("B").UsePrimitive("step");
            });
            yield return Case("Domain_CompoundAndPrimitiveSameId_Builds", b => b.Compound("Get C").Method("Direct").Action("Get C").Do("htn.get_c"));
            yield return Case("Domain_NoCompounds_Builds", b => { });
            yield return Case("Domain_EqualConstraintObjectsSameName_KeptOnce", b =>
            {
                var root = b.Compound("Root");
                root.Method("A").Condition(HasAmmo());
                root.Method("B").Condition(HasAmmo());
            });
            yield return Case("Domain_DifferentConstraintObjectsSameName_Throws", b =>
            {
                var root = b.Compound("Root");
                root.Method("A").Condition(HasAmmo());
                root.Method("B").Condition(Constraint.Named("Has Ammo", c => c.Greater("Ammo", 5)));
            });
            yield return Case("Domain_DifferentEffectSetObjectsSameName_Throws", b =>
            {
                var go = b.Compound("Root").Method("Go");
                go.Action("First").Effect(EffectSet.Named("Gain", EffectType.PlanOnly, e => e.Set("a", 1)));
                go.Action("Second").Effect(EffectSet.Named("Gain", EffectType.PlanOnly, e => e.Set("a", 2)));
            });
            yield return Case("Domain_LibraryThenUsedConstraints_KeepsTheirOrder", b =>
            {
                b.AddConstraint(Constraint.Named("Unused", c => c.Is("u", 1)));
                b.Compound("Root").Method("Go").Condition(HasAmmo()).Invariant(HasNoAmmo()).Action("Step").Condition(Constraint.Named("Ready", c => c.Is("ready", true)));
            });
            yield return Case("Domain_InvalidExplicitDomainId_Throws", "Combat", "combat/ai", b => b.Compound("Attack"));
            yield return Case("Domain_LocalCompoundClashesWithIncluded_Throws", b =>
            {
                b.Include(b.Built("Combat", Combat));
                b.Compound("Attack", "combat/attack");
            });
            yield return Case("Domain_LocalMethodClashesWithIncluded_Throws", b =>
            {
                b.Include(b.Built("Combat", Combat));
                b.Compound("Live").Method("Fire", "combat/attack.fire");
            });
        }

        // #12: the guideline and combat examples, derived and explicit IDs, ports, references.
        private static IEnumerable<TestCaseData> BuilderCases()
        {
            yield return Case("Build_GuidelineExample_Describes", "MyDomain", null, Guideline);
            yield return Case("Build_CombatExample_Describes", "Combat", null, Combat);
            yield return Case("Build_ExplicitIds_UsesThem", "Combat", "combat_ai", b => b.Compound("Attack", "strike").Method("Fire", "strike.fire"));
            yield return Case("Build_DerivedIds_FollowTheSpecExamples", "Já tem A e B", null, b =>
            {
                b.Compound("Atacar!").Method("Ensure  door-open");
                b.Compound("Get C").Method("Já tem A e B").Action("Get C");
            });
            yield return Case("Build_ConditionsInterleavedWithSubtasks_DoNotChangePorts", b =>
            {
                b.Compound("Attack").Method("Fire").Action("Aim").End().Condition("Ready", Equal("ready", true)).Action("Shoot").End().Call("Attack");
            });
            yield return Case("Build_CallsByNameAndId_Resolve", b =>
            {
                b.Compound("Live").Method("Defend").Call("Defend").Call("guard").Call("Live");
                b.Compound("Defend");
                b.Compound("Guard", "guard");
            });
            yield return Case("Build_RegisteredAndInlineReferences_Resolve", b =>
            {
                b.AddConstraint(HasAmmo());
                b.AddEffectSet(Shoot());
                var compound = b.Compound("Attack");
                compound.Method("Direct").Condition("Has Ammo").Invariant("Ready").Action("Shoot").Effect("Shoot").Effect("Refill");
                compound.Method("Other").Invariant("Ready", Equal("ready", true)).Action("Reload").Effect("Refill", EffectType.PlanAndExecute, new Effect("Ammo", EffectOperator.Set, 6));
            });
            yield return Case("Build_TwoEqualInlineDefinitions_KeepOne", b =>
            {
                var compound = b.Compound("Attack");
                compound.Method("Fire").Condition("Ready", Equal("ready", true));
                compound.Method("Wait").Condition("Ready", Equal("ready", true));
            });
            yield return Case("Build_PrimitiveConditionsAndEffects_KeepTheirOrder", b =>
            {
                b.Compound("Attack").Method("Fire").Action("Shoot").Do("demo.shoot").Condition(HasAmmo()).Condition("Ready", Equal("ready", true))
                    .Effect(Shoot()).Effect("Mark", EffectType.PlanOnly, new Effect("shots", EffectOperator.Add, 1, 0), new Effect("ready", EffectOperator.Not, default, true));
            });
            yield return Case("Build_StringLiterals_RoundTrip", b =>
            {
                b.Compound("Talk").Method("Greet").Condition("Is Bob", new Condition("Name", ConditionOperator.Equal, "Bob")).Action("Greet")
                    .Effect("Rename", EffectType.PlanAndExecute, new Effect("Name", EffectOperator.Set, "Al"));
            });
        }

        // #12 rules 18 to 28: every builder problem, in order, and the errors at the call.
        private static IEnumerable<TestCaseData> ProblemCases()
        {
            yield return Case("Build_NameWithoutDerivableId_ReportsProblem", "2nd D", null, b => b.Compound("2nd Attack").Method("!!!"));
            yield return Case("Build_TwoCompoundsSameId_ReportsProblem", b =>
            {
                b.Compound("Attack");
                b.Compound("attack!");
            });
            yield return Case("Build_TwoMethodsSameId_ReportsProblem", b =>
            {
                var attack = b.Compound("Attack");
                attack.Method("Fire");
                attack.Method("fire!");
            });
            yield return Case("Build_ActionDeclaredTwice_ReportsProblem", b => b.Compound("Attack").Method("Fire").Action("Aim").End().Action("Aim"));
            yield return Case("Build_InvalidExplicitIds_ReportProblems", b =>
            {
                b.Compound("Go", "Go To").Method("Way", "go");
                b.Compound("Run").Method("Fast").Action("Dash", "Dash!");
            });
            yield return Case("Build_ThreeProblems_ListsAllThreeInOrder", b =>
            {
                b.Compound("Attack").Method("Fire").Call("Defend").Condition("Ready");
                b.Compound("Attack");
            });
            yield return Case("Build_UnknownReferences_ReportedPerMethodThenPerPrimitive", b =>
            {
                var live = b.Compound("Live");
                live.Method("Go").Call("Nowhere").UsePrimitive("Nothing").Invariant("Missing").Action("Step").Condition("Absent").Effect("Gone");
                live.Method("Stay").UsePrimitive("Step");
            });
            yield return Case("Call_AmbiguousName_ReportsProblem", b =>
            {
                b.Compound("Live").Method("Go").Call("Move");
                b.Compound("Move", "move_fast");
                b.Compound("Move", "move_slow");
            });
            yield return Case("UsePrimitive_AmbiguousName_ReportsProblem", b =>
            {
                var live = b.Compound("Live");
                live.Method("A").Action("Step", "step_a");
                live.Method("B").Action("Step", "step_b");
                live.Method("C").UsePrimitive("Step");
            });
            yield return Case("Build_TwoDifferentRegisteredConstraints_ReportsProblem", b =>
            {
                b.AddConstraint(Constraint.Named("Ready", c => c.Is("ready", true)));
                b.AddConstraint(Constraint.Named("Ready", c => c.Is("ready", false)));
                b.AddEffectSet(EffectSet.Named("Gain", EffectType.PlanOnly, e => e.Set("a", 1)));
                b.AddEffectSet(EffectSet.Named("Gain", EffectType.PlanAndExecute, e => e.Set("a", 1)));
            });
            yield return Case("Build_InlineAndRegisteredSameNameDifferent_ReportsProblem", b =>
            {
                b.AddConstraint(Constraint.Named("Ready", c => c.Is("ready", true)));
                b.Compound("Attack").Method("Fire").Condition("Ready", Equal("ready", false));
            });
            yield return Case("Build_Twice_Throws", () => Managed(b => b.Build(), "D"), () => NativeRun(b => b.Build(), "D"));
            yield return Case("Compound_AfterBuild_Throws", () => Managed(b => b.Compound("Late"), "D"), () => NativeRun(b => b.Compound("Late"), "D"));
            yield return Case("Do_CalledTwice_Throws", "D", null, b => b.Compound("Attack").Method("Fire").Action("Aim").Do("demo.aim").Do("demo.other"));
            yield return Case("Compound_BlankName_Throws", b => b.Compound("  "));
            yield return Case("Method_BlankName_Throws", b => b.Compound("Attack").Method(" "));
            yield return Case("UsePrimitive_BlankName_Throws", b => b.Compound("Attack").Method("Fire").UsePrimitive(" "));
            yield return Case("Call_BlankName_Throws", b => b.Compound("Attack").Method("Fire").Call("\t"));
            yield return Case("Condition_BlankName_Throws", b => b.Compound("Attack").Method("Fire").Condition(" "));
            yield return Case("Effect_BlankName_Throws", b => b.Compound("Attack").Method("Fire").Action("Shoot").Effect(" "));
            yield return Case("Do_BlankActionId_Throws", b => b.Compound("Attack").Method("Fire").Action("Shoot").Do(" "));
            yield return Case("DomainBuilder_BlankName_Throws", () => Outcome(() => new DomainBuilder(" ").Build().Id), () => Outcome(() => new NativeDomainBuilder(" ").Build().Id));
        }

        // #12 rule 30: include.
        private static IEnumerable<TestCaseData> IncludeCases()
        {
            yield return Case("Include_Combat_QualifiesIdsAndNames", "Host", null, b => b.Include(b.Built("Combat", Combat)));
            yield return Case("Include_NestedInclude_QualifiesTwice", "Host", null, b =>
            {
                var movement = b.Built("Movement", m => m.Compound("Walk").Method("Step").Action("Step").Do("demo.step"));
                b.Include(b.Built("Combat", c => c.Include(movement)));
            });
            yield return Case("Include_SameDomainTwice_IsNoOp", "Host", null, b =>
            {
                var combat = b.Built("Combat", Combat);
                b.Include(combat);
                b.Include(combat);
            });
            yield return Case("Include_TwoDomainsSameId_ReportsProblem", "Host", null, b =>
            {
                b.Include(b.Built("Combat", Combat));
                b.Include(b.Built("Combat", Combat));
            });
            yield return Case("Include_CallsByQualifiedNameAndId_Resolve", "Host", null, b =>
            {
                b.Include(b.Built("Combat", Combat));
                b.Compound("Live").Method("Fight").Call("Combat/Attack").Call("combat/attack").UsePrimitive("Combat/Aim").UsePrimitive("combat/shoot");
            });
            yield return Case("Include_LocalReferencesIncludedConstraintByQualifiedName", "Host", null, b =>
            {
                b.Include(b.Built("Combat", Combat));
                b.Compound("Live").Method("Fight").Condition("Combat/Can Shoot");
            });
            yield return Case("Include_KeysAndLiteralsOfTheIncludedDomain_AreKept", "Host", null, b =>
            {
                b.Compound("Talk").Method("Greet").Condition("Is Al", new Condition("Name", ConditionOperator.Equal, "Al"));
                b.Include(b.Built("Names", n => n.Compound("Greet").Method("Bob").Condition("Is Bob", new Condition("Name", ConditionOperator.Equal, "Bob"))
                    .Action("Wave").Effect("Rename", EffectType.PlanOnly, new Effect("Title", EffectOperator.Set, "Sir"))));
            });
        }

        // #13 rules 33 to 39 and 42: every rule, its message and the report order.
        private static IEnumerable<TestCaseData> ValidatorCases()
        {
            yield return Validated("Validate_ValidDomainAllActionsRegistered_ReportsNothing", new[] { "demo.shoot" }, b =>
                b.Compound("Attack").Method("Fire").Condition("Can Shoot", Greater("Ammo", 0)).Action("Shoot").Do("demo.shoot"));
            yield return Validated("Validate_PrimitiveWithoutAction_ReportsError", null, b => b.Compound("Attack").Method("Fire").Action("Shoot"));
            yield return Validated("Validate_UnregisteredActionWithCatalog_ReportsError", new[] { "demo.other" }, b => b.Compound("Attack").Method("Fire").Action("Shoot").Do("demo.shoot"));
            yield return Validated("Validate_UnregisteredActionWithoutCatalog_ReportsNothing", null, b => b.Compound("Attack").Method("Fire").Action("Shoot").Do("demo.shoot"));
            yield return Validated("Validate_MethodPrefixDiffersFromCompound_ReportsWarning", new[] { "demo.reload" }, b =>
                b.Compound("Combat").Method("Reload", "attack.reload").Action("Reload").Do("demo.reload"));
            yield return Validated("Validate_QualifiedMethodMatchingQualifiedCompound_ReportsNothing", new[] { "demo.shoot" }, b =>
                b.Include(b.Built("Combat", c => c.Compound("Attack").Method("Fire").Action("Shoot").Do("demo.shoot"))));
            yield return Validated("Validate_SameKeyInPreconditionAndInvariant_ReportsWarning", new[] { "demo.walk" }, b =>
                b.Compound("Route").Method("Safe").Condition("Danger seen", Equal("danger", true)).Invariant("Danger stays", Equal("danger", true)).Action("Walk").Do("demo.walk"));
            yield return Validated("Validate_TwoSharedKeys_ReportsOneWarningPerKeyInPreconditionOrder", new[] { "demo.walk" }, b =>
                b.Compound("Route").Method("Safe").Condition("Seen", Equal("a", true), Equal("b", true), Equal("a", false)).Invariant("Stays", Equal("b", true), Equal("a", true)).Action("Walk").Do("demo.walk"));
            yield return Validated("Validate_MethodWithoutSubtasks_ReportsInfo", null, b =>
                b.Compound("Ensure Has Key").Method("Already Has Key").Condition("Has Key", Equal("has_key", true)));
            yield return Validated("Validate_InvariantWrittenByDirectSubtask_ReportsWarning", new[] { "demo.walk" }, b => SafeRoute(b, true));
            yield return Validated("Validate_InvariantNotWrittenInSubtree_ReportsNothing", new[] { "demo.walk" }, b => SafeRoute(b, false));
            yield return Validated("Validate_InvariantWrittenThroughNestedCompound_ReportsWarning", new[] { "demo.jump" }, b =>
            {
                b.Compound("Route").Method("Safe").Invariant("Dangerous", Equal("route_is_dangerous", true)).Call("Cross");
                b.Compound("Cross").Method("Jump").Action("Jump").Do("demo.jump").Effect("Clear danger", EffectType.PlanAndExecute, new Effect("route_is_dangerous", EffectOperator.Set, false));
            });
            yield return Validated("Validate_InvariantWrittenByPlanOnlyEffect_NamesTheFirstWriter", new[] { "demo.walk", "demo.run" }, b =>
            {
                var safe = b.Compound("Route").Method("Safe").Invariant("Dangerous", Equal("route_is_dangerous", true), Equal("tired", false));
                safe.Action("Walk").Do("demo.walk").Effect("Predict", EffectType.PlanOnly, new Effect("route_is_dangerous", EffectOperator.Set, false));
                safe.Action("Run").Do("demo.run").Effect("Tire", EffectType.PlanOnly, new Effect("tired", EffectOperator.Not, default, false), new Effect("route_is_dangerous", EffectOperator.Set, true));
            });
            yield return Validated("Validate_RecursiveSubtreeForInvariant_Terminates", new[] { "demo.walk" }, b =>
                b.Compound("Patrol").Method("Loop").Invariant("Awake", Equal("awake", true)).Action("Walk").Do("demo.walk").End().Call("Patrol"));
            yield return Validated("Validate_SelfRecursionWithoutConditions_ReportsWarning", new[] { "demo.aim", "demo.shoot" }, b => Attack(b, null, null));
            yield return Validated("Validate_SelfRecursionWithMethodPrecondition_ReportsNothing", new[] { "demo.aim", "demo.shoot" }, b => Attack(b, HasAmmo(), null));
            yield return Validated("Validate_SelfRecursionAfterPrimitiveWithPrecondition_ReportsNothing", new[] { "demo.aim", "demo.shoot" }, b => Attack(b, null, HasAmmo()));
            yield return Validated("Validate_SelfRecursionWithEmptyConstraint_ReportsWarning", new[] { "demo.aim", "demo.shoot" }, b => Attack(b, new Constraint("Always"), null));
            yield return Validated("Validate_MutualRecursion_OneWarningOnTheSmallestId", null, b =>
            {
                b.Compound("Loop B").Method("Go").Call("Loop A");
                b.Compound("Loop A").Method("Go").Call("Loop B");
                b.Compound("Solo").Method("Again").Call("Solo").Call("Loop B");
            });
            yield return Validated("Validate_EveryRule_OrdersErrorsWarningsInfos", new[] { "demo.known" }, b =>
            {
                var attack = b.Compound("Attack");
                var fire = attack.Method("Fire", "strike.fire").Condition("Seen", Equal("x", 1)).Invariant("Stays", Equal("x", 1));
                fire.Action("Known").Do("demo.known").Effect("Write", EffectType.PlanOnly, new Effect("x", EffectOperator.Set, 2));
                fire.Action("Unknown").Do("demo.unknown");
                fire.Action("Bare");
                fire.Call("Attack");
                attack.Method("Empty");
                b.Compound("Idle").Method("Wait");
            });
        }

        // #59: free logic in the builder, the opaque-logic rule, free logic as a recursion guard.
        private static IEnumerable<TestCaseData> FreeLogicCases()
        {
            yield return Validated("Validate_CustomConstraintAndEffectSet_ReportOpaqueInfoInLibraryOrder", new[] { "test.step" }, b =>
            {
                b.AddCustomEffectSet("E", EffectType.PlanOnly);
                b.AddCustomConstraint("C", true);
                b.Compound("work").Method("go").Condition("C").Action("step").Do("test.step").Effect("E");
            });
            yield return Validated("Validate_RecursionGuardedByCustom_ReportsNoUnguardedRecursion", new[] { "test.step" }, b =>
            {
                b.AddCustomConstraint("More", false);
                b.Compound("loop").Method("again").Condition("More").Action("step").Do("test.step").End().Call("loop");
            });
            yield return Validated("Validate_ClassConstraintAndEffect_ReportOpaqueInfo", new[] { "test.step" }, b =>
                b.Compound("work").Method("go").ConditionClass().Action("step").Do("test.step").EffectClass());
            yield return Case("Build_SameClassInTwoMethods_KeepsOneConstraint", b =>
            {
                var work = b.Compound("work");
                work.Method("a").ConditionClass().Action("step").Do("test.step");
                work.Method("b").ConditionClass().UsePrimitive("step");
            });
            yield return Case("Build_TwoCustomConstraintsSameName_Throws", b =>
            {
                b.AddCustomConstraint("Health Below", true);
                b.AddCustomConstraint("Health Below", false);
            });
            yield return Case("Include_CustomConstraint_QualifiesNameAndKeepsOrigin", "Npc", null, b =>
            {
                b.Include(b.Built("Combat", c =>
                {
                    c.AddCustomConstraint("Has A or B", true);
                    c.Compound("fight").Method("swing").Condition("Has A or B").Action("hit").Do("test.hit");
                }));
                b.Compound("work").Method("go").Action("step").Do("test.step");
            });
        }

        private static void Guideline(IDomainScript b)
        {
            var hasAandB = Constraint.Named("Has A and B", c => c.Is("HasA", true).Is("HasB", true));
            var hasNotC = Constraint.Named("Has NOT C", c => c.Is("HasC", false));
            var hasNotAnorB = Constraint.Named("Has NOT A nor B", c => c.Is("HasA", false).Is("HasB", false));
            var getC = b.Compound("Get C");
            getC.Method("Já tem A e B").Condition(hasAandB).Condition(hasNotC).Action("Get C").Do("demo.get_c").Effect(Gain("C"));
            var pegar = getC.Method("Pegar A e B").Condition(hasNotAnorB);
            pegar.Action("Get A").Do("demo.get_a").Effect(Gain("A"));
            pegar.Action("Get B").Do("demo.get_b").Effect(Gain("B"));
        }

        private static void Combat(IDomainScript b)
        {
            var attack = b.Compound("Attack").Behavior();
            var fire = attack.Method("Fire", "attack.fire").Condition("Can Shoot", Greater("Ammo", 0));
            fire.Action("Aim").Do("demo.aim");
            fire.Action("Shoot").Do("demo.shoot").Effect("Shoot", EffectType.PlanAndExecute, new Effect("Ammo", EffectOperator.Subtract, 1));
            fire.Call("Attack");
            var reload = attack.Method("Reload").Condition("No Ammo", new Condition("Ammo", ConditionOperator.LessOrEqual, 0));
            reload.Action("Reload").Do("demo.reload").Effect("Refill", EffectType.PlanAndExecute, new Effect("Ammo", EffectOperator.Set, 6));
            reload.UsePrimitive("Aim");
        }

        private static void SafeRoute(IDomainScript b, bool writeInvariant)
        {
            b.Compound("Route").Method("Safe").Invariant("Dangerous", Equal("route_is_dangerous", true)).Action("Walk").Do("demo.walk")
                .Effect("Move", EffectType.PlanAndExecute, new Effect(writeInvariant ? "route_is_dangerous" : "position", EffectOperator.Set, 1));
        }

        private static void Attack(IDomainScript b, Constraint methodCondition, Constraint aimCondition)
        {
            var fire = b.Compound("Attack").Method("Fire");
            if (methodCondition != null)
            {
                fire.Condition(methodCondition);
            }

            var aim = fire.Action("Aim").Do("demo.aim");
            if (aimCondition != null)
            {
                aim.Condition(aimCondition);
            }

            fire.Action("Shoot").Do("demo.shoot");
            fire.Call("Attack");
        }

        private static Constraint HasAmmo()
        {
            return Constraint.Named("Has Ammo", c => c.Greater("Ammo", 0));
        }

        private static Constraint HasNoAmmo()
        {
            return Constraint.Named("Has No Ammo", c => c.LessOrEqual("Ammo", 0));
        }

        private static EffectSet Shoot()
        {
            return EffectSet.Named("Shoot", EffectType.PlanOnly, e => e.Subtract("Ammo", 1));
        }

        private static EffectSet Gain(string letter)
        {
            return EffectSet.Named("Has " + letter, EffectType.PlanAndExecute, e => e.Set("Has" + letter, true));
        }

        private static Condition Equal(string key, WorldValue value)
        {
            return new Condition(key, ConditionOperator.Equal, value);
        }

        private static Condition Greater(string key, WorldValue value)
        {
            return new Condition(key, ConditionOperator.Greater, value);
        }

        private static TestCaseData Case(string name, Action<IDomainScript> script)
        {
            return Case(name, "D", null, script);
        }

        private static TestCaseData Case(string name, string domainName, string id, Action<IDomainScript> script)
        {
            return Case(
                name,
                () => Outcome(() => Managed(script, domainName, id, null, false)),
                () => Outcome(() => NativeRun(script, domainName, id, null, false)));
        }

        private static TestCaseData Validated(string name, string[] catalog, Action<IDomainScript> script)
        {
            return Case(
                name,
                () => Outcome(() => Managed(script, "D", null, catalog, true)),
                () => Outcome(() => NativeRun(script, "D", null, catalog, true)));
        }

        private static TestCaseData Case(string name, Func<string> managed, Func<string> native)
        {
            return new TestCaseData(managed, native).SetName(name);
        }

        // Builds once, then runs `after` on the built builder (misuse after Build).
        private static string Managed(Action<DomainBuilder> after, string name)
        {
            return Outcome(() =>
            {
                var builder = new DomainBuilder(name);
                builder.Build();
                after(builder);
                return "no exception";
            });
        }

        private static string NativeRun(Action<NativeDomainBuilder> after, string name)
        {
            return Outcome(() =>
            {
                using var builder = new NativeDomainBuilder(name);
                using var domain = builder.Build();
                after(builder);
                return "no exception";
            });
        }

        private static string Managed(Action<IDomainScript> script, string name, string id, string[] catalog, bool validate)
        {
            var builder = new DomainBuilder(name, id);
            script(new ManagedScript(builder));
            var domain = builder.Build();
            return validate ? new DomainValidator(catalog == null ? null : new Catalog(catalog)).Validate(domain).ToString() : Describe(domain);
        }

        private static string NativeRun(Action<IDomainScript> script, string name, string id, string[] catalog, bool validate)
        {
            var owned = new List<IDisposable>();
            try
            {
                var builder = new NativeDomainBuilder(name, id);
                owned.Add(builder);
                script(new NativeScript(builder, owned));
                var domain = builder.Build();
                owned.Add(domain);
                var text = validate ? domain.Validate(catalog).ToString() : Describe(domain);
                return text.Replace(typeof(NativeGate).FullName, typeof(Gate).FullName).Replace(typeof(NativeHealing).FullName, typeof(Healing).FullName);
            }
            finally
            {
                for (var i = owned.Count - 1; i >= 0; i--)
                {
                    owned[i].Dispose();
                }
            }
        }

        private static string Describe(HtnGraph.Domain.Domain domain)
        {
            var lines = new List<string> { "domain " + domain.Id + " '" + domain.Name + "'" };
            lines.AddRange(domain.Compounds.Select(c => "compound " + c.Id + " '" + c.Name + "' " + c.IsBehavior + " [" + string.Join(", ", c.Methods.Select(m => m.Id)) + "]"));
            lines.AddRange(domain.Methods.Select(m => "method " + m.Id + " '" + m.Name + "' in " + domain.GetOwner(m).Id
                + " pre [" + string.Join(", ", m.Preconditions.Select(c => c.Name)) + "] inv [" + string.Join(", ", m.Invariants.Select(c => c.Name))
                + "] -> [" + string.Join(", ", m.Subtasks.Select(t => (t is CompoundTask ? "C:" : "P:") + t.Id)) + "]"));
            lines.AddRange(domain.Primitives.Select(p => "primitive " + p.Id + " '" + p.Name + "' action " + (p.ActionId ?? "-")
                + " pre [" + string.Join(", ", p.Preconditions.Select(c => c.Name)) + "] eff [" + string.Join(", ", p.Effects.Select(e => e.Name)) + "]"));
            lines.AddRange(domain.Constraints.Constraints.Select(c => "constraint '" + c.Name + "' "
                + (c.IsOpaque ? c.Origin.ToString() : string.Join(", ", c.Conditions))));
            lines.AddRange(domain.EffectSets.EffectSets.Select(e => "effect set '" + e.Name + "' " + e.Type + " "
                + (e.IsOpaque ? e.Origin.ToString() : string.Join(", ", e.Effects))));
            return string.Join("\n", lines);
        }

        private static string Describe(NativeDomain domain)
        {
            var lines = new List<string> { "domain " + domain.Id + " '" + domain.Name + "'" };
            for (var i = 0; i < domain.CompoundCount; i++)
            {
                var c = domain.CompoundAt(i);
                lines.Add("compound " + c.Id + " '" + c.Name + "' " + c.IsBehavior + " [" + string.Join(", ", c.Methods.Select(domain.MethodId)) + "]");
            }

            for (var i = 0; i < domain.MethodCount; i++)
            {
                var m = domain.MethodAt(i);
                lines.Add("method " + m.Id + " '" + m.Name + "' in " + domain.CompoundId(m.Compound)
                    + " pre [" + string.Join(", ", m.Preconditions.Select(c => domain.ConstraintAt(c).Name)) + "] inv ["
                    + string.Join(", ", m.Invariants.Select(c => domain.ConstraintAt(c).Name)) + "] -> ["
                    + string.Join(", ", m.Subtasks.Select(t => t.IsCompound ? "C:" + domain.CompoundId(t.Index) : "P:" + domain.PrimitiveId(t.Index))) + "]");
            }

            for (var i = 0; i < domain.PrimitiveCount; i++)
            {
                var p = domain.PrimitiveAt(i);
                lines.Add("primitive " + p.Id + " '" + p.Name + "' action " + (p.ActionId ?? "-")
                    + " pre [" + string.Join(", ", p.Preconditions.Select(c => domain.ConstraintAt(c).Name)) + "] eff ["
                    + string.Join(", ", p.EffectSets.Select(e => domain.EffectSetAt(e).Name)) + "]");
            }

            for (var i = 0; i < domain.ConstraintCount; i++)
            {
                var c = domain.ConstraintAt(i);
                lines.Add("constraint '" + c.Name + "' " + (c.IsOpaque ? c.Origin : string.Join(", ", c.Conditions)));
            }

            for (var i = 0; i < domain.EffectSetCount; i++)
            {
                var e = domain.EffectSetAt(i);
                lines.Add("effect set '" + e.Name + "' " + e.Type + " " + (e.IsOpaque ? e.Origin : string.Join(", ", e.Effects)));
            }

            return string.Join("\n", lines);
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

        private sealed class Gate : ConstraintBase
        {
            public override string Name => "Gate";

            public override bool IsSatisfied(IReadOnlyWorldState state)
            {
                return true;
            }
        }

        private sealed class NativeGate : NativeConstraintBase
        {
            public override string Name => "Gate";

            public override bool IsSatisfied(NativeStateView state)
            {
                return true;
            }
        }

        private sealed class Healing : EffectBase
        {
            public override string Name => "Heal";

            public override EffectType Type => EffectType.PlanAndExecute;

            public override void Apply(WorldState state)
            {
                state.Set("Health", 100);
            }
        }

        private sealed class NativeHealing : NativeEffectBase
        {
            public override string Name => "Heal";

            public override EffectType Type => EffectType.PlanAndExecute;

            public override void Apply(NativeStateWriter state)
            {
            }
        }

        private sealed class ManagedScript : IDomainScript
        {
            private readonly DomainBuilder _builder;

            public ManagedScript(DomainBuilder builder)
            {
                _builder = builder;
            }

            public void AddConstraint(Constraint constraint)
            {
                _builder.AddConstraint(constraint);
            }

            public void AddEffectSet(EffectSet effectSet)
            {
                _builder.AddEffectSet(effectSet);
            }

            public void AddCustomConstraint(string name, bool answer)
            {
                _builder.AddConstraint(Constraint.Custom(name, s => answer, Origin, Line));
            }

            public void AddCustomEffectSet(string name, EffectType type)
            {
                _builder.AddEffectSet(EffectSet.Custom(name, type, s => { }, Origin, Line));
            }

            public ICompoundScript Compound(string name, string id = null)
            {
                return new ManagedCompound(_builder.Compound(name, id));
            }

            public object Built(string name, Action<IDomainScript> script)
            {
                var builder = new DomainBuilder(name);
                script(new ManagedScript(builder));
                return builder.Build();
            }

            public void Include(object built)
            {
                _builder.Include((HtnGraph.Domain.Domain)built);
            }
        }

        private sealed class ManagedCompound : ICompoundScript
        {
            private readonly CompoundBuilder _builder;

            public ManagedCompound(CompoundBuilder builder)
            {
                _builder = builder;
            }

            public ICompoundScript Behavior()
            {
                _builder.Behavior();
                return this;
            }

            public IMethodScript Method(string name, string id = null)
            {
                return new ManagedMethod(_builder.Method(name, id));
            }
        }

        private sealed class ManagedMethod : IMethodScript
        {
            private readonly MethodBuilder _builder;

            public ManagedMethod(MethodBuilder builder)
            {
                _builder = builder;
            }

            public IMethodScript Condition(Constraint constraint)
            {
                _builder.Condition(constraint);
                return this;
            }

            public IMethodScript Condition(string constraintName)
            {
                _builder.Condition(constraintName);
                return this;
            }

            public IMethodScript Condition(string name, params Condition[] conditions)
            {
                _builder.Condition(name, c => Fill(c, conditions));
                return this;
            }

            public IMethodScript ConditionClass()
            {
                _builder.Condition(new Gate());
                return this;
            }

            public IMethodScript Invariant(Constraint constraint)
            {
                _builder.Invariant(constraint);
                return this;
            }

            public IMethodScript Invariant(string constraintName)
            {
                _builder.Invariant(constraintName);
                return this;
            }

            public IMethodScript Invariant(string name, params Condition[] conditions)
            {
                _builder.Invariant(name, c => Fill(c, conditions));
                return this;
            }

            public IPrimitiveScript Action(string name, string id = null)
            {
                return new ManagedPrimitive(_builder.Action(name, id), this);
            }

            public IMethodScript UsePrimitive(string nameOrId)
            {
                _builder.UsePrimitive(nameOrId);
                return this;
            }

            public IMethodScript Call(string compoundNameOrId)
            {
                _builder.Call(compoundNameOrId);
                return this;
            }

            internal static void Fill(ConditionListBuilder builder, Condition[] conditions)
            {
                foreach (var condition in conditions)
                {
                    builder.AddCondition(condition);
                }
            }
        }

        private sealed class ManagedPrimitive : IPrimitiveScript
        {
            private readonly PrimitiveBuilder _builder;

            public ManagedPrimitive(PrimitiveBuilder builder, IMethodScript parent)
            {
                _builder = builder;
                Parent = parent;
            }

            public IMethodScript Parent { get; }

            public IPrimitiveScript Do(string actionId)
            {
                _builder.Do(actionId);
                return this;
            }

            public IPrimitiveScript Condition(Constraint constraint)
            {
                _builder.Condition(constraint);
                return this;
            }

            public IPrimitiveScript Condition(string constraintName)
            {
                _builder.Condition(constraintName);
                return this;
            }

            public IPrimitiveScript Condition(string name, params Condition[] conditions)
            {
                _builder.Condition(name, c => ManagedMethod.Fill(c, conditions));
                return this;
            }

            public IPrimitiveScript Effect(EffectSet effectSet)
            {
                _builder.Effect(effectSet);
                return this;
            }

            public IPrimitiveScript Effect(string effectSetName)
            {
                _builder.Effect(effectSetName);
                return this;
            }

            public IPrimitiveScript Effect(string name, EffectType type, params Effect[] effects)
            {
                _builder.Effect(name, type, e =>
                {
                    foreach (var effect in effects)
                    {
                        e.AddEffect(effect);
                    }
                });
                return this;
            }

            public IPrimitiveScript EffectClass()
            {
                _builder.Effect(new Healing());
                return this;
            }

            public IMethodScript End()
            {
                _builder.End();
                return Parent;
            }
        }

        private sealed class NativeScript : IDomainScript
        {
            private readonly NativeDomainBuilder _builder;
            private readonly List<IDisposable> _owned;

            public NativeScript(NativeDomainBuilder builder, List<IDisposable> owned)
            {
                _builder = builder;
                _owned = owned;
            }

            public void AddConstraint(Constraint constraint)
            {
                _builder.AddConstraint(constraint);
            }

            public void AddEffectSet(EffectSet effectSet)
            {
                _builder.AddEffectSet(effectSet);
            }

            public void AddCustomConstraint(string name, bool answer)
            {
                _builder.AddCustomConstraint(name, s => answer, Origin, Line);
            }

            public void AddCustomEffectSet(string name, EffectType type)
            {
                _builder.AddCustomEffectSet(name, type, s => { }, Origin, Line);
            }

            public ICompoundScript Compound(string name, string id = null)
            {
                return new NativeCompoundScript(_builder.Compound(name, id));
            }

            public object Built(string name, Action<IDomainScript> script)
            {
                var builder = new NativeDomainBuilder(name);
                _owned.Add(builder);
                script(new NativeScript(builder, _owned));
                var domain = builder.Build();
                _owned.Add(domain);
                return domain;
            }

            public void Include(object built)
            {
                _builder.Include((NativeDomain)built);
            }
        }

        private sealed class NativeCompoundScript : ICompoundScript
        {
            private readonly NativeCompoundBuilder _builder;

            public NativeCompoundScript(NativeCompoundBuilder builder)
            {
                _builder = builder;
            }

            public ICompoundScript Behavior()
            {
                _builder.Behavior();
                return this;
            }

            public IMethodScript Method(string name, string id = null)
            {
                return new NativeMethodScript(_builder.Method(name, id));
            }
        }

        private sealed class NativeMethodScript : IMethodScript
        {
            private readonly NativeMethodBuilder _builder;

            public NativeMethodScript(NativeMethodBuilder builder)
            {
                _builder = builder;
            }

            public IMethodScript Condition(Constraint constraint)
            {
                _builder.Condition(constraint);
                return this;
            }

            public IMethodScript Condition(string constraintName)
            {
                _builder.Condition(constraintName);
                return this;
            }

            public IMethodScript Condition(string name, params Condition[] conditions)
            {
                _builder.Condition(name, c => Fill(c, conditions));
                return this;
            }

            public IMethodScript ConditionClass()
            {
                _builder.Condition(new NativeGate());
                return this;
            }

            public IMethodScript Invariant(Constraint constraint)
            {
                _builder.Invariant(constraint);
                return this;
            }

            public IMethodScript Invariant(string constraintName)
            {
                _builder.Invariant(constraintName);
                return this;
            }

            public IMethodScript Invariant(string name, params Condition[] conditions)
            {
                _builder.Invariant(name, c => Fill(c, conditions));
                return this;
            }

            public IPrimitiveScript Action(string name, string id = null)
            {
                return new NativePrimitiveScript(_builder.Action(name, id), this);
            }

            public IMethodScript UsePrimitive(string nameOrId)
            {
                _builder.UsePrimitive(nameOrId);
                return this;
            }

            public IMethodScript Call(string compoundNameOrId)
            {
                _builder.Call(compoundNameOrId);
                return this;
            }

            internal static void Fill(NativeConditionListBuilder builder, Condition[] conditions)
            {
                foreach (var condition in conditions)
                {
                    builder.AddCondition(condition);
                }
            }
        }

        private sealed class NativePrimitiveScript : IPrimitiveScript
        {
            private readonly NativePrimitiveBuilder _builder;

            public NativePrimitiveScript(NativePrimitiveBuilder builder, IMethodScript parent)
            {
                _builder = builder;
                Parent = parent;
            }

            public IMethodScript Parent { get; }

            public IPrimitiveScript Do(string actionId)
            {
                _builder.Do(actionId);
                return this;
            }

            public IPrimitiveScript Condition(Constraint constraint)
            {
                _builder.Condition(constraint);
                return this;
            }

            public IPrimitiveScript Condition(string constraintName)
            {
                _builder.Condition(constraintName);
                return this;
            }

            public IPrimitiveScript Condition(string name, params Condition[] conditions)
            {
                _builder.Condition(name, c => NativeMethodScript.Fill(c, conditions));
                return this;
            }

            public IPrimitiveScript Effect(EffectSet effectSet)
            {
                _builder.Effect(effectSet);
                return this;
            }

            public IPrimitiveScript Effect(string effectSetName)
            {
                _builder.Effect(effectSetName);
                return this;
            }

            public IPrimitiveScript Effect(string name, EffectType type, params Effect[] effects)
            {
                _builder.Effect(name, type, e =>
                {
                    foreach (var effect in effects)
                    {
                        e.AddEffect(effect);
                    }
                });
                return this;
            }

            public IPrimitiveScript EffectClass()
            {
                _builder.Effect(new NativeHealing());
                return this;
            }

            public IMethodScript End()
            {
                _builder.End();
                return Parent;
            }
        }
    }
}
