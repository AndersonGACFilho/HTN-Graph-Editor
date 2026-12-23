namespace HtnGraph.Tests.Native
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using HtnGraph.Conditions;
    using HtnGraph.Domain;
    using HtnGraph.Effects;
    using HtnGraph.Execution;
    using HtnGraph.Native;
    using HtnGraph.Planning;
    using HtnGraph.Tests.Planning;
    using HtnGraph.Tests.Support;
    using HtnGraph.World;
    using NUnit.Framework;

    /// <summary>
    /// Parity of the native executable plan and plan validation with the C# core while both exist (#66): every
    /// worked example of #19 (the remaining records at every cursor state) and #20 (every PlanValidatorTests
    /// scenario and the cases of rule 10), and plans generated from seeds with random world changes at random
    /// cursor positions, run once through the C# core's <see cref="ExecutablePlan"/> and <see cref="PlanValidator"/>
    /// and once through <see cref="NativeExecutablePlan"/> and <see cref="NativeCorePlanValidator"/>, and both give
    /// the same remaining parts, outcomes (kind, index, target, method, task, failed conditions, keys, state) and
    /// exceptions (<see cref="ValidationParity"/>). The conformance fixtures are compared by
    /// <c>ValidationFixtureParityTests</c>.
    /// </summary>
    public class ValidationParityTests
    {
        private const int RandomSeeds = 60;
        private const int ChangesPerPlan = 6;

        /// <summary>A script gives the same text (remaining parts, outcomes or exceptions) through both cores.</summary>
        /// <param name="managed">The script on the C# core.</param>
        /// <param name="native">The script on the native core.</param>
        [TestCaseSource(nameof(PlanCases))]
        [TestCaseSource(nameof(ValidatorCases))]
        [TestCaseSource(nameof(RandomCases))]
        public void Script_NativeCore_MatchesTheCSharpCore(Func<string> managed, Func<string> native)
        {
            Assert.That(native(), Is.EqualTo(managed()));
        }

        // #19: the remaining records at every cursor state of cases 7 and 10, the empty plan and the errors.
        private static IEnumerable<TestCaseData> PlanCases()
        {
            yield return PlanCase("ExecutablePlan_CaseSeven_EveryCursorState", CaseSeven);
            yield return PlanCase("ExecutablePlan_CaseTen_EveryCursorState", CaseTen);
            yield return PlanCase("ExecutablePlan_FromPlannerResult_EveryCursorState", () =>
            {
                var domain = TestDomains.KeyDoor();
                var result = new Planner(domain, new DepthFirstStrategy()).Plan(new ITask[] { domain.GetCompound("escape") }, TestDomains.KeyDoorState());
                return (domain, ExecutablePlan.FromResult(result));
            });
            yield return Case(
                "ExecutablePlan_Empty_IsComplete",
                () => ValidationParity.Describe(ExecutablePlan.Empty),
                () =>
                {
                    var (domain, _) = CaseSeven();
                    using var validator = new NativeCorePlanValidator(domain);
                    using var plan = new NativeExecutablePlan(validator.NativeDomain);
                    return ValidationParity.Describe(plan, domain);
                });
            yield return Case(
                "ExecutablePlan_SpanBeyondTasks_Throws",
                () => PlannerParity.Outcome(() =>
                {
                    var (_, plan) = CaseSeven();
                    return ValidationParity.Describe(new ExecutablePlan(new[] { plan.Tasks[0] }, new[] { plan.Decompositions[2] }));
                }),
                () => PlannerParity.Outcome(() =>
                {
                    var (domain, plan) = CaseSeven();
                    using var validator = new NativeCorePlanValidator(domain);
                    using var native = validator.ToNative(plan);
                    using var shorter = new NativeExecutablePlan(validator.NativeDomain, new[] { native.Tasks[0] }, new[] { native.Decompositions[2] });
                    return ValidationParity.Describe(shorter, domain);
                }));
            yield return Case(
                "ExecutablePlan_AdvanceCompletePlan_Throws",
                () => PlannerParity.Outcome(() => ValidationParity.Describe(ExecutablePlan.Empty.Advance())),
                () => PlannerParity.Outcome(() =>
                {
                    var (domain, _) = CaseSeven();
                    using var validator = new NativeCorePlanValidator(domain);
                    using var plan = new NativeExecutablePlan(validator.NativeDomain);
                    using var advanced = plan.Advance();
                    return ValidationParity.Describe(advanced, domain);
                }));
            yield return Case(
                "ExecutablePlan_StartCompletePlan_Throws",
                () => PlannerParity.Outcome(() => ValidationParity.Describe(ExecutablePlan.Empty.StartCurrent())),
                () => PlannerParity.Outcome(() =>
                {
                    var (domain, _) = CaseSeven();
                    using var validator = new NativeCorePlanValidator(domain);
                    using var plan = new NativeExecutablePlan(validator.NativeDomain);
                    using var started = plan.StartCurrent();
                    return ValidationParity.Describe(started, domain);
                }));
        }

        // #20: every PlanValidatorTests scenario, and the five worked examples of rule 10 at the cursor states that
        // produce them (plus every other cursor state of their plans).
        private static IEnumerable<TestCaseData> ValidatorCases()
        {
            yield return Remaining("Validate_EmptyPlan", new Scene(), Array.Empty<string>(), State());
            yield return Remaining("Validate_AllConditionsHold", KeyDoorScene(), new[] { "go_to_key", "pickup_key", "go_to_door", "open_door", "go_to_goal" }, State(("has_key", false), ("door_open", false)));
            yield return Remaining("Validate_PrimitivePreconditionFails", InfeasibleScene(), new[] { "walk", "open" }, State(("has_key", false)));
            yield return Remaining(
                "Validate_PrimitivePreconditionFails_ReportsFailedKeys",
                new Scene().Task("open", Constraint.Named("Ready", c => c.Is("has_key", true).Is("unlocked", true))),
                new[] { "open" },
                State(("has_key", false), ("unlocked", false)));
            yield return Remaining("Validate_PrimitiveMissingKey", new Scene().Task("open", Requires("has_key", true)), new[] { "open" }, State());
            yield return Remaining(
                "Validate_LaterTaskNeedsEarlierEffect",
                new Scene().Task("pickup", effect: Set("has_key", true, EffectType.PlanOnly)).Task("open", Requires("has_key", true)),
                new[] { "pickup", "open" },
                State(("has_key", false)));
            yield return Remaining(
                "Validate_PlanAndExecuteAndPlanOnlyEffects",
                new Scene().Task("a", effect: Set("x", true, EffectType.PlanOnly)).Task("b", effect: Set("y", true, EffectType.PlanAndExecute))
                    .Task("c", Constraint.Named("Both", c => c.Is("x", true).Is("y", true))),
                new[] { "a", "b", "c" },
                State());
            yield return Remaining(
                "Validate_ReusedPrimitiveInSecondMethod",
                new Scene().Task("open_crate", Requires("has_crowbar", true)).Record("loot_room_b", "pry", 0, 1, 0, true),
                new[] { "open_crate" },
                State(("has_crowbar", false)));
            yield return Remaining(
                "Validate_UnopenedMethodPreconditionFails",
                new Scene().Task("run").Record("take_cover", "run_and_hide", 0, 1, 0, false, Requires("enemy_visible", true)),
                new[] { "run" },
                State(("enemy_visible", false)));
            yield return Remaining(
                "Validate_OpenedMethodPreconditionFails",
                new Scene().Task("run_to_cover").Task("crouch").Record("take_cover", "run_and_hide", 0, 2, 0, true, Requires("enemy_visible", true)),
                new[] { "run_to_cover", "crouch" },
                State(("enemy_visible", false)));
            yield return Remaining(
                "Validate_OpenedMethodInvariantFails",
                new Scene().Task("take_detour").Task("cross_detour").Record("reach_exit", "safe_route", 0, 2, 0, true, inv: Requires("route_is_dangerous", true)),
                new[] { "take_detour", "cross_detour" },
                State(("route_is_dangerous", false)));
            yield return Remaining(
                "Validate_UnopenedMethodInvariantFails",
                new Scene().Task("go").Record("reach_exit", "safe_route", 0, 1, 0, false, inv: Requires("route_is_dangerous", true)),
                new[] { "go" },
                State(("route_is_dangerous", false)));
            yield return Remaining(
                "Validate_UnjustifiedMethod_FailedConditionsListPreconditionsBeforeInvariants",
                new Scene().Task("go").Record("reach_exit", "safe_route", 0, 1, 0, false, Requires("a", true), Requires("b", true)),
                new[] { "go" },
                State(("a", false), ("b", false)));
            yield return Remaining(
                "Validate_OuterAndInnerOpenAtSameIndex",
                new Scene().Task("walk_south").Record("check_area", "sweep", 0, 1, 1, true, inv: Requires("is_night", true))
                    .Record("patrol", "night_shift", 0, 1, 0, true, inv: Requires("is_night", true)),
                new[] { "walk_south" },
                State(("is_night", false)));
            yield return Remaining(
                "Validate_EmptySpanAtCursor",
                new Scene().Task("strike").Record("ensure_armed", "already_armed", 0, 0, 1, false, Requires("armed", true)).Record("strike_target", "strike", 0, 1, 1, false),
                new[] { "strike" },
                State(("armed", false)));
            yield return Remaining(
                "Validate_TrailingEmptySpanFails",
                new Scene().Task("work").Record("finish", "check", 1, 1, 0, false, Requires("done", true)),
                new[] { "work" },
                State(("done", false)));
            yield return Remaining(
                "Validate_MethodCheckedBeforeTaskAtSameIndex",
                new Scene().Task("act", Requires("able", true)).Record("go", "now", 0, 1, 0, false, Requires("ready", true)),
                new[] { "act" },
                State());
            yield return Remaining("Validate_RecordBeyondPlan", new Scene().Task("a").Record("go", "now", 0, 2, 0, false), new[] { "a" }, State());
            yield return Remaining(
                "Validate_EffectThrows",
                new Scene().Task("flip", effect: new EffectSet("Flip", EffectType.PlanOnly, new Effect("count", EffectOperator.Not))),
                new[] { "flip" },
                State(("count", 1)));
            yield return Remaining(
                "Validate_StringActual_ReportsItsText",
                new Scene().Task("greet", Requires("mood", "happy")),
                new[] { "greet" },
                State(("mood", "grumpy"), ("extra", 3)));
            foreach (var example in WorkedExamples())
            {
                yield return example;
            }
        }

        private static IEnumerable<TestCaseData> WorkedExamples()
        {
            // Case 3: reach_exit.safe_route opened by take_detour; route_is_dangerous now false.
            var three = new Scene().Task("take_detour").Task("cross_detour")
                .Record("reach_exit", "safe_route", 0, 2, 0, false, Requires("route_is_dangerous", true), Requires("route_is_dangerous", true));
            yield return Executed("Validate_CaseThree", three, State(("route_is_dangerous", false)));

            // Case 4: loot_room_b.pry opened; has_crowbar false.
            var four = new Scene().Task("open_crate", Requires("has_crowbar", true)).Record("loot_room_b", "pry", 0, 1, 0, false);
            yield return Executed("Validate_CaseFour", four, State(("has_crowbar", false)));

            // Case 6: take_cover.run_and_hide opened by run_to_cover; enemy_visible became false.
            var six = new Scene().Task("run_to_cover").Task("crouch").Record("take_cover", "run_and_hide", 0, 2, 0, false, Requires("enemy_visible", true));
            yield return Executed("Validate_CaseSix", six, State(("enemy_visible", false)));

            // Case 7: plan [walk, strike]; already_armed [1,1) is never opened; armed false.
            var seven = new Scene().Task("walk").Task("strike").Record("approach", "walk", 0, 1, 1, false)
                .Record("ensure_armed", "already_armed", 1, 1, 1, false, Requires("armed", true)).Record("strike_target", "strike", 1, 2, 1, false);
            yield return Executed("Validate_CaseSeven", seven, State(("armed", false)));

            // Case 10: plan [walk_north, walk_south] under check_area.sweep and patrol.night_shift; is_night false.
            var ten = new Scene().Task("walk_north").Task("walk_south").Record("check_area", "sweep", 0, 2, 1, false, inv: Requires("is_night", true))
                .Record("patrol", "night_shift", 0, 2, 0, false, inv: Requires("is_night", true));
            yield return Executed("Validate_CaseTen", ten, State(("is_night", false)));
        }

        // Plans of seeded random domains at random cursor positions after random world changes, through the
        // executable plan overload, and random remaining parts (any span, depth and opened flag) through the other.
        private static IEnumerable<TestCaseData> RandomCases()
        {
            for (var seed = 0; seed < RandomSeeds; seed++)
            {
                var current = seed;
                yield return Case(
                    "Validate_RandomPlan_Seed" + seed,
                    () => RandomScript(current, null),
                    () =>
                    {
                        var domain = RandomDomain.Build(current);
                        using var validator = new NativeCorePlanValidator(domain);
                        return RandomScript(current, validator);
                    });
                yield return Case(
                    "Validate_RandomRemainingParts_Seed" + seed,
                    () => RandomRemaining(current, null),
                    () =>
                    {
                        var domain = RandomDomain.Build(current);
                        using var validator = new NativeCorePlanValidator(domain);
                        return RandomRemaining(current, validator);
                    });
            }
        }

        private static string RandomScript(int seed, NativeCorePlanValidator native)
        {
            var domain = native?.Domain ?? RandomDomain.Build(seed);
            var random = new Random(seed * 7919);
            var log = new List<string>();
            for (var attempt = 0; attempt < 4; attempt++)
            {
                var start = RandomDomain.State(random);
                PlanningResult result;
                try
                {
                    result = new Planner(domain, new DepthFirstStrategy(), new PlannerOptions(4)).Plan(new ITask[] { domain.GetCompound("c0") }, start);
                }
                catch (Exception exception)
                {
                    log.Add("planning failed: " + exception.GetType().Name);
                    continue;
                }

                var plan = ExecutablePlan.FromResult(result);
                log.Add("plan=" + string.Join(",", plan.Tasks.Select(t => t.Id)) + " records=" + PlannerParity.Describe(plan.Decompositions));
                for (var change = 0; change < ChangesPerPlan; change++)
                {
                    var executed = random.Next(plan.Tasks.Count + 1);
                    var at = ValidationParity.At(plan, executed, random.Next(2) == 0);
                    var state = start.Copy();
                    for (var write = random.Next(4); write > 0; write--)
                    {
                        RandomDomain.Write(state, random);
                    }

                    log.Add(Describe(at, domain, native) + " " + ValidationParity.Validate(native, at, state));
                }
            }

            return string.Join("\n", log);
        }

        private static string RandomRemaining(int seed, NativeCorePlanValidator native)
        {
            var domain = native?.Domain ?? RandomDomain.Build(seed);
            var random = new Random(seed * 104729);
            var primitives = domain.Primitives.ToList();
            var methods = domain.Methods.ToList();
            var log = new List<string>();
            for (var round = 0; round < ChangesPerPlan; round++)
            {
                var tasks = Enumerable.Range(0, random.Next(5)).Select(_ => primitives[random.Next(primitives.Count)]).ToList();
                var records = new List<MethodDecomposition>();
                for (var r = random.Next(5); r > 0; r--)
                {
                    var method = methods[random.Next(methods.Count)];
                    var start = random.Next(tasks.Count + 1);
                    // Ends beyond the tasks now and then: the range error must match too.
                    var end = Math.Min(start + random.Next(3), tasks.Count + (random.Next(12) == 0 ? 1 : 0));
                    var compound = domain.Compounds.First(c => c.Methods.Contains(method));
                    records.Add(new MethodDecomposition(method, compound, start, Math.Max(start, end), random.Next(3), new[] { method }, Array.Empty<Method>(), random.Next(2) == 0));
                }

                var state = RandomDomain.State(random);
                for (var write = random.Next(3); write > 0; write--)
                {
                    RandomDomain.Write(state, random);
                }

                log.Add("tasks=[" + string.Join(",", tasks.Select(t => t.Id)) + "] records=" + PlannerParity.Describe(records) + " "
                    + ValidationParity.Validate(native, tasks, records, state));
            }

            return string.Join("\n", log);
        }

        private static string Describe(ExecutablePlan plan, HtnGraph.Domain.Domain domain, NativeCorePlanValidator native)
        {
            if (native == null)
            {
                return ValidationParity.Describe(plan);
            }

            using var nativePlan = native.ToNative(plan);
            return ValidationParity.Describe(nativePlan, domain);
        }

        private static TestCaseData PlanCase(string name, Func<(HtnGraph.Domain.Domain Domain, ExecutablePlan Plan)> make)
        {
            return Case(
                name,
                () => string.Join("\n", ValidationParity.CursorStates(make().Plan).Select(ValidationParity.Describe)),
                () =>
                {
                    var (domain, plan) = make();
                    using var validator = new NativeCorePlanValidator(domain);
                    return string.Join("\n", ValidationParity.CursorStates(plan).Select(state => Describe(state, domain, validator)));
                });
        }

        private static TestCaseData Remaining(string name, Scene scene, string[] taskIds, Func<WorldState> state)
        {
            string Script(NativeCorePlanValidator native, HtnGraph.Domain.Domain domain)
            {
                var tasks = taskIds.Select(id => domain.GetPrimitive(id)).ToList();
                return ValidationParity.Validate(native, tasks, scene.Records(domain), state());
            }

            return Case(
                name,
                () => Script(null, scene.Build()),
                () =>
                {
                    var domain = scene.Build();
                    using var validator = new NativeCorePlanValidator(domain);
                    return Script(validator, domain);
                });
        }

        // A scene's plan at every cursor state, validated through the executable plan overload.
        private static TestCaseData Executed(string name, Scene scene, Func<WorldState> state)
        {
            string Script(NativeCorePlanValidator native, HtnGraph.Domain.Domain domain)
            {
                var plan = new ExecutablePlan(scene.TaskIds.Select(id => domain.GetPrimitive(id)).ToList(), scene.Records(domain));
                return string.Join("\n", ValidationParity.CursorStates(plan).Select(at => Describe(at, domain, native) + " " + ValidationParity.Validate(native, at, state())));
            }

            return Case(
                name,
                () => Script(null, scene.Build()),
                () =>
                {
                    var domain = scene.Build();
                    using var validator = new NativeCorePlanValidator(domain);
                    return Script(validator, domain);
                });
        }

        private static TestCaseData Case(string name, Func<string> managed, Func<string> native)
        {
            return new TestCaseData(managed, native).SetName("Script_NativeCore_MatchesTheCSharpCore(" + name + ")");
        }

        private static (HtnGraph.Domain.Domain Domain, ExecutablePlan Plan) CaseSeven()
        {
            var scene = new Scene().Task("walk").Task("strike").Record("approach", "walk", 0, 1, 0, false)
                .Record("ensure_armed", "already_armed", 1, 1, 0, false).Record("strike_target", "strike", 1, 2, 0, false);
            var domain = scene.Build();
            return (domain, new ExecutablePlan(scene.TaskIds.Select(id => domain.GetPrimitive(id)).ToList(), scene.Records(domain)));
        }

        private static (HtnGraph.Domain.Domain Domain, ExecutablePlan Plan) CaseTen()
        {
            var scene = new Scene().Task("walk_north").Task("walk_south").Record("check_area", "sweep", 0, 2, 1, false).Record("patrol", "night_shift", 0, 2, 0, false);
            var domain = scene.Build();
            return (domain, new ExecutablePlan(scene.TaskIds.Select(id => domain.GetPrimitive(id)).ToList(), scene.Records(domain)));
        }

        private static Scene KeyDoorScene()
        {
            return new Scene()
                .Task("go_to_key").Task("pickup_key", effect: Set("has_key", true, EffectType.PlanOnly)).Task("go_to_door")
                .Task("open_door", Requires("has_key", true), Set("door_open", true, EffectType.PlanOnly)).Task("go_to_goal", Requires("door_open", true))
                .Record("ensure_has_key", "acquire_key", 0, 2, 1, false, Requires("has_key", false))
                .Record("ensure_door_open", "open_door", 2, 4, 1, false, Requires("door_open", false))
                .Record("escape", "prepare_and_exit", 0, 5, 0, false);
        }

        private static Scene InfeasibleScene()
        {
            return new Scene().Task("walk", effect: Set("walked", true, EffectType.PlanOnly)).Task("open", Requires("has_key", true));
        }

        private static Constraint Requires(string key, WorldValue value)
        {
            return Constraint.Named(key + " is " + value, c => c.Is(key, value));
        }

        private static EffectSet Set(string key, WorldValue value, EffectType type)
        {
            return new EffectSet("Set " + key, type, new Effect(key, EffectOperator.Set, value));
        }

        private static Func<WorldState> State(params (string Key, WorldValue Value)[] entries)
        {
            return () => TestDomains.State(entries);
        }

        /// <summary>
        /// The C# tests' free-standing tasks and records placed in a domain: every task under a holder compound,
        /// each record's compound with its one method (ID "compound.method", no subtasks) and conditions.
        /// </summary>
        private sealed class Scene
        {
            private readonly List<PrimitiveTask> _tasks = new List<PrimitiveTask>();
            private readonly List<(string Compound, string Method, int Start, int End, int Depth, bool Opened, Constraint Pre, Constraint Inv)> _records =
                new List<(string, string, int, int, int, bool, Constraint, Constraint)>();

            public IEnumerable<string> TaskIds => _tasks.Select(t => t.Id);

            public Scene Task(string id, Constraint precondition = null, EffectSet effect = null)
            {
                _tasks.Add(new PrimitiveTask(id, id, "test." + id, precondition == null ? null : new[] { precondition }, effect == null ? null : new[] { effect }));
                return this;
            }

            public Scene Record(string compound, string method, int start, int end, int depth, bool opened, Constraint pre = null, Constraint inv = null)
            {
                _records.Add((compound, method, start, end, depth, opened, pre, inv));
                return this;
            }

            public HtnGraph.Domain.Domain Build()
            {
                var compounds = new List<CompoundTask>();
                var holder = new CompoundTask("holder", "Holder");
                holder.AddMethod(new Method("holder.all", "All", new Constraint[0], _tasks.Cast<ITask>().ToArray()));
                compounds.Add(holder);
                foreach (var record in _records)
                {
                    var compound = new CompoundTask(record.Compound, record.Compound);
                    compound.AddMethod(new Method(
                        record.Compound + "." + record.Method,
                        record.Method,
                        record.Pre == null ? new Constraint[0] : new[] { record.Pre },
                        new ITask[0],
                        record.Inv == null ? null : new[] { record.Inv }));
                    compounds.Add(compound);
                }

                return new HtnGraph.Domain.Domain("test", "Test", compounds);
            }

            public List<MethodDecomposition> Records(HtnGraph.Domain.Domain domain)
            {
                return _records.Select(r =>
                {
                    var method = domain.GetMethod(r.Compound + "." + r.Method);
                    return new MethodDecomposition(method, domain.GetCompound(r.Compound), r.Start, r.End, r.Depth, new[] { method }, new Method[0], r.Opened);
                }).ToList();
            }
        }

        /// <summary>
        /// A domain generated from a seed: integer and Bool keys, primitives with preconditions and effects (some of
        /// which fail on a value of another kind), compounds whose methods have preconditions, invariants and subtasks
        /// (recursion included); and random states and writes over its keys, of either kind.
        /// </summary>
        private static class RandomDomain
        {
            private static readonly string[] IntKeys = { "i0", "i1", "i2" };
            private static readonly string[] BoolKeys = { "b0", "b1" };

            public static HtnGraph.Domain.Domain Build(int seed)
            {
                var random = new Random(seed);
                var constraints = 0;
                Constraint NewConstraint()
                {
                    var name = "k" + constraints++;
                    var picks = Enumerable.Range(0, 1 + random.Next(2)).Select(_ => (Int: random.Next(3) > 0, Key: random.Next(3), Op: random.Next(6), Value: random.Next(4))).ToList();
                    return Constraint.Named(name, c =>
                    {
                        foreach (var pick in picks)
                        {
                            if (!pick.Int)
                            {
                                c.Is(BoolKeys[pick.Key % 2], pick.Value % 2 == 0);
                                continue;
                            }

                            var key = IntKeys[pick.Key];
                            switch (pick.Op)
                            {
                                case 0: c.Is(key, pick.Value); break;
                                case 1: c.IsNot(key, pick.Value); break;
                                case 2: c.Greater(key, pick.Value); break;
                                case 3: c.Less(key, pick.Value); break;
                                case 4: c.GreaterOrEqual(key, pick.Value); break;
                                default: c.LessOrEqual(key, pick.Value); break;
                            }
                        }
                    });
                }

                var effectSets = 0;
                EffectSet NewEffects()
                {
                    var effects = new List<Effect>();
                    for (var i = 0; i < 1 + random.Next(2); i++)
                    {
                        var roll = random.Next(10);
                        var key = IntKeys[random.Next(3)];
                        if (roll < 4)
                        {
                            effects.Add(new Effect(key, EffectOperator.Set, WorldValue.FromInt(random.Next(4))));
                        }
                        else if (roll < 7)
                        {
                            effects.Add(new Effect(key, EffectOperator.Add, WorldValue.FromInt(1), WorldValue.FromInt(0)));
                        }
                        else
                        {
                            effects.Add(new Effect(BoolKeys[random.Next(2)], EffectOperator.Set, WorldValue.FromBool(random.Next(2) == 0)));
                        }
                    }

                    return new EffectSet("e" + effectSets++, random.Next(2) == 0 ? EffectType.PlanOnly : EffectType.PlanAndExecute, effects);
                }

                var primitives = new List<(Constraint Pre, List<EffectSet> Effects)>();
                for (var p = 0; p < 3 + random.Next(4); p++)
                {
                    primitives.Add((random.Next(3) == 0 ? NewConstraint() : null, Enumerable.Range(0, random.Next(3)).Select(_ => NewEffects()).ToList()));
                }

                var builder = new DomainBuilder("Random " + seed, "random");
                var declared = new HashSet<int>();
                var compoundCount = 2 + random.Next(3);
                for (var c = 0; c < compoundCount; c++)
                {
                    var compound = builder.Compound("C" + c, "c" + c);
                    for (var m = 0; m < 1 + random.Next(3); m++)
                    {
                        var method = compound.Method("M" + m, "c" + c + ".m" + m);
                        if (random.Next(2) == 0)
                        {
                            method.Condition(NewConstraint());
                        }

                        if (random.Next(3) == 0)
                        {
                            method.Invariant(NewConstraint());
                        }

                        for (var s = 0; s < 1 + random.Next(3); s++)
                        {
                            var subtask = random.Next(4) == 0 ? -1 - random.Next(compoundCount) : random.Next(primitives.Count);
                            if (subtask < 0)
                            {
                                method.Call("c" + (-1 - subtask));
                            }
                            else if (!declared.Add(subtask))
                            {
                                method.UsePrimitive("p" + subtask);
                            }
                            else
                            {
                                var primitive = method.Action("P" + subtask, "p" + subtask).Do("random.p" + subtask);
                                if (primitives[subtask].Pre != null)
                                {
                                    primitive.Condition(primitives[subtask].Pre);
                                }

                                foreach (var effects in primitives[subtask].Effects)
                                {
                                    primitive.Effect(effects);
                                }
                            }
                        }
                    }
                }

                return builder.Build();
            }

            public static WorldState State(Random random)
            {
                var state = new WorldState();
                foreach (var key in IntKeys)
                {
                    if (random.Next(5) > 0)
                    {
                        state.Set(key, random.Next(4));
                    }
                }

                foreach (var key in BoolKeys)
                {
                    if (random.Next(5) > 0)
                    {
                        state.Set(key, random.Next(2) == 0);
                    }
                }

                return state;
            }

            // One world change: an Int or Bool key set to a value, now and then of the other kind (so conditions
            // and effects fail with a WorldValueException), or a key unknown to the domain.
            public static void Write(WorldState state, Random random)
            {
                var roll = random.Next(12);
                if (roll == 0)
                {
                    state.Set("outside", random.Next(4));
                }
                else if (roll == 1)
                {
                    state.Set(IntKeys[random.Next(3)], random.Next(2) == 0);
                }
                else if (roll < 8)
                {
                    state.Set(IntKeys[random.Next(3)], random.Next(4));
                }
                else
                {
                    state.Set(BoolKeys[random.Next(2)], random.Next(2) == 0);
                }
            }
        }
    }
}
