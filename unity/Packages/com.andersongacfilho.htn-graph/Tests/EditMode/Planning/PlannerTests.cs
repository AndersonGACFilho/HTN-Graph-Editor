namespace HtnGraph.Tests.Planning
{
    using System;
    using System.Linq;
    using HtnGraph.Conditions;
    using HtnGraph.Domain;
    using HtnGraph.Effects;
    using HtnGraph.Planning;
    using HtnGraph.World;
    using NUnit.Framework;

    /// <summary>Tests of the planner: search, backtracking, records, roots, limits and errors.</summary>
    public class PlannerTests
    {
        /// <summary>The key-door domain plans five primitives in order.</summary>
        [Test]
        public void Plan_KeyDoorDomain_ReturnsFivePrimitivesInOrder()
        {
            Assert.That(TaskIds(PlanKeyDoor()), Is.EqualTo(new[] { "go_to_key", "pickup_key", "go_to_door", "open_door", "go_to_goal" }));
        }

        /// <summary>Records appear children before parent.</summary>
        [Test]
        public void Plan_KeyDoorDomain_RecordsChildrenBeforeParent()
        {
            var records = PlanKeyDoor().Decompositions.Select(r => r.ToString());

            Assert.That(records, Is.EqualTo(new[]
            {
                "ensure_has_key.acquire_key [0,2) depth 1",
                "ensure_door_open.open_door [2,4) depth 1",
                "escape.prepare_and_exit [0,5) depth 0",
            }));
        }

        /// <summary>The root record spans the whole plan at depth 0.</summary>
        [Test]
        public void Plan_KeyDoorDomain_RootRecordSpansWholePlan()
        {
            Assert.That(PlanKeyDoor().Decompositions.Last().ToString(), Is.EqualTo("escape.prepare_and_exit [0,5) depth 0"));
        }

        /// <summary>The input state is never written.</summary>
        [Test]
        public void Plan_AnyDomain_LeavesInputStateUnchanged()
        {
            var state = TestDomains.KeyDoorState();
            var snapshot = state.Copy();
            Planner(TestDomains.KeyDoor()).Plan(Roots(TestDomains.KeyDoor(), "escape"), state);

            Assert.That(state.ContentEquals(snapshot), Is.True);
        }

        /// <summary>The simulated effects appear in the final state.</summary>
        [Test]
        public void Plan_PrimitiveEffects_AppearInFinalState()
        {
            Assert.That(PlanKeyDoor().FinalState["at_goal"], Is.EqualTo(WorldValue.FromBool(true)));
        }

        /// <summary>A PlanAndExecute effect is visible to the next subtask during planning.</summary>
        [Test]
        public void Plan_PlanAndExecuteEffect_IsAppliedDuringPlanning()
        {
            var arm = TestDomains.Primitive("arm", effects: new EffectSet("Armed", EffectType.PlanAndExecute, new Effect("armed", EffectOperator.Set, true)));
            var fire = TestDomains.Primitive("fire", TestDomains.Is("armed", true));
            var attack = Compound("attack", TestDomains.Method("attack.go", null, arm, fire));

            Assert.That(TaskIds(PlanRoot(attack, new WorldState())), Is.EqualTo(new[] { "arm", "fire" }));
        }

        /// <summary>When the first method fails, the second is chosen.</summary>
        [Test]
        public void Plan_FirstMethodFails_ChoosesSecondMethod()
        {
            Assert.That(PlanRoot(Backtracking(), new WorldState()).Decompositions.Single(r => r.Depth == 0).Method.Id, Is.EqualTo("gather.berries"));
        }

        /// <summary>The failed first method is recorded as failed.</summary>
        [Test]
        public void Plan_SecondMethodSucceedsAfterFirstFails_RecordsFirstAsFailed()
        {
            var record = PlanRoot(Backtracking(), new WorldState()).Decompositions.Single(r => r.Depth == 0);

            Assert.That(record.Failed.Select(m => m.Id), Is.EqualTo(new[] { "gather.water" }));
        }

        /// <summary>A failed branch leaves none of its writes.</summary>
        [Test]
        public void Plan_FailedMethod_RollsBackItsEffects()
        {
            Assert.That(PlanRoot(Backtracking(), new WorldState()).FinalState.ContainsKey("wet"), Is.False);
        }

        /// <summary>An inner method that succeeded leaves no write after its outer method fails.</summary>
        [Test]
        public void Plan_FailedOuterMethod_RollsBackCommittedInnerMethod()
        {
            var mark = TestDomains.Primitive("mark", effects: TestDomains.Set("marked", true));
            var inner = Compound("inner", TestDomains.Method("inner.go", null, mark));
            var blocked = TestDomains.Primitive("blocked", TestDomains.Is("open", true));
            var safe = TestDomains.Primitive("safe");
            var outer = Compound("outer", TestDomains.Method("outer.risky", null, inner, blocked), TestDomains.Method("outer.safe", null, safe));

            Assert.That(PlanRoot(outer, new WorldState()).FinalState.ContainsKey("marked"), Is.False);
        }

        /// <summary>A failed branch leaves none of its tasks.</summary>
        [Test]
        public void Plan_FailedMethod_RemovesItsTasks()
        {
            Assert.That(TaskIds(PlanRoot(Backtracking(), new WorldState())), Is.EqualTo(new[] { "pick_berries" }));
        }

        /// <summary>A failed branch leaves none of its records.</summary>
        [Test]
        public void Plan_FailedMethod_RemovesNestedRecords()
        {
            var records = PlanRoot(Backtracking(), new WorldState()).Decompositions.Select(r => r.Method.Id);

            Assert.That(records, Is.EqualTo(new[] { "gather.berries" }));
        }

        /// <summary>Candidates follow the strategy's order.</summary>
        [Test]
        public void Plan_CandidatesFollowStrategyOrder()
        {
            var compound = TestDomains.CompoundWithMethods(3);
            var result = new Planner(Domain(compound), new ReverseStrategy()).Plan(new ITask[] { compound }, new WorldState());

            Assert.That(result.Decompositions.Single().Candidates.Select(m => m.Id), Is.EqualTo(new[] { "pick.m2", "pick.m1", "pick.m0" }));
        }

        /// <summary>A method without subtasks keeps an empty-span record.</summary>
        [Test]
        public void Plan_EmptyMethod_KeepsEmptySpanRecord()
        {
            var done = Compound("done", TestDomains.Method("done.nothing", null));

            Assert.That(PlanRoot(done, new WorldState()).Decompositions.Single().IsEmpty, Is.True);
        }

        /// <summary>An infeasible method is never offered to the strategy.</summary>
        [Test]
        public void Plan_InfeasibleMethod_IsNotOffered()
        {
            var compound = Compound(
                "pick",
                TestDomains.Method("pick.blocked", TestDomains.Is("open", true), TestDomains.Primitive("a")),
                TestDomains.Method("pick.free", null, TestDomains.Primitive("b")));
            var strategy = new RecordingStrategy();
            new Planner(Domain(compound), strategy).Plan(new ITask[] { compound }, new WorldState());

            Assert.That(strategy.Calls.Single().Feasible, Is.EqualTo(new[] { "pick.free" }));
        }

        /// <summary>A method whose invariant fails is not feasible.</summary>
        [Test]
        public void Plan_InvariantFails_MethodIsNotFeasible()
        {
            var guarded = new Method("pick.guarded", "Guarded", new Constraint[0], new ITask[] { TestDomains.Primitive("a") }, new[] { TestDomains.Is("safe", true) });
            var compound = Compound("pick", guarded, TestDomains.Method("pick.free", null, TestDomains.Primitive("b")));
            var strategy = new RecordingStrategy();
            new Planner(Domain(compound), strategy).Plan(new ITask[] { compound }, TestDomains.State(("safe", false)));

            Assert.That(strategy.Calls.Single().Feasible, Is.EqualTo(new[] { "pick.free" }));
        }

        /// <summary>A precondition on an absent key makes the method infeasible.</summary>
        [Test]
        public void Plan_MissingKey_FailsCondition()
        {
            var compound = Compound("pick", TestDomains.Method("pick.blocked", TestDomains.Is("absent", true), TestDomains.Primitive("a")));

            Assert.That(PlanRoot(compound, new WorldState()).HasPlan, Is.False);
        }

        /// <summary>The strategy sees depth 1 for a nested compound.</summary>
        [Test]
        public void Plan_StrategyReceivesDepth()
        {
            var inner = Compound("inner", TestDomains.Method("inner.go", null, TestDomains.Primitive("a")));
            var outer = Compound("outer", TestDomains.Method("outer.go", null, inner));
            var strategy = new RecordingStrategy();
            new Planner(Domain(outer), strategy).Plan(new ITask[] { outer }, new WorldState());

            Assert.That(strategy.Calls.Single(c => c.TaskId == "inner").Depth, Is.EqualTo(1));
        }

        /// <summary>The strategy is called once with an empty list when nothing is feasible.</summary>
        [Test]
        public void Plan_StrategyCalledWithNoFeasibleMethods_ReceivesEmptyList()
        {
            var compound = Compound("pick", TestDomains.Method("pick.blocked", TestDomains.Is("open", true), TestDomains.Primitive("a")));
            var strategy = new RecordingStrategy();
            new Planner(Domain(compound), strategy).Plan(new ITask[] { compound }, new WorldState());

            Assert.That(strategy.Calls.Single().Feasible, Is.Empty);
        }

        /// <summary>A failing second root keeps the first root's prefix.</summary>
        [Test]
        public void Plan_SecondRootFails_ReturnsFirstRootPrefix()
        {
            Assert.That(TaskIds(PlanThreeRoots(new RecordingStrategy())), Is.EqualTo(new[] { "a" }));
        }

        /// <summary>The failing root and the later ones are reported as unplanned.</summary>
        [Test]
        public void Plan_SecondRootFails_ReportsItAndLaterRootsAsUnplanned()
        {
            Assert.That(PlanThreeRoots(new RecordingStrategy()).UnplannedRoots.Select(r => r.Id), Is.EqualTo(new[] { "r2", "r3" }));
        }

        /// <summary>The roots after a failing one are not attempted.</summary>
        [Test]
        public void Plan_SecondRootFails_DoesNotAttemptThirdRoot()
        {
            var strategy = new RecordingStrategy();
            PlanThreeRoots(strategy);

            Assert.That(strategy.Calls.Select(c => c.TaskId), Is.EqualTo(new[] { "r1", "r2" }));
        }

        /// <summary>Roots that all plan to empty methods give no plan.</summary>
        [Test]
        public void Plan_AllRootsEmptyMethods_HasPlanIsFalse()
        {
            var done = Compound("done", TestDomains.Method("done.nothing", null));

            Assert.That(PlanRoot(done, new WorldState()).HasPlan, Is.False);
        }

        /// <summary>No roots give no plan.</summary>
        [Test]
        public void Plan_EmptyRootList_HasPlanIsFalse()
        {
            Assert.That(Planner(TestDomains.KeyDoor()).Plan(new ITask[0], new WorldState()).HasPlan, Is.False);
        }

        /// <summary>A primitive root becomes the only task.</summary>
        [Test]
        public void Plan_PrimitiveRoot_IsPlanned()
        {
            var step = TestDomains.Primitive("step");

            Assert.That(TaskIds(Planner(TestDomains.Loop()).Plan(new ITask[] { step }, new WorldState())), Is.EqualTo(new[] { "step" }));
        }

        /// <summary>A recursive loop with MaxDepth 8 gives no plan.</summary>
        [Test]
        public void Plan_RecursiveLoopWithMaxDepthEight_ReturnsNoPlan()
        {
            var domain = TestDomains.Loop();

            Assert.That(new Planner(domain, new DepthFirstStrategy(), new PlannerOptions(8)).Plan(Roots(domain, "loop"), new WorldState()).HasPlan, Is.False);
        }

        /// <summary>The depth limit at 1024 does not overflow the stack.</summary>
        [Test]
        public void Plan_RecursiveLoopAtMaxSupportedDepth_DoesNotOverflowStack()
        {
            var domain = TestDomains.Loop();
            var planner = new Planner(domain, new DepthFirstStrategy(), new PlannerOptions(PlannerOptions.MaxSupportedDepth));

            Assert.That(planner.Plan(Roots(domain, "loop"), new WorldState()).HasPlan, Is.False);
        }

        /// <summary>A counter loop of five levels plans five steps.</summary>
        [Test]
        public void Plan_RecursionWithStopCondition_PlansEveryLevel()
        {
            var domain = TestDomains.CounterLoop();
            var result = Planner(domain).Plan(Roots(domain, "count"), TestDomains.State(("counter", 0)));

            Assert.That(result.Tasks.Count, Is.EqualTo(5));
        }

        /// <summary>Dropping a method is not a permutation.</summary>
        [Test]
        public void Plan_StrategyDropsMethod_ThrowsMethodOrderingException()
        {
            var compound = TestDomains.CompoundWithMethods(2);

            Assert.Throws<MethodOrderingException>(() => new Planner(Domain(compound), new DropFirstStrategy()).Plan(new ITask[] { compound }, new WorldState()));
        }

        /// <summary>Duplicating a method is not a permutation.</summary>
        [Test]
        public void Plan_StrategyDuplicatesMethod_ThrowsMethodOrderingException()
        {
            var compound = TestDomains.CompoundWithMethods(2);

            Assert.Throws<MethodOrderingException>(() => new Planner(Domain(compound), new DuplicateFirstStrategy()).Plan(new ITask[] { compound }, new WorldState()));
        }

        /// <summary>A root of an unsupported task type fails.</summary>
        [Test]
        public void Plan_UnknownTaskType_ThrowsUnknownTaskTypeException()
        {
            Assert.Throws<UnknownTaskTypeException>(() => Planner(TestDomains.Loop()).Plan(new ITask[] { new ForeignTask() }, new WorldState()));
        }

        /// <summary>An effect error propagates.</summary>
        [Test]
        public void Plan_EffectThrows_PropagatesException()
        {
            Assert.Throws<WorldValueException>(() => PlanRoot(FlipNumber(), TestDomains.State(("count", 1))));
        }

        /// <summary>The input state is unchanged after an effect error.</summary>
        [Test]
        public void Plan_EffectThrows_LeavesInputStateUnchanged()
        {
            var state = TestDomains.State(("count", 1));
            try
            {
                PlanRoot(FlipNumber(), state);
            }
            catch (WorldValueException)
            {
            }

            Assert.That(state.ToString(), Is.EqualTo("WorldState(count: 1)"));
        }

        /// <summary>Calling Plan from inside a strategy on the same planner fails.</summary>
        [Test]
        public void Plan_ReentrantCall_ThrowsInvalidOperationException()
        {
            var compound = TestDomains.CompoundWithMethods(1);
            var strategy = new RecordingStrategy();
            var planner = new Planner(Domain(compound), strategy);
            strategy.OnCall = () => planner.Plan(new ITask[] { compound }, new WorldState());

            Assert.That(
                () => planner.Plan(new ITask[] { compound }, new WorldState()),
                Throws.InvalidOperationException.With.Message.EqualTo("Planner.Plan is not reentrant."));
        }

        /// <summary>The same inputs give equal results.</summary>
        [Test]
        public void Plan_SameInputsTwice_ReturnsEqualResults()
        {
            var domain = TestDomains.KeyDoor();
            var planner = Planner(domain);
            var first = planner.Plan(Roots(domain, "escape"), TestDomains.KeyDoorState());
            var second = planner.Plan(Roots(domain, "escape"), TestDomains.KeyDoorState());

            Assert.That(second.Decompositions, Is.EqualTo(first.Decompositions));
        }

        private static PlanningResult PlanKeyDoor()
        {
            var domain = TestDomains.KeyDoor();
            return Planner(domain).Plan(Roots(domain, "escape"), TestDomains.KeyDoorState());
        }

        private static PlanningResult PlanRoot(CompoundTask root, WorldState state)
        {
            return Planner(Domain(root)).Plan(new ITask[] { root }, state);
        }

        private static PlanningResult PlanThreeRoots(RecordingStrategy strategy)
        {
            var r1 = Compound("r1", TestDomains.Method("r1.go", null, TestDomains.Primitive("a")));
            var r2 = Compound("r2", TestDomains.Method("r2.go", TestDomains.Is("open", true), TestDomains.Primitive("b")));
            var r3 = Compound("r3", TestDomains.Method("r3.go", null, TestDomains.Primitive("c")));
            return new Planner(Domain(r1, r2, r3), strategy).Plan(new ITask[] { r1, r2, r3 }, new WorldState());
        }

        private static CompoundTask Backtracking()
        {
            var fetchWater = TestDomains.Primitive("fetch_water", effects: TestDomains.Set("wet", true));
            var drink = TestDomains.Primitive("boil", TestDomains.Is("has_pot", true));
            var pickBerries = TestDomains.Primitive("pick_berries");
            var water = new CompoundTask("water", "Water");
            water.AddMethod(TestDomains.Method("water.fetch", null, fetchWater, drink));
            return Compound("gather", TestDomains.Method("gather.water", null, water), TestDomains.Method("gather.berries", null, pickBerries));
        }

        private static CompoundTask FlipNumber()
        {
            var flip = TestDomains.Primitive("flip", effects: new EffectSet("Flip", EffectType.PlanOnly, new Effect("count", EffectOperator.Not)));
            return Compound("flip_all", TestDomains.Method("flip_all.go", null, flip));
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

        private static Planner Planner(HtnGraph.Domain.Domain domain)
        {
            return new Planner(domain, new DepthFirstStrategy());
        }

        private static ITask[] Roots(HtnGraph.Domain.Domain domain, params string[] ids)
        {
            return ids.Select(id => (ITask)domain.GetCompound(id)).ToArray();
        }

        private static string[] TaskIds(PlanningResult result)
        {
            return result.Tasks.Select(t => t.Id).ToArray();
        }

        private sealed class ForeignTask : ITask
        {
            public string Id => "foreign";

            public string Name => "Foreign";
        }
    }
}
