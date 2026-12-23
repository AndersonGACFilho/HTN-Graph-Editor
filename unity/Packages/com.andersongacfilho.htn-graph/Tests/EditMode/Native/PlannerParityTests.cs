namespace HtnGraph.Tests.Native
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using HtnGraph.Conditions;
    using HtnGraph.Domain;
    using HtnGraph.Effects;
    using HtnGraph.Native;
    using HtnGraph.Planning;
    using HtnGraph.Tests.Planning;
    using HtnGraph.Tests.Support;
    using HtnGraph.World;
    using NUnit.Framework;

    /// <summary>
    /// Parity of the native planner with the C# core while both exist (#65): every worked example of #16
    /// and #18 and domains generated from seeds run once through the C# core's <see cref="Planner"/> and
    /// once through <see cref="NativeCorePlanner"/>, with and without subscribers, and both give the same
    /// plans, records with candidates and failed methods, roots, final states, exceptions, strategy calls,
    /// event sequences (plan built with its counters, plan decided, every trace entry with its payload) and
    /// planning cost (<see cref="PlanningCostRecorder"/> against <see cref="NativePlanningCostRecorder"/>).
    /// The conformance fixtures are compared by <c>PlannerFixtureParityTests</c>.
    /// </summary>
    public class PlannerParityTests
    {
        private const int RandomSeeds = 60;

        /// <summary>A script gives the same text (results, events, cost, or exception) through both planners.</summary>
        /// <param name="managed">The script on the C# core.</param>
        /// <param name="native">The script on the native core.</param>
        [TestCaseSource(nameof(PlannerCases))]
        [TestCaseSource(nameof(EventCases))]
        [TestCaseSource(nameof(RandomCases))]
        public void Script_NativeCore_MatchesTheCSharpCore(Func<string> managed, Func<string> native)
        {
            Assert.That(native(), Is.EqualTo(managed()));
        }

        /// <summary>The native core formats a planning cost as the C# core's ToString does.</summary>
        /// <param name="cost">The cost.</param>
        [TestCaseSource(nameof(Costs))]
        public void CostText_NativeCore_MatchesTheCSharpCore(PlanningCost cost)
        {
            Assert.That(NativePlanningCostRecorder.Format(cost), Is.EqualTo(cost.ToString()));
        }

        /// <summary>Without subscribers, no native event is subscribed, so the native core builds no payload.</summary>
        [Test]
        public void Plan_NoSubscribers_SubscribesNoNativeEvent()
        {
            var domain = TestDomains.KeyDoor();
            using var planner = new NativeCorePlanner(domain, new DepthFirstStrategy());
            planner.Plan(new ITask[] { domain.GetCompound("escape") }, TestDomains.KeyDoorState());
            var traced = 0;
            using (planner.TraceRecorded.Subscribe(_ => traced++))
            {
                planner.Plan(new ITask[] { domain.GetCompound("escape") }, TestDomains.KeyDoorState());
            }

            planner.Plan(new ITask[] { domain.GetCompound("escape") }, TestDomains.KeyDoorState());

            Assert.That(traced, Is.EqualTo(12));
        }

        // #16: every C# PlannerTests example (the key-door domain, backtracking, roots, limits, errors).
        private static IEnumerable<TestCaseData> PlannerCases()
        {
            foreach (var c in Planned("Plan_KeyDoorDomain", TestDomains.KeyDoor, "escape", TestDomains.KeyDoorState))
            {
                yield return c;
            }

            foreach (var c in Planned("Plan_KeyDoorDomainEmptyState_HasNoPlan", TestDomains.KeyDoor, "escape", () => new WorldState()))
            {
                yield return c;
            }

            foreach (var c in Planned("Plan_SameInputsTwice", TestDomains.KeyDoor, "escape", TestDomains.KeyDoorState, calls: 2))
            {
                yield return c;
            }

            foreach (var c in Planned("Plan_PlanAndExecuteEffect", () => Domain(ArmAndFire()), "attack", () => new WorldState()))
            {
                yield return c;
            }

            foreach (var c in Planned("Plan_FirstMethodFails", () => Domain(Backtracking()), "gather", () => new WorldState()))
            {
                yield return c;
            }

            foreach (var c in Planned("Plan_FailedOuterMethod", () => Domain(OuterInner()), "outer", () => new WorldState()))
            {
                yield return c;
            }

            foreach (var c in Planned("Plan_CandidatesFollowStrategyOrder", () => Domain(TestDomains.CompoundWithMethods(3)), "pick", () => new WorldState(), () => new ReverseStrategy()))
            {
                yield return c;
            }

            foreach (var c in Planned("Plan_EmptyMethod", () => Domain(Compound("done", TestDomains.Method("done.nothing", null))), "done", () => new WorldState()))
            {
                yield return c;
            }

            foreach (var c in Planned("Plan_InfeasibleMethod", () => Domain(BlockedAndFree()), "pick", () => new WorldState(), () => new RecordingStrategy()))
            {
                yield return c;
            }

            foreach (var c in Planned("Plan_InvariantFails", () => Domain(Guarded()), "pick", () => TestDomains.State(("safe", false)), () => new RecordingStrategy()))
            {
                yield return c;
            }

            foreach (var c in Planned("Plan_MissingKey", () => Domain(Compound("pick", TestDomains.Method("pick.blocked", TestDomains.Is("absent", true), TestDomains.Primitive("a")))), "pick", () => new WorldState()))
            {
                yield return c;
            }

            foreach (var c in Planned("Plan_StrategyReceivesDepth", () => Domain(Nested()), "outer", () => new WorldState(), () => new RecordingStrategy()))
            {
                yield return c;
            }

            foreach (var c in Planned("Plan_StrategyCalledWithNoFeasibleMethods", () => Domain(Compound("pick", TestDomains.Method("pick.blocked", TestDomains.Is("open", true), TestDomains.Primitive("a")))), "pick", () => new WorldState(), () => new RecordingStrategy()))
            {
                yield return c;
            }

            foreach (var c in Planned("Plan_SecondRootFails", ThreeRoots, new[] { "r1", "r2", "r3" }, () => new WorldState(), () => new RecordingStrategy()))
            {
                yield return c;
            }

            foreach (var c in Planned("Plan_EmptyRootList", TestDomains.KeyDoor, new string[0], () => new WorldState()))
            {
                yield return c;
            }

            foreach (var c in Planned("Plan_PrimitiveRoot", TestDomains.Loop, d => new ITask[] { TestDomains.Primitive("step") }, () => new WorldState()))
            {
                yield return c;
            }

            foreach (var c in Planned("Plan_RecursiveLoopWithMaxDepthEight", TestDomains.Loop, "loop", () => new WorldState(), options: () => new PlannerOptions(8)))
            {
                yield return c;
            }

            foreach (var c in Planned("Plan_RecursiveLoopAtMaxSupportedDepth", TestDomains.Loop, "loop", () => new WorldState(), options: () => new PlannerOptions(PlannerOptions.MaxSupportedDepth)))
            {
                yield return c;
            }

            foreach (var c in Planned("Plan_RecursionWithStopCondition", TestDomains.CounterLoop, "count", () => TestDomains.State(("counter", 0))))
            {
                yield return c;
            }

            foreach (var c in Planned("Plan_StrategyDropsMethod", () => Domain(TestDomains.CompoundWithMethods(2)), "pick", () => new WorldState(), () => new DropFirstStrategy()))
            {
                yield return c;
            }

            foreach (var c in Planned("Plan_StrategyDuplicatesMethod", () => Domain(TestDomains.CompoundWithMethods(2)), "pick", () => new WorldState(), () => new DuplicateFirstStrategy()))
            {
                yield return c;
            }

            foreach (var c in Planned("Plan_UnknownTaskType", TestDomains.Loop, d => new ITask[] { new ForeignTask() }, () => new WorldState()))
            {
                yield return c;
            }

            foreach (var c in Planned("Plan_UnknownTaskTypeAfterAPlannedRoot", TestDomains.Loop, d => new ITask[] { d.GetPrimitive("step"), new ForeignTask() }, () => new WorldState()))
            {
                yield return c;
            }

            foreach (var c in Planned("Plan_EffectThrows", () => Domain(FlipNumber()), "flip_all", () => TestDomains.State(("count", 1))))
            {
                yield return c;
            }

            yield return Case("Plan_ReentrantCall_ThrowsInvalidOperationException", () => Domain(TestDomains.CompoundWithMethods(1)), () => new RecordingStrategy(), null, (make, strategy) =>
            {
                using var planner = make();
                var compound = Root(planner);
                ((RecordingStrategy)strategy).OnCall = () => planner.Plan(new ITask[] { compound }, new WorldState());
                return PlannerParity.Run(planner, new ITask[] { compound }, () => new WorldState());
            });
        }

        // #18: every C# PlannerEventsTests, PlanningTraceTests and PlanningCostRecorderTests example on a planner.
        private static IEnumerable<TestCaseData> EventCases()
        {
            foreach (var c in Planned("Plan_TwoRootsSecondFails", () => Domain(Compound("r1", TestDomains.Method("r1.go", null, TestDomains.Primitive("a"))), Compound("r2", TestDomains.Method("r2.go", TestDomains.Is("open", true), TestDomains.Primitive("b")))), new[] { "r1", "r2" }, () => new WorldState()))
            {
                yield return c;
            }

            foreach (var c in Planned("Plan_Backtracking_PlanDecidedOmitsAbandonedRecords", () => Domain(Gather()), "gather", () => new WorldState()))
            {
                yield return c;
            }

            foreach (var c in Planned("Plan_CaseNineDomain", () => Domain(Gather()), "gather", () => new WorldState(), CaseNineStrategy))
            {
                yield return c;
            }

            foreach (var c in Planned("Plan_AbandonedBranch", () => Domain(AbandonedBranch()), "gather", () => new WorldState()))
            {
                yield return c;
            }

            foreach (var c in Planned("Plan_DepthLimitReached", TestDomains.Loop, "loop", () => new WorldState(), options: () => new PlannerOptions(3)))
            {
                yield return c;
            }

            foreach (var c in Planned("Plan_CompoundWithoutFeasibleMethod", () => Domain(WithoutFeasible()), "root", () => new WorldState()))
            {
                yield return c;
            }

            foreach (var c in Planned("Plan_RejectedPrimitive", () => Domain(Blocked()), "door", () => new WorldState()))
            {
                yield return c;
            }

            foreach (var c in Planned("Plan_DepthLimit", TestDomains.Loop, "loop", () => new WorldState(), options: () => new PlannerOptions(2)))
            {
                yield return c;
            }

            foreach (var c in Planned("Plan_RootFails", () => Domain(Blocked()), new[] { "door", "door" }, () => new WorldState()))
            {
                yield return c;
            }

            yield return Case("Plan_SubscriberAddedDuringCall_ReceivesNextCallOnly", TestDomains.KeyDoor, () => new DepthFirstStrategy(), null, (make, strategy) =>
            {
                using var planner = make();
                var late = 0;
                var added = false;
                IDisposable lateSubscription = null;
                using (planner.TraceRecorded.Subscribe(_ =>
                {
                    if (!added)
                    {
                        added = true;
                        lateSubscription = planner.PlanBuilt.Subscribe(__ => late++);
                    }
                }))
                {
                    planner.Plan(new ITask[] { Root(planner) }, TestDomains.KeyDoorState());
                    planner.Plan(new ITask[] { Root(planner) }, TestDomains.KeyDoorState());
                }

                lateSubscription?.Dispose();
                return "late=" + late;
            });
            yield return Case("Plan_PlanBuiltHandlerThrows_PropagatesAndRaisesNoPlanDecided", TestDomains.KeyDoor, () => new DepthFirstStrategy(), null, (make, strategy) =>
            {
                using var planner = make();
                var decided = 0;
                using (planner.PlanBuilt.Subscribe(_ => throw new FormatException("handler failed")))
                using (planner.PlanDecided.Subscribe(_ => decided++))
                {
                    return PlannerParity.Outcome(() => PlannerParity.Describe(planner.Plan(new ITask[] { Root(planner) }, TestDomains.KeyDoorState()))) + " decided=" + decided;
                }
            });
            yield return Case("Plan_TraceHandlerThrows_StopsTheSearch", TestDomains.KeyDoor, () => new DepthFirstStrategy(), null, (make, strategy) =>
            {
                using var planner = make();
                var entries = new List<string>();
                var built = 0;
                using (planner.TraceRecorded.Subscribe(entry =>
                {
                    entries.Add(PlannerParity.Describe(entry));
                    if (entry.Kind == PlanningTraceKind.PrimitivePlanned)
                    {
                        throw new InvalidCastException("trace failed at " + entry.Task.Id);
                    }
                }))
                using (planner.PlanBuilt.Subscribe(_ => built++))
                {
                    var state = TestDomains.KeyDoorState();
                    var outcome = PlannerParity.Outcome(() => PlannerParity.Describe(planner.Plan(new ITask[] { Root(planner) }, state)));
                    return outcome + " built=" + built + " state=" + state + "\n" + string.Join("\n", entries);
                }
            });
            yield return Case("Plan_PlanDecidedHandlerThrows_Propagates", TestDomains.KeyDoor, () => new DepthFirstStrategy(), null, (make, strategy) =>
            {
                using var planner = make();
                using (planner.PlanDecided.Subscribe(_ => throw new FormatException("decided failed")))
                {
                    return PlannerParity.Outcome(() => PlannerParity.Describe(planner.Plan(new ITask[] { Root(planner) }, TestDomains.KeyDoorState())));
                }
            });
            yield return Case("Attach_DisposeHandle_StopsRecording", TestDomains.KeyDoor, () => new DepthFirstStrategy(), null, (make, strategy) =>
            {
                using var planner = make();
                planner.AttachCost();
                planner.Plan(new ITask[] { Root(planner) }, TestDomains.KeyDoorState());
                return planner.CostLine();
            });
            yield return Case("Attach_TwoPlanners_SumsBoth", TestDomains.KeyDoor, () => new DepthFirstStrategy(), null, (make, strategy) =>
            {
                using var first = make();
                using var second = make();
                if (first is NativePlannerUnderTest nativeFirst && second is NativePlannerUnderTest nativeSecond)
                {
                    using var recorder = new NativePlanningCostRecorder();
                    using (recorder.Attach(nativeFirst.Planner))
                    using (recorder.Attach(nativeSecond.Planner))
                    {
                        first.Plan(new ITask[] { Root(first) }, TestDomains.KeyDoorState());
                        second.Plan(new ITask[] { Root(second) }, TestDomains.KeyDoorState());
                    }

                    first.Plan(new ITask[] { Root(first) }, TestDomains.KeyDoorState());
                    return PlannerParity.Describe(recorder.Snapshot(), NativePlanningCostRecorder.Format(PlannerParity.WithoutDuration(recorder.Snapshot())));
                }

                var managed = new PlanningCostRecorder();
                using (managed.Attach(((ManagedPlannerUnderTest)first).Planner))
                using (managed.Attach(((ManagedPlannerUnderTest)second).Planner))
                {
                    first.Plan(new ITask[] { Root(first) }, TestDomains.KeyDoorState());
                    second.Plan(new ITask[] { Root(second) }, TestDomains.KeyDoorState());
                }

                first.Plan(new ITask[] { Root(first) }, TestDomains.KeyDoorState());
                return PlannerParity.Describe(managed.Snapshot(), PlannerParity.Text(managed.Snapshot()));
            });
        }

        // Domains generated from seeds, built through DomainBuilder and NativeDomainBuilder from one description.
        private static IEnumerable<TestCaseData> RandomCases()
        {
            for (var seed = 0; seed < RandomSeeds; seed++)
            {
                var spec = RandomDomain.Generate(seed);
                foreach (var subscribe in new[] { true, false })
                {
                    var name = "Plan_RandomDomain_Seed" + seed + (subscribe ? "_WithSubscribers" : "_WithoutSubscribers");
                    string Run(bool native)
                    {
                        return PlannerParity.Outcome(() =>
                        {
                            var domain = spec.BuildManaged();
                            var strategy = spec.Strategy();
                            using IPlannerUnderTest planner = native
                                ? new NativePlannerUnderTest(domain, spec.BuildNative(), strategy, spec.Options)
                                : (IPlannerUnderTest)new ManagedPlannerUnderTest(domain, strategy, spec.Options);
                            return PlannerParity.Run(planner, spec.Roots(domain), spec.State, 2, subscribe);
                        });
                    }

                    yield return new TestCaseData((Func<string>)(() => Run(false)), (Func<string>)(() => Run(true))).SetName(name);
                }
            }
        }

        private static IEnumerable<TestCaseData> Costs()
        {
            var ticks = new long[] { 0, 1, 49, 50, 51, 99, 100, 149, 150, 500, 1200, 1249, 1250, 1251, 9999, 10000, 123456789, 864000000000 };
            for (var i = 0; i < ticks.Length; i++)
            {
                var cost = new PlanningCost(i % 4, TimeSpan.FromTicks(ticks[i]), i % 3, i % 2, (i + 1) % 2, i % 5, (i + 2) % 3);
                yield return new TestCaseData(cost).SetName("CostText_NativeCore_MatchesTheCSharpCore(" + ticks[i] + " ticks)");
            }
        }

        private static IEnumerable<TestCaseData> Planned(string name, Func<HtnGraph.Domain.Domain> domain, string root, Func<WorldState> state, Func<IMethodSelectionStrategy> strategy = null, Func<PlannerOptions> options = null, int calls = 1)
        {
            return Planned(name, domain, new[] { root }, state, strategy, options, calls);
        }

        private static IEnumerable<TestCaseData> Planned(string name, Func<HtnGraph.Domain.Domain> domain, string[] roots, Func<WorldState> state, Func<IMethodSelectionStrategy> strategy = null, Func<PlannerOptions> options = null, int calls = 1)
        {
            return Planned(name, domain, d => roots.Select(id => (ITask)d.GetCompound(id)).ToArray(), state, strategy, options, calls);
        }

        private static IEnumerable<TestCaseData> Planned(string name, Func<HtnGraph.Domain.Domain> domain, Func<HtnGraph.Domain.Domain, ITask[]> roots, Func<WorldState> state, Func<IMethodSelectionStrategy> strategy = null, Func<PlannerOptions> options = null, int calls = 1)
        {
            foreach (var subscribe in new[] { true, false })
            {
                yield return Case(name + (subscribe ? "_WithSubscribers" : "_WithoutSubscribers"), domain, strategy ?? (() => new DepthFirstStrategy()), options, (make, s) =>
                {
                    using var planner = make();
                    var d = planner is NativePlannerUnderTest native ? native.Planner.Domain : ((ManagedPlannerUnderTest)planner).Planner.Domain;
                    return PlannerParity.Run(planner, roots(d), state, calls, subscribe);
                });
            }
        }

        // The script receives a factory of planners over one fresh domain and strategy, and the strategy;
        // a recording strategy's calls are appended to its text.
        private static TestCaseData Case(string name, Func<HtnGraph.Domain.Domain> domain, Func<IMethodSelectionStrategy> strategy, Func<PlannerOptions> options, Func<Func<IPlannerUnderTest>, IMethodSelectionStrategy, string> script)
        {
            string Run(bool native)
            {
                return PlannerParity.Outcome(() =>
                {
                    var d = domain();
                    var s = strategy();
                    var o = options?.Invoke();
                    IPlannerUnderTest Make()
                    {
                        return native ? new NativePlannerUnderTest(d, null, s, o) : (IPlannerUnderTest)new ManagedPlannerUnderTest(d, s, o);
                    }

                    var text = script(Make, s);
                    return s is RecordingStrategy recording
                        ? text + "\ncalls " + string.Join(" ", recording.Calls.Select(c => c.TaskId + "[" + string.Join(",", c.Feasible) + "]@" + c.Depth))
                        : text;
                });
            }

            return new TestCaseData((Func<string>)(() => Run(false)), (Func<string>)(() => Run(true))).SetName(name);
        }

        private static CompoundTask Root(IPlannerUnderTest planner)
        {
            var domain = planner is NativePlannerUnderTest native ? native.Planner.Domain : ((ManagedPlannerUnderTest)planner).Planner.Domain;
            return domain.Compounds[0];
        }

        private static IMethodSelectionStrategy CaseNineStrategy()
        {
            return new DeclaredHeuristicStrategy(new Dictionary<string, MethodScore>
            {
                ["gather.berries"] = MethodScores.Constant(1),
                ["gather.wood"] = MethodScores.Constant(2),
                ["gather.stone"] = MethodScores.Constant(1),
            });
        }

        private static HtnGraph.Domain.Domain ThreeRoots()
        {
            var r1 = Compound("r1", TestDomains.Method("r1.go", null, TestDomains.Primitive("a")));
            var r2 = Compound("r2", TestDomains.Method("r2.go", TestDomains.Is("open", true), TestDomains.Primitive("b")));
            var r3 = Compound("r3", TestDomains.Method("r3.go", null, TestDomains.Primitive("c")));
            return Domain(r1, r2, r3);
        }

        private static CompoundTask ArmAndFire()
        {
            var arm = TestDomains.Primitive("arm", effects: new EffectSet("Armed", EffectType.PlanAndExecute, new Effect("armed", EffectOperator.Set, true)));
            var fire = TestDomains.Primitive("fire", TestDomains.Is("armed", true));
            return Compound("attack", TestDomains.Method("attack.go", null, arm, fire));
        }

        private static CompoundTask Backtracking()
        {
            var fetchWater = TestDomains.Primitive("fetch_water", effects: TestDomains.Set("wet", true));
            var boil = TestDomains.Primitive("boil", TestDomains.Is("has_pot", true));
            var water = Compound("water", TestDomains.Method("water.fetch", null, fetchWater, boil));
            return Compound("gather", TestDomains.Method("gather.water", null, water), TestDomains.Method("gather.berries", null, TestDomains.Primitive("pick_berries")));
        }

        private static CompoundTask OuterInner()
        {
            var mark = TestDomains.Primitive("mark", effects: TestDomains.Set("marked", true));
            var inner = Compound("inner", TestDomains.Method("inner.go", null, mark));
            var blocked = TestDomains.Primitive("blocked", TestDomains.Is("open", true));
            return Compound("outer", TestDomains.Method("outer.risky", null, inner, blocked), TestDomains.Method("outer.safe", null, TestDomains.Primitive("safe")));
        }

        private static CompoundTask BlockedAndFree()
        {
            return Compound(
                "pick",
                TestDomains.Method("pick.blocked", TestDomains.Is("open", true), TestDomains.Primitive("a")),
                TestDomains.Method("pick.free", null, TestDomains.Primitive("b")));
        }

        private static CompoundTask Guarded()
        {
            var guarded = new Method("pick.guarded", "Guarded", new Constraint[0], new ITask[] { TestDomains.Primitive("a") }, new[] { TestDomains.Is("safe", true) });
            return Compound("pick", guarded, TestDomains.Method("pick.free", null, TestDomains.Primitive("b")));
        }

        private static CompoundTask Nested()
        {
            var inner = Compound("inner", TestDomains.Method("inner.go", null, TestDomains.Primitive("a")));
            return Compound("outer", TestDomains.Method("outer.go", null, inner));
        }

        private static CompoundTask FlipNumber()
        {
            var flip = TestDomains.Primitive("flip", effects: new EffectSet("Flip", EffectType.PlanOnly, new Effect("count", EffectOperator.Not)));
            return Compound("flip_all", TestDomains.Method("flip_all.go", null, flip));
        }

        private static CompoundTask Gather()
        {
            var bucket = TestDomains.Primitive("use_bucket", TestDomains.Is("has_bucket", true));
            return Compound(
                "gather",
                TestDomains.Method("gather.water", null, bucket),
                TestDomains.Method("gather.berries", null, TestDomains.Primitive("pick_berries")),
                TestDomains.Method("gather.wood", null, TestDomains.Primitive("chop")),
                TestDomains.Method("gather.stone", null, TestDomains.Primitive("mine")));
        }

        private static CompoundTask AbandonedBranch()
        {
            var bucket = TestDomains.Primitive("use_bucket", TestDomains.Is("has_bucket", true));
            var water = Compound("water", TestDomains.Method("water.fetch", null, bucket));
            return Compound("gather", TestDomains.Method("gather.water", null, water), TestDomains.Method("gather.berries", null, TestDomains.Primitive("pick")));
        }

        private static CompoundTask WithoutFeasible()
        {
            var blocked = Compound("blocked", TestDomains.Method("blocked.go", TestDomains.Is("open", true), TestDomains.Primitive("a")));
            return Compound("root", TestDomains.Method("root.go", null, blocked), TestDomains.Method("root.other", null, TestDomains.Primitive("b")));
        }

        private static CompoundTask Blocked()
        {
            return Compound("door", TestDomains.Method("door.push", null, TestDomains.Primitive("push", TestDomains.Is("open", true))));
        }

        private static CompoundTask Compound(string id, params Method[] methods)
        {
            var compound = new CompoundTask(id, id);
            foreach (var method in methods)
            {
                compound.AddMethod(method);
            }

            return compound;
        }

        private static HtnGraph.Domain.Domain Domain(params CompoundTask[] compounds)
        {
            return new HtnGraph.Domain.Domain("test", "Test", compounds);
        }

        private sealed class ForeignTask : ITask
        {
            public string Id => "foreign";

            public string Name => "Foreign";
        }

        /// <summary>
        /// A domain generated from a seed: integer and Bool keys, primitives with preconditions and effects
        /// (some of which fail at planning time), compounds whose methods have preconditions, invariants and
        /// subtasks (recursion included), roots, a state, a depth limit and a strategy.
        /// </summary>
        private sealed class RandomDomain
        {
            private static readonly string[] IntKeys = { "i0", "i1", "i2" };
            private static readonly string[] BoolKeys = { "b0", "b1" };

            private readonly List<Primitive> _primitives = new List<Primitive>();
            private readonly List<List<MethodSpec>> _compounds = new List<List<MethodSpec>>();
            private readonly List<(string Key, WorldValue Value)> _state = new List<(string, WorldValue)>();
            private readonly List<int> _roots = new List<int>();
            private int _strategy;
            private int _seed;

            public PlannerOptions Options { get; private set; }

            public static RandomDomain Generate(int seed)
            {
                var random = new Random(seed);
                var spec = new RandomDomain { _seed = seed, _strategy = seed % 4, Options = new PlannerOptions(2 + random.Next(3)) };
                var constraints = 0;
                Constraint NewConstraint()
                {
                    var name = "k" + constraints++;
                    var conditions = 1 + random.Next(2);
                    var picks = Enumerable.Range(0, conditions).Select(_ => (Int: random.Next(3) > 0, Key: random.Next(3), Op: random.Next(6), Value: random.Next(4))).ToList();
                    return Constraint.Named(name, c =>
                    {
                        foreach (var pick in picks)
                        {
                            if (pick.Int)
                            {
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
                            else
                            {
                                c.Is(BoolKeys[pick.Key % 2], pick.Value % 2 == 0);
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
                        var roll = random.Next(20);
                        var key = IntKeys[random.Next(3)];
                        if (roll < 6)
                        {
                            effects.Add(new Effect(key, EffectOperator.Set, WorldValue.FromInt(random.Next(4))));
                        }
                        else if (roll < 11)
                        {
                            effects.Add(new Effect(key, EffectOperator.Add, WorldValue.FromInt(1), random.Next(2) == 0 ? WorldValue.FromInt(0) : (WorldValue?)null));
                        }
                        else if (roll < 15)
                        {
                            effects.Add(new Effect(key, EffectOperator.Subtract, WorldValue.FromInt(1), WorldValue.FromInt(0)));
                        }
                        else if (roll < 19)
                        {
                            effects.Add(new Effect(BoolKeys[random.Next(2)], EffectOperator.Set, WorldValue.FromBool(random.Next(2) == 0)));
                        }
                        else
                        {
                            // Fails at planning time on an Int key (WorldValueException in both cores).
                            effects.Add(new Effect(key, EffectOperator.Not));
                        }
                    }

                    return new EffectSet("e" + effectSets++, random.Next(2) == 0 ? EffectType.PlanOnly : EffectType.PlanAndExecute, effects);
                }

                for (var p = 0; p < 3 + random.Next(4); p++)
                {
                    spec._primitives.Add(new Primitive
                    {
                        Precondition = random.Next(3) == 0 ? NewConstraint() : null,
                        Effects = Enumerable.Range(0, random.Next(3)).Select(_ => NewEffects()).ToList(),
                    });
                }

                var compoundCount = 2 + random.Next(3);
                for (var c = 0; c < compoundCount; c++)
                {
                    var methods = new List<MethodSpec>();
                    for (var m = 0; m < 1 + random.Next(3); m++)
                    {
                        var method = new MethodSpec
                        {
                            Precondition = random.Next(2) == 0 ? NewConstraint() : null,
                            Invariant = random.Next(5) == 0 ? NewConstraint() : null,
                        };
                        for (var s = 0; s < random.Next(4); s++)
                        {
                            method.Subtasks.Add(random.Next(4) == 0 ? -1 - random.Next(compoundCount) : random.Next(spec._primitives.Count));
                        }

                        methods.Add(method);
                    }

                    spec._compounds.Add(methods);
                }

                foreach (var key in IntKeys)
                {
                    if (random.Next(5) > 0)
                    {
                        spec._state.Add((key, random.Next(4)));
                    }
                }

                foreach (var key in BoolKeys)
                {
                    if (random.Next(5) > 0)
                    {
                        spec._state.Add((key, random.Next(2) == 0));
                    }
                }

                for (var r = 0; r < 1 + random.Next(2); r++)
                {
                    spec._roots.Add(random.Next(5) == 0 ? random.Next(spec._primitives.Count) : -1 - random.Next(compoundCount));
                }

                return spec;
            }

            public HtnGraph.Domain.Domain BuildManaged()
            {
                var builder = new DomainBuilder("Random " + _seed, "random");
                var declared = new HashSet<int>();
                for (var c = 0; c < _compounds.Count; c++)
                {
                    var compound = builder.Compound("C" + c, "c" + c);
                    for (var m = 0; m < _compounds[c].Count; m++)
                    {
                        var spec = _compounds[c][m];
                        var method = compound.Method("M" + m, "c" + c + ".m" + m);
                        if (spec.Precondition != null)
                        {
                            method.Condition(spec.Precondition);
                        }

                        if (spec.Invariant != null)
                        {
                            method.Invariant(spec.Invariant);
                        }

                        foreach (var subtask in spec.Subtasks)
                        {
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
                                if (_primitives[subtask].Precondition != null)
                                {
                                    primitive.Condition(_primitives[subtask].Precondition);
                                }

                                foreach (var effects in _primitives[subtask].Effects)
                                {
                                    primitive.Effect(effects);
                                }
                            }
                        }
                    }
                }

                return builder.Build();
            }

            public NativeDomain BuildNative()
            {
                using var builder = new NativeDomainBuilder("Random " + _seed, "random");
                var declared = new HashSet<int>();
                for (var c = 0; c < _compounds.Count; c++)
                {
                    var compound = builder.Compound("C" + c, "c" + c);
                    for (var m = 0; m < _compounds[c].Count; m++)
                    {
                        var spec = _compounds[c][m];
                        var method = compound.Method("M" + m, "c" + c + ".m" + m);
                        if (spec.Precondition != null)
                        {
                            method.Condition(spec.Precondition);
                        }

                        if (spec.Invariant != null)
                        {
                            method.Invariant(spec.Invariant);
                        }

                        foreach (var subtask in spec.Subtasks)
                        {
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
                                if (_primitives[subtask].Precondition != null)
                                {
                                    primitive.Condition(_primitives[subtask].Precondition);
                                }

                                foreach (var effects in _primitives[subtask].Effects)
                                {
                                    primitive.Effect(effects);
                                }
                            }
                        }
                    }
                }

                return builder.Build();
            }

            public ITask[] Roots(HtnGraph.Domain.Domain domain)
            {
                // A primitive root no method uses is not in the domain; such roots are skipped.
                return _roots
                    .Select(r => r < 0 ? (ITask)domain.GetCompound("c" + (-1 - r)) : domain.TryGetPrimitive("p" + r, out var primitive) ? primitive : null)
                    .Where(task => task != null)
                    .ToArray();
            }

            public WorldState State()
            {
                return TestDomains.State(_state.ToArray());
            }

            public IMethodSelectionStrategy Strategy()
            {
                switch (_strategy)
                {
                    case 0:
                        return new DepthFirstStrategy();
                    case 1:
                        return new ReverseStrategy();
                    case 2:
                        return new RandomStrategy(_seed);
                    default:
                        return new DeclaredHeuristicStrategy(new Dictionary<string, MethodScore>
                        {
                            ["c0.m0"] = MethodScores.Constant(2),
                            ["c0.m1"] = MethodScores.FromKey("i0"),
                            ["c1.m0"] = MethodScores.FromKey("i1"),
                            ["c1.m2"] = MethodScores.Constant(-1),
                        });
                }
            }

            private sealed class Primitive
            {
                public Constraint Precondition { get; set; }

                public List<EffectSet> Effects { get; set; }
            }

            private sealed class MethodSpec
            {
                public Constraint Precondition { get; set; }

                public Constraint Invariant { get; set; }

                public List<int> Subtasks { get; } = new List<int>();
            }
        }
    }
}
