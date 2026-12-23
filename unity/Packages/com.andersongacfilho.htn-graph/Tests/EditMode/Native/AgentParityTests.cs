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
    using HtnGraph.Tests.Execution;
    using HtnGraph.Tests.Planning;
    using HtnGraph.Tests.Support;
    using HtnGraph.World;
    using NUnit.Framework;

    /// <summary>
    /// Parity of the native agent with the C# core's agent (immediate full replanning) while both exist (#68):
    /// the worked examples of #22 to #25, every scenario of the C# agent, shared fact, planning queue and
    /// authority tests, failures of every callback, and seeded random tick scripts (random domains, action
    /// outcomes, world changes, authority flips, shared facts, queue budgets with fake clocks, two worlds) run once
    /// on <see cref="HtnAgent"/> and once on <see cref="NativeCoreAgent"/>, and both give the same text
    /// (<see cref="AgentParity"/>): tick results, plan changes, stops, snapshots, planner events, action calls,
    /// log lines, queue frames, exceptions and final states.
    /// </summary>
    public class AgentParityTests
    {
        private const int RandomSeeds = 40;

        /// <summary>A script gives the same text on both agents.</summary>
        /// <param name="script">The script.</param>
        [TestCaseSource(nameof(TickCases))]
        [TestCaseSource(nameof(StopCases))]
        [TestCaseSource(nameof(ControlCases))]
        [TestCaseSource(nameof(FactCases))]
        [TestCaseSource(nameof(QueueCases))]
        [TestCaseSource(nameof(AuthorityCases))]
        [TestCaseSource(nameof(FailureCases))]
        [TestCaseSource(nameof(RandomCases))]
        public void Script_NativeAgent_MatchesTheCSharpAgent(Action<AgentParity> script)
        {
            var managed = AgentParity.Run(false, script);
            var native = AgentParity.Run(true, script);

            Assert.That(native, Is.EqualTo(managed));
        }

        /// <summary>A planner owned by one native agent is refused by another, with the C# agent's message.</summary>
        [Test]
        public void Constructor_SharedPlanner_ThrowsInvalidOperationException()
        {
            var patrol = AgentTestKit.Patrol();
            var domain = new HtnGraph.Domain.Domain("test", "Test", new[] { patrol });
            using var planner = new NativeCorePlanner(domain, new DepthFirstStrategy());
            var registry = Registry(domain);
            using var first = new NativeCoreAgent(planner, registry, new AgentContext("guard", new WorldState(), new Random(1)), new ITask[] { patrol });

            Assert.That(
                () => new NativeCoreAgent(planner, registry, new AgentContext("other", new WorldState(), new Random(1)), new ITask[] { patrol }),
                Throws.InvalidOperationException.With.Message.EqualTo("Planner is already owned by agent 'guard'."));
        }

        /// <summary>Null arguments throw ArgumentNullException with the C# parameter names.</summary>
        [Test]
        public void Constructor_NullArguments_ThrowArgumentNullException()
        {
            var patrol = AgentTestKit.Patrol();
            var domain = new HtnGraph.Domain.Domain("test", "Test", new[] { patrol });
            using var planner = new NativeCorePlanner(domain, new DepthFirstStrategy());
            var context = new AgentContext("guard", new WorldState(), new Random(1));
            var names = new List<string>();
            foreach (var make in new Action[]
            {
                () => new NativeCoreAgent(null, Registry(domain), context, new ITask[] { patrol }),
                () => new NativeCoreAgent(planner, null, context, new ITask[] { patrol }),
                () => new NativeCoreAgent(planner, Registry(domain), null, new ITask[] { patrol }),
                () => new NativeCoreAgent(planner, Registry(domain), context, null),
                () => new NativeCoreAgent(planner, Registry(domain), context, new ITask[] { null }),
            })
            {
                try
                {
                    make();
                }
                catch (ArgumentNullException exception)
                {
                    names.Add(exception.ParamName);
                }
            }

            Assert.That(names, Is.EqualTo(new[] { "planner", "actions", "context", "rootTasks", "rootTasks" }));
        }

        /// <summary>The native options refuse a stall limit below 1 as the C# options do.</summary>
        [Test]
        public void Options_ZeroStallLimit_ThrowsArgumentOutOfRangeException()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => new NativeAgentOptions(stallLimit: 0));
        }

        /// <summary>The native queue refuses the arguments the C# queue refuses.</summary>
        [Test]
        public void Queue_InvalidBudgets_ThrowArgumentOutOfRangeException()
        {
            var thrown = new List<string>();
            foreach (var make in new Func<NativePlanningQueue>[] { () => new NativePlanningQueue(0), () => new NativePlanningQueue(1, -1), () => new NativePlanningQueue(1, double.NaN) })
            {
                try
                {
                    make().Dispose();
                }
                catch (ArgumentOutOfRangeException exception)
                {
                    thrown.Add(exception.ParamName);
                }
            }

            Assert.That(thrown, Is.EqualTo(new[] { "maxPlansPerFrame", "maxMillisecondsPerFrame", "maxMillisecondsPerFrame" }));
        }

        /// <summary>A planner used by a live native agent refuses to dispose (the agent refers to it).</summary>
        [Test]
        public void PlannerDispose_AgentAlive_ThrowsInvalidOperationException()
        {
            var patrol = AgentTestKit.Patrol();
            var domain = new HtnGraph.Domain.Domain("test", "Test", new[] { patrol });
            var planner = new NativeCorePlanner(domain, new DepthFirstStrategy());
            var agent = new NativeCoreAgent(planner, Registry(domain), new AgentContext("guard", new WorldState(), new Random(1)), new ITask[] { patrol });
            try
            {
                Assert.That(() => planner.Dispose(), Throws.InvalidOperationException);
            }
            finally
            {
                agent.Dispose();
                planner.Dispose();
            }
        }

        private static ActionRegistry Registry(HtnGraph.Domain.Domain domain)
        {
            var registry = new ActionRegistry();
            foreach (var id in domain.Primitives.Select(p => p.ActionId).Distinct())
            {
                registry.RegisterDelegate(id, _ => TaskStatus.Success);
            }

            return registry;
        }

        // #22: HtnAgentTickTests, and the worked example (conformance case 3) with the #25 log lines.
        private static IEnumerable<TestCaseData> TickCases()
        {
            yield return Case("Tick_FirstTick", p => p.Tick(p.Agent(Kit(AgentTestKit.Patrol))));
            yield return Case("Tick_Running_KeepsSameTaskNextTick", p => p.Tick(p.Agent(Kit(AgentTestKit.Patrol, Script("walk", TaskStatus.Running))), 2));
            yield return Case("Tick_Running_CallsOnStartOnce", p => p.Tick(p.Agent(Kit(AgentTestKit.Patrol, Script("walk", TaskStatus.Running, TaskStatus.Running))), 3));
            yield return Case("Tick_Success_AdvancesCursor", p => p.Tick(p.Agent(Kit(AgentTestKit.Patrol)), 2));
            yield return Case("Tick_SuccessWithPlanAndExecuteEffect_WritesBlackboard", p => p.Tick(p.Agent(Kit(() => Fetch(EffectType.PlanAndExecute))), 2));
            yield return Case("Tick_SuccessWithPlanOnlyEffect_LeavesBlackboard", p => p.Tick(p.Agent(Kit(() => Fetch(EffectType.PlanOnly))), 2));
            yield return Case("Tick_Failure_EmptiesRemainingPlan", p => p.Tick(p.Agent(Kit(AgentTestKit.Patrol, Script("walk", TaskStatus.Failure))), 3));
            yield return Case("Tick_PlanCompleted_ReplansFromRoots", p => p.Tick(p.Agent(Kit(AgentTestKit.Patrol)), 5));
            yield return Case("Tick_BlackboardChanged_Validates", p =>
            {
                var a = p.Agent(Kit(AgentTestKit.Patrol, Script("walk", TaskStatus.Running, TaskStatus.Running)));
                p.Tick(a);
                p.Set(a, "noise", 1);
                p.Tick(a, 2);
            });
            yield return Case("Tick_ValidateEveryTickOption_ValidatesWithoutChange", p =>
            {
                var spec = Kit(AgentTestKit.Patrol, Script("walk", TaskStatus.Running, TaskStatus.Running, TaskStatus.Running));
                spec.ValidateOnlyWhenChanged = false;
                p.Tick(p.Agent(spec), 4);
            });
            yield return Case("Tick_InfeasibleTask_ReplansSameTick", p =>
            {
                var a = p.Agent(Kit(AgentTestKit.Enter, Script("walk", TaskStatus.Running), ("door_locked", false)));
                p.Tick(a);
                p.Set(a, "door_locked", true);
                p.Tick(a, 3);
            });
            yield return Case("Tick_UnjustifiedMethod_WorkedExample", p =>
            {
                var spec = Kit(AgentTestKit.ReachExit, Script("take_detour", TaskStatus.Running), ("route_is_dangerous", true));
                spec.Id = "robot_1";
                var a = p.Agent(spec);
                p.Tick(a);
                p.Set(a, "route_is_dangerous", false);
                p.Tick(a, 2);
            });
            yield return Case("Tick_ViolationBeforeStart_DoesNotCallOnAbort", p =>
            {
                var a = p.Agent(Kit(AgentTestKit.Enter, null, ("door_locked", false)));
                p.Tick(a);
                p.Set(a, "door_locked", true);
                p.Tick(a, 2);
            });
            yield return Case("Tick_TwoAgentsSameSeed_ProduceSameResults", p =>
            {
                var spec = Kit(Wander);
                spec.Strategy = () => new RandomStrategy(7);
                p.Tick(p.Agent(spec), 12);
            });
            yield return Case("Tick_WatchAlarm_UnjustifiedAndInfeasible", p =>
            {
                var a = p.Agent(Kit(AgentTestKit.Watch, Script("idle", TaskStatus.Running, TaskStatus.Running, TaskStatus.Running), ("alarm_raised", false)));
                p.Tick(a, 2);
                p.Set(a, "alarm_raised", true);
                p.Tick(a, 2);
                p.Set(a, "alarm_raised", false);
                p.Tick(a, 2);
            });
            yield return Case("Tick_UnknownKeyWrite_CountsAsChange", p =>
            {
                var spec = Kit(AgentTestKit.Patrol, Script("walk", TaskStatus.Running, TaskStatus.Running, TaskStatus.Running));
                spec.ValidateOnlyWhenChanged = true;
                var a = p.Agent(spec);
                p.Tick(a);
                p.Set(a, "unknown_key", 1);
                p.Tick(a);
                p.Set(a, "unknown_key", 1);
                p.Tick(a, 2);
            });
            yield return Case("Tick_ActionWritesBlackboard_ObservedNextTick", p =>
            {
                var spec = Kit(AgentTestKit.Watch, Script("idle", TaskStatus.Running, TaskStatus.Running), ("alarm_raised", false));
                spec.Hook = (phase, action, context) =>
                {
                    if (phase == "Tick" && context.TickIndex == 2)
                    {
                        context.Blackboard.Set("alarm_raised", true);
                        context.Blackboard.Set("seen_by", "idle");
                    }
                };
                p.Tick(p.Agent(spec), 4);
            });
            yield return Case("Tick_TickedHandlerWritesBlackboard_ObservedNextTick", p =>
            {
                var spec = Kit(AgentTestKit.Patrol, Script("walk", TaskStatus.Running, TaskStatus.Running));
                spec.WriteOnTicked = "last_tick";
                p.Tick(p.Agent(spec), 4);
            });
            yield return Case("Tick_NoSubscribers_SameResults", p =>
            {
                var spec = Kit(AgentTestKit.ReachExit, Script("take_detour", TaskStatus.Running), ("route_is_dangerous", true));
                spec.Subscribe = false;
                spec.SubscribePlanner = false;
                spec.Logging = false;
                var a = p.Agent(spec);
                p.Tick(a);
                p.Set(a, "route_is_dangerous", false);
                p.Tick(a, 2);
            });
            yield return Case("Tick_StringValues_SyncBothWays", p =>
            {
                var spec = Kit(Mood, null, ("mood", "calm"));
                spec.Hook = (phase, action, context) =>
                {
                    if (phase == "OnEnd:Success")
                    {
                        context.Blackboard.Set("note", "after " + action);
                    }
                };
                var a = p.Agent(spec);
                p.Tick(a, 2);
                p.Set(a, "mood", "angry");
                p.Tick(a, 3);
            });
        }

        // #22: HtnAgentStopTests.
        private static IEnumerable<TestCaseData> StopCases()
        {
            yield return Case("Tick_GoalHolds_StopsWithGoalReached", p => p.Tick(p.Agent(Goal(Kit(AgentTestKit.Patrol, null, ("at_goal", true)))), 2));
            yield return Case("Tick_GoalHoldsWhileRunning_AbortsAction", p =>
            {
                var a = p.Agent(Goal(Kit(AgentTestKit.Patrol, Script("walk", TaskStatus.Running))));
                p.Tick(a);
                p.Set(a, "at_goal", true);
                p.Tick(a, 2);
            });
            yield return Case("Tick_PlannerReturnsNoTask_StopsWithNoPlan", p => p.Tick(p.Agent(Kit(AgentTestKit.Impossible)), 3));
            yield return Case("Tick_AllRootsEmptyMethods_StopsWithNoPlan", p => p.Tick(p.Agent(Kit(() => AgentTestKit.Sequence("idle"))), 2));
            yield return Case("Tick_FiveConsecutiveFailures_StopsWithStalled", p =>
                p.Tick(p.Agent(Kit(AgentTestKit.Patrol, Script("walk", Enumerable.Repeat(TaskStatus.Failure, 5).ToArray()))), 7));
            yield return Case("Tick_FailureThenSuccess_ResetsStallCounter", p =>
            {
                var spec = Kit(AgentTestKit.Patrol, new Dictionary<string, TaskStatus[]>
                {
                    ["test.walk"] = new[] { TaskStatus.Failure, TaskStatus.Failure, TaskStatus.Success, TaskStatus.Failure, TaskStatus.Failure },
                    ["test.look"] = new[] { TaskStatus.Failure },
                });
                spec.StallLimit = 3;
                p.Tick(p.Agent(spec), 8);
            });
            yield return Case("Resume_AfterNoPlan_ReplansNextTick", p =>
            {
                var a = p.Agent(Kit(AgentTestKit.Impossible));
                p.Tick(a);
                p.Set(a, "never", true);
                p.Resume(a);
                p.Tick(a, 2);
            });
            yield return Case("RequestReplan_AfterGoalReached_ClearsStop", p =>
            {
                var a = p.Agent(Goal(Kit(AgentTestKit.Patrol, null, ("at_goal", true))));
                p.Tick(a);
                p.RequestReplan(a);
                p.Describe(a);
                p.Tick(a);
                p.Set(a, "at_goal", false);
                p.Resume(a);
                p.Tick(a, 2);
            });
            yield return Case("Tick_StalledThenResumed_MessageCounts", p =>
            {
                var spec = Kit(AgentTestKit.Patrol, Script("walk", Enumerable.Repeat(TaskStatus.Failure, 4).ToArray()));
                spec.StallLimit = 2;
                var a = p.Agent(spec);
                p.Tick(a, 3);
                p.Resume(a);
                p.Tick(a, 3);
            });
            yield return Case("Tick_FreeLogicGoal_EvaluatedOnTheCSharpBlackboard", p =>
            {
                var spec = Kit(AgentTestKit.Patrol);
                spec.Goal = Constraint.Custom("custom goal", state => state.TryGetValue("outside_key", out var v) && v.AsInt() > 1);
                var a = p.Agent(spec);
                p.Tick(a, 2);
                p.Set(a, "outside_key", 2);
                p.Tick(a, 2);
            });
        }

        // #22: HtnAgentControlTests.
        private static IEnumerable<TestCaseData> ControlCases()
        {
            yield return Case("SetRootTasks_NextTick_PlansNewRoots", p =>
            {
                var a = p.Agent(Kit(PatrolAndGuard, null, roots: new[] { "patrol", "guard" }));
                p.Tick(a);
                p.SetRootTasks(a, "guard");
                p.Tick(a, 2);
            });
            yield return Case("SetRootTasks_WhileRunning_AbortsOnNextTick", p =>
            {
                var a = p.Agent(Kit(PatrolAndGuard, Script("walk", TaskStatus.Running), roots: new[] { "patrol", "guard" }));
                p.Tick(a);
                p.SetRootTasks(a, "guard");
                p.Describe(a);
                p.Tick(a, 2);
            });
            yield return Case("SetRootTasks_TriggerIsRootTasksChanged", p =>
            {
                var a = p.Agent(Kit(AgentTestKit.Patrol));
                p.Tick(a);
                p.SetRootTasks(a, "patrol");
                p.Tick(a);
            });
            yield return Case("SetRootTasks_CallerMutatesList_RootsUnchanged", p =>
            {
                var a = p.Agent(Kit(AgentTestKit.Patrol));
                var roots = new List<ITask> { p.DomainOf(a).GetCompound("patrol") };
                p.SetRootTasks(a, roots);
                roots.Clear();
                p.Tick(a);
            });
            yield return Case("SetRootTasks_NullAndUnregistered_Throw", p =>
            {
                var spec = Kit(PatrolAndGuard, roots: new[] { "patrol" });
                spec.ActionIds = d => new[] { "test.walk", "test.look" };
                var a = p.Agent(spec);
                p.SetRootTasks(a, (IReadOnlyList<ITask>)null);
                p.SetRootTasks(a, new ITask[] { null });
                p.SetRootTasks(a, "guard");
                p.Tick(a);
            });
            yield return Case("RequestReplan_TriggerIsRequested", p =>
            {
                var a = p.Agent(Kit(AgentTestKit.Patrol));
                p.Tick(a);
                p.RequestReplan(a);
                p.Tick(a);
            });
            yield return Case("PlanChanged_Violation_CarriesCutPlanCursor", p =>
            {
                var a = p.Agent(Kit(AgentTestKit.ReachExit, Script("take_detour", TaskStatus.Running), ("route_is_dangerous", true)));
                p.Tick(a);
                p.Set(a, "route_is_dangerous", false);
                p.Tick(a);
            });
            yield return Case("PlanChanged_ActionFailed_PreviousPlanCursorAtFailedTask", p => p.Tick(p.Agent(Kit(AgentTestKit.Patrol, Script("look", TaskStatus.Failure))), 3));
            yield return Case("PlanChanged_NoPlan_NewPlanIsEmpty", p => p.Tick(p.Agent(Kit(AgentTestKit.Impossible))));
            yield return Case("PlanChanged_UnplannedRoot_ReportsRoots", p => p.Tick(p.Agent(Kit(PatrolAndImpossible, roots: new[] { "patrol", "impossible" })), 3));
            yield return Case("Constructor_UnregisteredAction_ThrowsInvalidOperationException", p =>
            {
                var spec = Kit(AgentTestKit.Patrol);
                spec.ActionIds = d => new[] { "test.walk" };
                p.Agent(spec);
            });
            yield return Case("Dispose_WhileRunning_CallsOnAbort", p =>
            {
                var a = p.Agent(Kit(AgentTestKit.Patrol, Script("walk", TaskStatus.Running)));
                p.Tick(a);
                p.DisposeAgent(a);
                p.DisposeAgent(a);
            });
            yield return Case("Tick_AfterDispose_ThrowsObjectDisposedException", p =>
            {
                var a = p.Agent(Kit(AgentTestKit.Patrol));
                p.DisposeAgent(a);
                p.Tick(a);
                p.RequestReplan(a);
                p.Resume(a);
                p.SetRootTasks(a, "patrol");
                p.ListenTo(a, p.Channel());
            });
            yield return Case("Tick_ActionThrows_PropagatesException", p =>
            {
                var a = p.Agent(Kit(AgentTestKit.Patrol, Script("walk", (TaskStatus)(-1))));
                p.Tick(a, 3);
            });
        }

        // #23: SharedFactChannelTests, on keys the native domain does not know and on keys it knows.
        private static IEnumerable<TestCaseData> FactCases()
        {
            foreach (var known in new[] { false, true })
            {
                var suffix = known ? "_KnownKey" : "_UnknownKey";
                Func<AgentSpec> watcher = known
                    ? () => Kit(AgentTestKit.Watch, Script("idle", Enumerable.Repeat(TaskStatus.Running, 8).ToArray()), ("alarm_raised", false))
                    : (Func<AgentSpec>)(() => Kit(AgentTestKit.Patrol, Script("walk", Enumerable.Repeat(TaskStatus.Running, 8).ToArray())));
                yield return Case("Raise_ListeningAgent_WritesBlackboard" + suffix, p =>
                {
                    var c = p.Channel();
                    var a = p.Agent(watcher());
                    p.ListenTo(a, c);
                    p.Raise(c, "alarm_raised", true);
                    p.Tick(a, 2);
                });
                yield return Case("Raise_KeyNotAccepted_DoesNotWrite" + suffix, p =>
                {
                    var c = p.Channel();
                    var a = p.Agent(watcher());
                    p.ListenTo(a, c, "door_open");
                    p.Raise(c, "alarm_raised", true);
                    p.Raise(c, "door_open", true);
                });
                yield return Case("Raise_SameValueAlreadyPresent_DoesNotChangeVersion" + suffix, p =>
                {
                    var c = p.Channel();
                    var a = p.Agent(watcher());
                    p.Set(a, "alarm_raised", true);
                    p.ListenTo(a, c);
                    p.Raise(c, "alarm_raised", true);
                    p.Raise(c, "alarm_raised", 1);
                    p.Raise(c, "alarm_raised", 1.0);
                });
                yield return Case("Raise_NextTick_TriggersValidation" + suffix, p =>
                {
                    var c = p.Channel();
                    var a = p.Agent(watcher());
                    p.ListenTo(a, c);
                    p.Tick(a);
                    p.Raise(c, "alarm_raised", true);
                    p.Tick(a, 2);
                });
                yield return Case("Raise_NoTick_DoesNotPlan" + suffix, p =>
                {
                    var c = p.Channel();
                    var a = p.Agent(watcher());
                    p.ListenTo(a, c);
                    p.Raise(c, "alarm_raised", true);
                });
                yield return Case("ListenTo_DisposeHandle_StopsWriting" + suffix, p =>
                {
                    var c = p.Channel();
                    var a = p.Agent(watcher());
                    p.StopListening(p.ListenTo(a, c));
                    p.Raise(c, "alarm_raised", true);
                });
                yield return Case("Dispose_Agent_StopsWriting" + suffix, p =>
                {
                    var c = p.Channel();
                    var a = p.Agent(watcher());
                    p.ListenTo(a, c);
                    p.DisposeAgent(a);
                    p.Raise(c, "alarm_raised", true);
                });
                yield return Case("Raise_OtherChannel_DoesNotReachAgent" + suffix, p =>
                {
                    var other = p.Channel();
                    var a = p.Agent(watcher());
                    p.ListenTo(a, p.Channel());
                    p.Raise(other, "alarm_raised", true);
                });
                yield return Case("ListenTo_TwoChannels_ReceivesBoth" + suffix, p =>
                {
                    var first = p.Channel();
                    var second = p.Channel();
                    var a = p.Agent(watcher());
                    p.ListenTo(a, first);
                    p.ListenTo(a, second);
                    p.Raise(first, "alarm_raised", true);
                    p.Raise(second, "door_open", true);
                    p.Tick(a);
                });
                yield return Case("Raise_HandlerBetweenListeners_SeesEarlierWrites" + suffix, p =>
                {
                    var c = p.Channel(false);
                    var first = p.Agent(watcher());
                    var spec = watcher();
                    spec.Id = "second";
                    var second = p.Agent(spec);
                    p.ListenTo(first, c);
                    p.ObserveFacts(c);
                    p.ListenTo(second, c);
                    p.Raise(c, "alarm_raised", true);
                    p.Raise(c, "outside", "text");
                });
            }

            yield return Case("ListenTo_NullChannel_ThrowsArgumentNullException", p => p.ListenTo(p.Agent(Kit(AgentTestKit.Patrol)), -1));
            yield return Case("Raise_BlankKey_ThrowsArgumentException", p =>
            {
                var c = p.Channel();
                p.Raise(c, " ", true);
                p.Raise(c, null, true);
            });
            yield return Case("Raise_WithoutAuthority_SharedFactStillWritten", p =>
            {
                var c = p.Channel();
                var spec = Kit(AgentTestKit.Watch, null, ("alarm_raised", false));
                spec.SwitchableAuthority = true;
                var a = p.Agent(spec);
                p.Authority(a, false);
                p.ListenTo(a, c);
                p.Tick(a);
                p.Raise(c, "alarm_raised", true);
                p.Raise(c, "outside", "text");
                p.Authority(a, true);
                p.Tick(a, 2);
            });
        }

        // #23: PlanningQueueTests, and the worked example (30 agents, budget 4).
        private static IEnumerable<TestCaseData> QueueCases()
        {
            yield return Case("Tick_ReplanNeeded_ReturnsWaitingForPlanning", p => p.Tick(Queued(p, p.Queue())));
            yield return Case("Tick_ReplanNeeded_AbortsRunningAction", p =>
            {
                var q = p.Queue();
                var a = Queued(p, q, Script("walk", TaskStatus.Running));
                p.Tick(a);
                p.ProcessFrame(q);
                p.Tick(a);
                p.RequestReplan(a);
                p.Tick(a, 2);
                p.ProcessFrame(q);
                p.Tick(a);
            });
            yield return Case("Tick_ReplanNeeded_EnqueuesOnce", p =>
            {
                var q = p.Queue();
                var a = Queued(p, q);
                p.Tick(a, 3);
                p.ProcessFrame(q);
            });
            yield return Case("ProcessFrame_SixAgentsBudgetFour_DefersTwo", p =>
            {
                var q = p.Queue(4);
                var agents = Enumerable.Range(0, 6).Select(i => Queued(p, q, id: "a" + i)).ToList();
                agents.ForEach(a => p.Tick(a));
                p.Drain(q);
                agents.ForEach(a => p.Tick(a, 2));
            });
            yield return Case("ProcessFrame_TimeBudgetExceeded_DefersRest", p =>
            {
                var q = p.Queue(10, 15, SteppingClock(10));
                var agents = Enumerable.Range(0, 4).Select(i => Queued(p, q, id: "a" + i)).ToList();
                agents.ForEach(a => p.Tick(a));
                p.Drain(q);
            });
            yield return Case("ProcessFrame_SlowFirstPlan_StillBuildsOne", p =>
            {
                var q = p.Queue(10, 1, SteppingClock(100));
                var agents = Enumerable.Range(0, 3).Select(i => Queued(p, q, id: "a" + i)).ToList();
                agents.ForEach(a => p.Tick(a));
                p.Drain(q);
            });
            yield return Case("ProcessFrame_InfiniteBudget_NeverStops", p =>
            {
                var q = p.Queue(3, double.PositiveInfinity, SteppingClock(1000));
                var agents = Enumerable.Range(0, 5).Select(i => Queued(p, q, id: "a" + i)).ToList();
                agents.ForEach(a => p.Tick(a));
                p.Drain(q);
            });
            yield return Case("ProcessFrame_ServesFirstInFirstOut", p =>
            {
                var q = p.Queue(1);
                var agents = Enumerable.Range(0, 3).Select(i => Queued(p, q, id: "a" + i)).ToList();
                p.Tick(agents[1]);
                p.Tick(agents[0]);
                p.Tick(agents[2]);
                p.Drain(q);
                agents.ForEach(a => p.Tick(a));
            });
            yield return Case("ProcessFrame_StoppedAgent_IsSkippedWithoutCounting", p =>
            {
                var q = p.Queue(1);
                var spec = Goal(Kit(AgentTestKit.Patrol));
                spec.Queue = q;
                spec.Id = "stopping";
                var stopping = p.Agent(spec);
                var waiting = Queued(p, q, id: "waiting");
                p.Tick(stopping);
                p.Tick(waiting);
                p.Set(stopping, "at_goal", true);
                p.Tick(stopping);
                p.ProcessFrame(q);
            });
            yield return Case("Tick_AfterProcessFrame_AdoptsPlanAndExecutes", p =>
            {
                var q = p.Queue();
                var a = Queued(p, q);
                p.Tick(a);
                p.ProcessFrame(q);
                p.Tick(a, 3);
            });
            yield return Case("Tick_BlackboardChangedSincePlanning_ValidatesStoredPlan", p =>
            {
                var q = p.Queue();
                var a = Queued(p, q);
                p.Tick(a);
                p.ProcessFrame(q);
                p.Set(a, "noise", 1);
                p.Tick(a, 2);
            });
            yield return Case("Tick_StoredPlanInvalid_ReenqueuesAtBack", p =>
            {
                var q = p.Queue(1);
                var spec = Kit(AgentTestKit.Enter, null, ("door_locked", false));
                spec.Queue = q;
                spec.Id = "entering";
                var entering = p.Agent(spec);
                var other = Queued(p, q, id: "other");
                p.Tick(entering);
                p.Tick(other);
                p.ProcessFrame(q);
                p.Set(entering, "door_locked", true);
                p.Tick(entering);
                p.ProcessFrame(q);
                p.Tick(other);
                p.Drain(q);
                p.Tick(entering, 2);
            });
            yield return Case("SetRootTasks_WithStoredPlan_DiscardsIt", p =>
            {
                var q = p.Queue();
                var a = Queued(p, q);
                p.Tick(a);
                p.ProcessFrame(q);
                p.SetRootTasks(a, "patrol");
                p.Tick(a);
                p.ProcessFrame(q);
                p.Tick(a);
            });
            yield return Case("Tick_GoalReachedWhileQueued_LeavesQueue", p =>
            {
                var q = p.Queue();
                var spec = Goal(Kit(AgentTestKit.Patrol));
                spec.Queue = q;
                var a = p.Agent(spec);
                p.Tick(a);
                p.Set(a, "at_goal", true);
                p.Tick(a);
                p.ProcessFrame(q);
            });
            yield return Case("Dispose_QueuedAgent_LeavesQueue", p =>
            {
                var q = p.Queue();
                var a = Queued(p, q);
                p.Tick(a);
                p.DisposeAgent(a);
                p.ProcessFrame(q);
            });
            yield return Case("ProcessFrame_ThirtyAgentsBudgetFour_TakesEightFrames", p =>
            {
                var q = p.Queue(4);
                var c = p.Channel(false);
                var agents = new List<int>();
                for (var i = 0; i < 30; i++)
                {
                    var spec = Kit(AgentTestKit.Watch, Script("idle", Enumerable.Repeat(TaskStatus.Running, 10).ToArray()), ("alarm_raised", false));
                    spec.Queue = q;
                    spec.Id = "w" + i;
                    spec.SubscribePlanner = false;
                    spec.Logging = false;
                    var a = p.Agent(spec);
                    p.ListenTo(a, c);
                    agents.Add(a);
                }

                agents.ForEach(a => p.Tick(a));
                p.Drain(q);
                agents.ForEach(a => p.Tick(a));
                p.Raise(c, "alarm_raised", true);
                agents.ForEach(a => p.Tick(a));
                p.Drain(q);
                agents.ForEach(a => p.Tick(a));
            });
            yield return Case("ProcessFrame_RaisesFrameProcessedWithDeferredCount", p =>
            {
                var q = p.Queue(4, 0, SteppingClock(3));
                var agents = Enumerable.Range(0, 6).Select(i => Queued(p, q, id: "a" + i)).ToList();
                agents.ForEach(a => p.Tick(a));
                p.ProcessFrame(q);
                p.ProcessFrame(q);
                p.ProcessFrame(q);
            });
            yield return Case("ProcessFrame_TwoQueues_AreIndependent", p =>
            {
                var first = p.Queue();
                var second = p.Queue();
                var a = Queued(p, first, id: "first");
                var b = Queued(p, second, id: "second");
                p.Tick(a);
                p.Tick(b);
                p.ProcessFrame(first);
                p.Tick(a);
                p.Tick(b);
            });
        }

        // #24: AuthorityTests.
        private static IEnumerable<TestCaseData> AuthorityCases()
        {
            yield return Case("Tick_WithoutAuthority_DoesNotPlanOrExecute", p =>
            {
                var a = p.Agent(Switchable(Kit(AgentTestKit.Patrol)));
                p.Authority(a, false);
                p.Tick(a, 2);
            });
            yield return Case("Tick_LosesAuthorityWhileRunning_CallsOnAbortOnce", p =>
            {
                var a = p.Agent(Switchable(Kit(AgentTestKit.Patrol, Script("walk", TaskStatus.Running))));
                p.Tick(a);
                p.Authority(a, false);
                p.Tick(a, 3);
                p.Describe(a);
            });
            yield return Case("Tick_RegainsAuthority_ReplansWithAuthorityGained", p =>
            {
                var a = p.Agent(Switchable(Kit(AgentTestKit.Patrol)));
                p.Tick(a);
                p.Authority(a, false);
                p.Tick(a);
                p.Authority(a, true);
                p.Tick(a, 2);
            });
            yield return Case("Tick_WithoutAuthority_DoesNotCountStall", p =>
            {
                var spec = Switchable(Kit(AgentTestKit.Patrol, Script("walk", TaskStatus.Failure, TaskStatus.Failure)));
                spec.StallLimit = 2;
                var a = p.Agent(spec);
                p.Tick(a);
                p.Authority(a, false);
                p.Tick(a, 3);
                p.Authority(a, true);
                p.Tick(a, 3);
            });
            yield return Case("ProcessFrame_QueuedAgentWithoutAuthority_IsDropped", p =>
            {
                var q = p.Queue();
                var spec = Switchable(Kit(AgentTestKit.Patrol));
                spec.Queue = q;
                var a = p.Agent(spec);
                p.Tick(a);
                p.Authority(a, false);
                p.ProcessFrame(q);
                p.Authority(a, true);
                p.Tick(a);
                p.ProcessFrame(q);
                p.Tick(a);
            });
            yield return Case("Tick_AuthorityFlipsWhileQueued_ReplansOnGain", p =>
            {
                var q = p.Queue();
                var spec = Switchable(Kit(AgentTestKit.Patrol, Script("walk", TaskStatus.Running)));
                spec.Queue = q;
                var a = p.Agent(spec);
                p.Tick(a);
                p.ProcessFrame(q);
                p.Tick(a);
                p.Authority(a, false);
                p.Tick(a);
                p.Authority(a, true);
                p.Tick(a);
                p.ProcessFrame(q);
                p.Tick(a, 2);
            });
        }

        // Failures of every callback: action phases, an undefined status, the goal, the authority, event handlers.
        private static IEnumerable<TestCaseData> FailureCases()
        {
            foreach (var phase in new[] { "OnStart", "Tick", "OnEnd:Success", "OnAbort" })
            {
                yield return Case("Tick_ActionThrowsIn" + phase.Replace(":", string.Empty), p =>
                {
                    var spec = Kit(AgentTestKit.ReachExit, Script("take_detour", TaskStatus.Running), ("route_is_dangerous", true));
                    var armed = true;
                    spec.Hook = (called, action, context) =>
                    {
                        if (armed && called == phase && context.TickIndex >= 1)
                        {
                            armed = false;
                            throw new InvalidOperationException(called + " failed in " + action);
                        }
                    };
                    var a = p.Agent(spec);
                    p.Tick(a, 2);
                    p.Set(a, "route_is_dangerous", false);
                    p.Tick(a, 2);
                    p.DisposeAgent(a);
                    p.Describe(a);
                });
            }

            yield return Case("Tick_ActionThrowsInOnAbortDuringDispose", p =>
            {
                var spec = Kit(AgentTestKit.Patrol, Script("walk", TaskStatus.Running));
                var armed = true;
                spec.Hook = (phase, action, context) =>
                {
                    if (armed && phase == "OnAbort")
                    {
                        armed = false;
                        throw new InvalidOperationException("abort failed");
                    }
                };
                var a = p.Agent(spec);
                p.Tick(a);
                p.DisposeAgent(a);
                p.Describe(a);
                p.DisposeAgent(a);
                p.Tick(a);
            });
            yield return Case("Tick_UndefinedStatus_ThrowsInvalidOperationException", p => p.Tick(p.Agent(Kit(AgentTestKit.Patrol, Script("walk", (TaskStatus)7))), 3));
            yield return Case("Tick_GoalThrows_PropagatesException", p =>
            {
                var spec = Kit(AgentTestKit.Patrol);
                spec.Goal = Constraint.Custom("throwing goal", state => state.TryGetValue("boom", out _) ? throw new InvalidOperationException("goal failed") : false);
                var a = p.Agent(spec);
                p.Tick(a);
                p.Set(a, "boom", true);
                p.Tick(a, 2);
            });
            yield return Case("Tick_AuthorityThrows_PropagatesException", p =>
            {
                var q = p.Queue();
                var spec = Switchable(Kit(AgentTestKit.Patrol));
                spec.Queue = q;
                var a = p.Agent(spec);
                p.AuthorityThrows(a, true);
                p.Tick(a);
                p.AuthorityThrows(a, false);
                p.Tick(a);
                p.AuthorityThrows(a, true);
                p.ProcessFrame(q);
                p.AuthorityThrows(a, false);
                p.Tick(a);
                p.ProcessFrame(q);
                p.Tick(a);
            });
            yield return Case("Tick_TickedHandlerThrows_PropagatesAfterTheTick", p =>
            {
                var spec = Kit(AgentTestKit.Impossible);
                spec.ThrowOnTicked = true;
                var a = p.Agent(spec);
                p.Tick(a, 2);
            });
            yield return Case("Tick_PlanDecidedHandlerThrows_PropagatesFromPlanning", p =>
            {
                var spec = Kit(AgentTestKit.Patrol);
                spec.ThrowOnPlanDecided = true;
                p.Tick(p.Agent(spec), 2);
            });
            yield return Case("ProcessFrame_PlanDecidedHandlerThrows_FailingAgentRequeues", p =>
            {
                var q = p.Queue();
                var spec = Kit(AgentTestKit.Patrol);
                spec.ThrowOnPlanDecided = true;
                spec.Queue = q;
                var a = p.Agent(spec);
                p.Tick(a);
                p.ProcessFrame(q);
                p.Tick(a, 2);
            });
            yield return Case("ProcessFrame_FrameHandlerThrows_Propagates", p =>
            {
                var q = p.Queue();
                p.ThrowOnFrame(q);
                var a = Queued(p, q);
                p.Tick(a);
                p.ProcessFrame(q);
                p.Tick(a);
            });
            yield return Case("Raise_FactHandlerThrows_LaterSubscribersSkipped", p =>
            {
                var c = p.Channel(false);
                var first = p.Agent(Kit(AgentTestKit.Watch, null, ("alarm_raised", false)));
                var spec = Kit(AgentTestKit.Watch, null, ("alarm_raised", false));
                spec.Id = "late";
                var late = p.Agent(spec);
                p.ListenTo(first, c);
                p.ThrowOnFact(c);
                p.Raise(c, "outside", 1);
                p.ListenTo(late, c);
                p.Raise(c, "alarm_raised", true);
                p.Raise(c, "other_outside", 2);
            });
            yield return Case("Tick_PlanningFails_EffectOnIntKey", p =>
            {
                var spec = Kit(() =>
                {
                    var bad = new PrimitiveTask("bad", "bad", "test.bad", null, new[] { new EffectSet("not", EffectType.PlanAndExecute, new Effect("count", EffectOperator.Not)) });
                    return AgentTestKit.Sequence("broken", bad);
                }, null, ("count", 1));
                var a = p.Agent(spec);
                p.Tick(a, 2);
            });
            yield return Case("Tick_ExecutionEffectFails_PropagatesAfterReturn", p =>
            {
                var spec = Kit(() =>
                {
                    var step = new PrimitiveTask("step", "step", "test.step", null, new[] { new EffectSet("inc", EffectType.PlanAndExecute, new Effect("count", EffectOperator.Add, 1)) });
                    return AgentTestKit.Sequence("counting", step, AgentTestKit.Primitive("rest"));
                }, null, ("count", 1));
                spec.Hook = (phase, action, context) =>
                {
                    if (phase == "Tick" && action == "test.step")
                    {
                        context.Blackboard.Set("count", "text");
                    }
                };
                var a = p.Agent(spec);
                p.Tick(a, 3);
            });
        }

        // Seeded random tick scripts: random domains, action outcomes, world changes, authority, facts, queues, two worlds.
        private static IEnumerable<TestCaseData> RandomCases()
        {
            for (var seed = 0; seed < RandomSeeds; seed++)
            {
                var copy = seed;
                yield return Case("Random_TickScript_Seed" + seed, p => RandomScript.Run(p, copy));
            }
        }

        private static TestCaseData Case(string name, Action<AgentParity> script)
        {
            return new TestCaseData(script).SetName(name);
        }

        private static AgentSpec Kit(
            Func<CompoundTask> root, Dictionary<string, TaskStatus[]> scripts = null, params (string Key, WorldValue Value)[] state)
        {
            return Kit(() => new[] { root() }, scripts, null, state);
        }

        private static AgentSpec Kit(
            Func<CompoundTask[]> compounds, Dictionary<string, TaskStatus[]> scripts = null, string[] roots = null, params (string Key, WorldValue Value)[] state)
        {
            return new AgentSpec
            {
                Domain = () => new HtnGraph.Domain.Domain("test", "Test", compounds()),
                Roots = d => roots == null ? new ITask[] { d.Compounds[0] } : roots.Select(id => (ITask)d.GetCompound(id)).ToArray(),
                Scripts = scripts,
                State = state,
            };
        }

        private static Dictionary<string, TaskStatus[]> Script(string primitive, params TaskStatus[] statuses)
        {
            return new Dictionary<string, TaskStatus[]> { ["test." + primitive] = statuses };
        }

        private static AgentSpec Goal(AgentSpec spec)
        {
            spec.Goal = AgentTestKit.Is("at_goal", true);
            return spec;
        }

        private static AgentSpec Switchable(AgentSpec spec)
        {
            spec.SwitchableAuthority = true;
            return spec;
        }

        private static int Queued(AgentParity parity, int queue, Dictionary<string, TaskStatus[]> scripts = null, string id = "guard")
        {
            var spec = Kit(AgentTestKit.Patrol, scripts);
            spec.Queue = queue;
            spec.Id = id;
            return parity.Agent(spec);
        }

        private static Func<TimeSpan> SteppingClock(double millisecondsPerCall)
        {
            var calls = 0;
            return () => TimeSpan.FromMilliseconds(millisecondsPerCall * calls++);
        }

        private static CompoundTask Fetch(EffectType type)
        {
            return AgentTestKit.Sequence("fetch", AgentTestKit.Primitive("pick", effects: AgentTestKit.Set("has_key", true, type)), AgentTestKit.Primitive("rest"));
        }

        private static CompoundTask Wander()
        {
            var wander = new CompoundTask("wander", "Wander");
            wander.AddMethod(AgentTestKit.Method("wander.left", null, null, AgentTestKit.Primitive("left")));
            wander.AddMethod(AgentTestKit.Method("wander.right", null, null, AgentTestKit.Primitive("right")));
            wander.AddMethod(AgentTestKit.Method("wander.stay", null, null, AgentTestKit.Primitive("stay")));
            return wander;
        }

        private static CompoundTask Mood()
        {
            var mood = new CompoundTask("mood", "Mood");
            mood.AddMethod(AgentTestKit.Method("mood.calm", AgentTestKit.Is("mood", "calm"), AgentTestKit.Is("mood", "calm"), AgentTestKit.Primitive("sit"), AgentTestKit.Primitive("sit_more")));
            mood.AddMethod(AgentTestKit.Method("mood.angry", AgentTestKit.Is("mood", "angry"), null, AgentTestKit.Primitive("shout")));
            return mood;
        }

        private static CompoundTask[] PatrolAndGuard()
        {
            return new[] { AgentTestKit.Patrol(), AgentTestKit.Sequence("guard", AgentTestKit.Primitive("stand")) };
        }

        private static CompoundTask[] PatrolAndImpossible()
        {
            return new[] { AgentTestKit.Patrol(), AgentTestKit.Impossible() };
        }

        /// <summary>
        /// A random tick script from a seed: one or two worlds (a channel and maybe a queue with a fake clock each),
        /// agents over random domains with random strategies, scripted statuses, goals and authority, then a random
        /// sequence of ticks, blackboard writes, facts, authority flips, frames, requests and root changes.
        /// </summary>
        private static class RandomScript
        {
            private static readonly string[] IntKeys = { "i0", "i1", "i2" };
            private static readonly string[] BoolKeys = { "b0", "b1" };

            public static void Run(AgentParity parity, int seed)
            {
                var random = new Random(seed);
                var worlds = 1 + random.Next(2);
                var channels = new List<int>();
                var queues = new List<int>();
                for (var w = 0; w < worlds; w++)
                {
                    channels.Add(parity.Channel(random.Next(2) == 0));
                    var step = random.Next(1, 6);
                    queues.Add(random.Next(3) == 0 ? -1 : parity.Queue(1 + random.Next(3), random.Next(2) == 0 ? 0 : step * 2, SteppingClock(step), random.Next(2) == 0));
                }

                var agents = new List<(int Index, int World)>();
                var count = 1 + random.Next(3);
                for (var i = 0; i < count; i++)
                {
                    var world = random.Next(worlds);
                    var domainSeed = random.Next();
                    var spec = new AgentSpec
                    {
                        Id = "r" + i,
                        Domain = () => RandomDomain(domainSeed),
                        Roots = d => RandomRoots(d, domainSeed),
                        Strategy = Strategy(domainSeed),
                        PlannerOptions = new PlannerOptions(2 + (domainSeed % 3)),
                        State = RandomState(random),
                        Scripts = RandomStatuses(random),
                        StallLimit = 1 + random.Next(4),
                        ValidateOnlyWhenChanged = random.Next(4) > 0,
                        Queue = queues[world],
                        SwitchableAuthority = random.Next(2) == 0,
                        Goal = random.Next(3) == 0 ? Constraint.Named("goal", c => c.Is(BoolKeys[0], true).Greater(IntKeys[0], 2)) : null,
                        Logging = random.Next(2) == 0,
                        SubscribePlanner = random.Next(2) == 0,
                        Subscribe = random.Next(4) > 0,
                        Seed = random.Next(),
                    };
                    var index = parity.Agent(spec);
                    if (index < 0)
                    {
                        continue;
                    }

                    agents.Add((index, world));
                    if (random.Next(3) > 0)
                    {
                        parity.ListenTo(index, channels[world], random.Next(2) == 0 ? null : new[] { IntKeys[random.Next(3)], BoolKeys[random.Next(2)], "outside" });
                    }
                }

                if (agents.Count == 0)
                {
                    return;
                }

                for (var step = 0; step < 40; step++)
                {
                    var (agent, world) = agents[random.Next(agents.Count)];
                    var roll = random.Next(100);
                    if (roll < 50)
                    {
                        parity.Tick(agent);
                    }
                    else if (roll < 62)
                    {
                        var (key, value) = RandomFact(random);
                        parity.Set(agent, key, value);
                    }
                    else if (roll < 72)
                    {
                        var (key, value) = RandomFact(random);
                        parity.Raise(channels[world], key, value);
                    }
                    else if (roll < 80)
                    {
                        if (queues[world] >= 0)
                        {
                            parity.ProcessFrame(queues[world]);
                        }
                    }
                    else if (roll < 86)
                    {
                        parity.Authority(agent, random.Next(3) > 0);
                    }
                    else if (roll < 90)
                    {
                        parity.RequestReplan(agent);
                    }
                    else if (roll < 93)
                    {
                        parity.Resume(agent);
                    }
                    else if (roll < 96)
                    {
                        var domain = parity.DomainOf(agent);
                        parity.SetRootTasks(agent, new ITask[] { domain.Compounds[random.Next(domain.Compounds.Count)] });
                    }
                    else if (roll < 98)
                    {
                        parity.Describe(agent);
                    }
                    else
                    {
                        parity.DisposeAgent(agent);
                    }
                }
            }

            private static (string Key, WorldValue Value) RandomFact(Random random)
            {
                switch (random.Next(5))
                {
                    case 0:
                    case 1:
                        return (IntKeys[random.Next(3)], random.Next(4));
                    case 2:
                    case 3:
                        return (BoolKeys[random.Next(2)], random.Next(2) == 0);
                    default:
                        return ("outside", random.Next(3));
                }
            }

            private static (string Key, WorldValue Value)[] RandomState(Random random)
            {
                var state = new List<(string, WorldValue)>();
                foreach (var key in IntKeys)
                {
                    if (random.Next(5) > 0)
                    {
                        state.Add((key, random.Next(4)));
                    }
                }

                foreach (var key in BoolKeys)
                {
                    if (random.Next(5) > 0)
                    {
                        state.Add((key, random.Next(2) == 0));
                    }
                }

                return state.ToArray();
            }

            private static Dictionary<string, TaskStatus[]> RandomStatuses(Random random)
            {
                var scripts = new Dictionary<string, TaskStatus[]>();
                for (var p = 0; p < 6; p++)
                {
                    scripts["random.p" + p] = Enumerable.Range(0, random.Next(6)).Select(_ => (TaskStatus)random.Next(3)).ToArray();
                }

                return scripts;
            }

            private static Func<IMethodSelectionStrategy> Strategy(int seed)
            {
                switch (seed % 4)
                {
                    case 0:
                        return () => new DepthFirstStrategy();
                    case 1:
                        return () => new ReverseStrategy();
                    case 2:
                        return () => new RandomStrategy(seed);
                    default:
                        return () => new DeclaredHeuristicStrategy(new Dictionary<string, MethodScore>
                        {
                            ["c0.m0"] = MethodScores.Constant(2),
                            ["c0.m1"] = MethodScores.FromKey("i0"),
                            ["c1.m0"] = MethodScores.Constant(-1),
                        });
                }
            }

            private static ITask[] RandomRoots(HtnGraph.Domain.Domain domain, int seed)
            {
                var random = new Random(seed ^ 0x5bd1e995);
                return Enumerable.Range(0, 1 + random.Next(2)).Select(_ => (ITask)domain.Compounds[random.Next(domain.Compounds.Count)]).ToArray();
            }

            // Compounds c0..cN with methods over primitives p0..p5 (preconditions, effects of both types) and calls.
            private static HtnGraph.Domain.Domain RandomDomain(int seed)
            {
                var random = new Random(seed);
                var constraints = 0;
                Constraint NewConstraint()
                {
                    var name = "k" + constraints++;
                    var picks = Enumerable.Range(0, 1 + random.Next(2)).Select(_ => (Int: random.Next(3) > 0, Key: random.Next(3), Op: random.Next(4), Value: random.Next(4))).ToList();
                    return Constraint.Named(name, c =>
                    {
                        foreach (var pick in picks)
                        {
                            if (!pick.Int)
                            {
                                c.Is(BoolKeys[pick.Key % 2], pick.Value % 2 == 0);
                            }
                            else if (pick.Op == 0)
                            {
                                c.Is(IntKeys[pick.Key], pick.Value);
                            }
                            else if (pick.Op == 1)
                            {
                                c.GreaterOrEqual(IntKeys[pick.Key], pick.Value);
                            }
                            else if (pick.Op == 2)
                            {
                                c.Less(IntKeys[pick.Key], pick.Value);
                            }
                            else
                            {
                                c.IsNot(IntKeys[pick.Key], pick.Value);
                            }
                        }
                    });
                }

                var effectSets = 0;
                EffectSet NewEffects()
                {
                    var roll = random.Next(10);
                    var key = IntKeys[random.Next(3)];
                    var effect = roll < 4
                        ? new Effect(key, EffectOperator.Set, WorldValue.FromInt(random.Next(4)))
                        : roll < 7
                            ? new Effect(key, EffectOperator.Add, WorldValue.FromInt(1), WorldValue.FromInt(0))
                            : new Effect(BoolKeys[random.Next(2)], EffectOperator.Set, WorldValue.FromBool(random.Next(2) == 0));
                    return new EffectSet("e" + effectSets++, random.Next(2) == 0 ? EffectType.PlanOnly : EffectType.PlanAndExecute, effect);
                }

                var primitives = Enumerable.Range(0, 6).Select(p => (Precondition: random.Next(3) == 0 ? NewConstraint() : null, Effects: Enumerable.Range(0, random.Next(3)).Select(_ => NewEffects()).ToList())).ToList();
                var builder = new DomainBuilder("Random " + seed, "random");
                var declared = new HashSet<int>();
                var compoundCount = 2 + random.Next(2);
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

                        if (random.Next(4) == 0)
                        {
                            method.Invariant(NewConstraint());
                        }

                        for (var s = 0; s < random.Next(4); s++)
                        {
                            var subtask = random.Next(5) == 0 ? -1 - random.Next(compoundCount) : random.Next(primitives.Count);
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
                                if (primitives[subtask].Precondition != null)
                                {
                                    primitive.Condition(primitives[subtask].Precondition);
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
        }
    }
}
