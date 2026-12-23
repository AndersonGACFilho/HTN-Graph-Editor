namespace HtnGraph.Tests.Native
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using HtnGraph.Conditions;
    using HtnGraph.Domain;
    using HtnGraph.Native;
    using HtnGraph.Planning;
    using HtnGraph.Tests.Planning;
    using HtnGraph.World;
    using NUnit.Framework;

    /// <summary>
    /// Parity of the native method selection strategies with the C# core while both exist (#64): the
    /// worked examples of #15 and #17 and seeded random sequences run once through the C# strategy and
    /// once through its native counterpart (<see cref="NativeDepthFirstStrategy"/>,
    /// <see cref="NativeRandomStrategy"/>, <see cref="NativeDeclaredHeuristicStrategy"/>, and any C#
    /// strategy through <see cref="NativeStrategyBridge"/>), and both give the same orders, draws, scores
    /// and exceptions. The native generator is also compared with Unity's own <c>System.Random</c>.
    /// </summary>
    public class StrategyParityTests
    {
        private const int CaseNine = -1;

        private static readonly int[] Seeds = { 0, 1, 2, 7, 42, 12345, -5, int.MaxValue, int.MinValue };

        /// <summary>A script gives the same outcome (orders, or exception type and message) through both cores.</summary>
        /// <param name="managed">The script in the C# core.</param>
        /// <param name="native">The script through the native adapter.</param>
        [TestCaseSource(nameof(DepthFirstCases))]
        [TestCaseSource(nameof(RandomCases))]
        [TestCaseSource(nameof(HeuristicCases))]
        [TestCaseSource(nameof(BridgeCases))]
        public void Script_NativeCore_MatchesTheCSharpCore(Func<string> managed, Func<string> native)
        {
            Assert.That(native(), Is.EqualTo(managed()));
        }

        /// <summary>The native generator draws what Unity's <c>new System.Random(seed).NextDouble()</c> draws.</summary>
        /// <param name="seed">The seed.</param>
        [TestCaseSource(nameof(Seeds))]
        public void Draws_NativeRandomStrategy_MatchUnitySystemRandom(int seed)
        {
            var expected = new List<double>();
            var actual = new List<double>();
            var random = new Random(seed);
            using var pair = new Pair(7);
            using var strategy = new NativeRandomStrategy(seed);
            for (var call = 0; call < 200; call++)
            {
                var count = call % 8;
                strategy.OrderMethods(pair.State, pair.Compound, pair.NativeMethods.Take(count).ToList(), 0);
                actual.AddRange(strategy.LastDraws);
                for (var i = 0; i < count; i++)
                {
                    expected.Add(random.NextDouble());
                }
            }

            Assert.That(actual, Is.EqualTo(expected));
        }

        /// <summary>The scores of the last call follow the returned order and equal the C# delegates' values.</summary>
        [Test]
        public void LastScores_DeclaredHeuristic_MatchTheCSharpScoresInReturnedOrder()
        {
            using var pair = new Pair(4, ("cost", 9), ("far", 2.5));
            var managed = new Dictionary<string, MethodScore>
            {
                ["pick.m0"] = MethodScores.FromKey("cost"),
                ["pick.m1"] = MethodScores.Constant(-1),
                ["pick.m3"] = MethodScores.FromKey("far"),
            };
            var order = new DeclaredHeuristicStrategy(managed).OrderMethods(pair.Managed, pair.ManagedMethods, 0, pair.ManagedState);
            var expected = order.Select(m => managed.TryGetValue(m.Id, out var score) ? score(pair.ManagedState) : 0.0).ToList();
            using var strategy = new NativeDeclaredHeuristicStrategy(new Dictionary<string, NativeMethodScore>
            {
                ["pick.m0"] = NativeMethodScores.FromKey("cost"),
                ["pick.m1"] = NativeMethodScores.Constant(-1),
                ["pick.m3"] = NativeMethodScores.Custom(MethodScores.FromKey("far")),
            });
            strategy.OrderMethods(pair.State, pair.Compound, pair.NativeMethods, 0);

            Assert.That(strategy.LastScores, Is.EqualTo(expected));
        }

        private static IEnumerable<TestCaseData> DepthFirstCases()
        {
            foreach (var count in new[] { 0, 1, 3, 5 })
            {
                yield return Case("DepthFirst_" + count + "Methods_KeepsPortOrder", count, p => Order(p, new DepthFirstStrategy()), p =>
                {
                    using var strategy = new NativeDepthFirstStrategy();
                    return Order(p, strategy);
                });
            }
        }

        // #15 rules 6 and 7: the same seed and calls give the same orders in both cores, with inputs of
        // changing size so the generators must advance by exactly one draw per method.
        private static IEnumerable<TestCaseData> RandomCases()
        {
            foreach (var seed in Seeds)
            {
                yield return Case("Random_Seed" + seed + "_SameOrdersOverSixtyCalls", 6, p =>
                {
                    var strategy = new RandomStrategy(seed);
                    return Orders(call => Order(p, strategy, call % 7));
                }, p =>
                {
                    using var strategy = new NativeRandomStrategy(seed);
                    return Orders(call => Order(p, strategy, call % 7));
                });
            }

            yield return Case("Random_Seed7_SameFirstPositionsOverTenThousandCalls", 3, p =>
            {
                var strategy = new RandomStrategy(7);
                return string.Join(",", Enumerable.Range(0, 10000).Select(_ => strategy.OrderMethods(p.Managed, p.ManagedMethods, 0, p.ManagedState)[0].Id).GroupBy(id => id).OrderBy(g => g.Key, StringComparer.Ordinal).Select(g => g.Key + "=" + g.Count()));
            }, p =>
            {
                using var strategy = new NativeRandomStrategy(7);
                return string.Join(",", Enumerable.Range(0, 10000).Select(_ => p.Native.MethodId(strategy.OrderMethods(p.State, p.Compound, p.NativeMethods, 0)[0])).GroupBy(id => id).OrderBy(g => g.Key, StringComparer.Ordinal).Select(g => g.Key + "=" + g.Count()));
            });
        }

        // #17: every worked example of the declared heuristic, with constant, key and delegate scores.
        private static IEnumerable<TestCaseData> HeuristicCases()
        {
            yield return Heuristic("LowerScore_ComesFirst", 2, Scores(("pick.m0", 2.0), ("pick.m1", 1.0)));
            yield return Heuristic("EqualScores_KeepDeclarationOrder", 2, Scores(("pick.m0", 1.0), ("pick.m1", 1.0)));
            yield return Heuristic("UndeclaredMethod_ScoresZero", 2, Scores(("pick.m0", 1.0)));
            yield return Heuristic("UndeclaredAndZeroScore_KeepDeclarationOrder", 2, Scores(("pick.m1", 0.0)));
            yield return Heuristic("NegativeInfinity_ComesFirst", 3, Scores(("pick.m0", double.PositiveInfinity), ("pick.m1", double.NegativeInfinity)));
            yield return Heuristic("NegativeAndZeroScores_SortNumerically", 4, Scores(("pick.m0", -0.0), ("pick.m1", -3.5), ("pick.m3", 1e300)));
            yield return Heuristic("NaNScore_ThrowsInvalidOperationException", 2, Scores(("pick.m1", double.NaN)));
            yield return Heuristic("EmptyList_ReturnsEmpty", 0, Scores(("pick.m0", 1.0)));
            yield return Heuristic("StateDependentScore_ReadsSimulatedState", 2, Key(("pick.m0", "cost"), ("pick.m1", null)), ("cost", 9));
            yield return Heuristic("KeyIntValue_ReadsAsDouble", 3, Key(("pick.m0", "cost"), ("pick.m2", "far")), ("cost", 2), ("far", 1.5));
            yield return Heuristic("MissingKey_ThrowsKeyNotFoundException", 2, Key(("pick.m1", "cost")));
            yield return Heuristic("KeyTheDomainDoesNotKnow_ThrowsKeyNotFoundException", 2, Key(("pick.m1", "unknown")));
            yield return Heuristic("BoolValue_ThrowsWorldValueException", 2, Key(("pick.m0", "cost")), ("cost", true));
            yield return Heuristic("StringValue_ThrowsWorldValueException", 2, Key(("pick.m0", "cost")), ("cost", "far"));
            yield return Heuristic("FirstFailingScore_ThrowsItsException", 3, Key(("pick.m1", "flag"), ("pick.m2", "missing")), ("flag", false));
            yield return Case("Heuristic_CaseNineExample_ReturnsWaterBerriesStoneWood", CaseNine, p =>
            {
                var strategy = new DeclaredHeuristicStrategy(new Dictionary<string, MethodScore>
                {
                    ["gather.berries"] = MethodScores.Constant(1),
                    ["gather.wood"] = MethodScores.FromKey("forest_distance"),
                    ["gather.stone"] = MethodScores.Constant(1),
                });
                return Order(p, strategy);
            }, p =>
            {
                using var strategy = new NativeDeclaredHeuristicStrategy(new Dictionary<string, NativeMethodScore>
                {
                    ["gather.berries"] = NativeMethodScores.Constant(1),
                    ["gather.wood"] = NativeMethodScores.FromKey("forest_distance"),
                    ["gather.stone"] = NativeMethodScores.Constant(1),
                });
                return Order(p, strategy);
            });
            yield return Case("Heuristic_DelegateScores_EvaluatedOnceEachInDeclarationOrder", 3, p =>
            {
                var seen = new List<string>();
                var strategy = new DeclaredHeuristicStrategy(Recording(seen));
                return Order(p, strategy) + " " + string.Join(",", seen);
            }, p =>
            {
                var seen = new List<string>();
                using var strategy = new NativeDeclaredHeuristicStrategy(Recording(seen).ToDictionary(e => e.Key, e => NativeMethodScores.Custom(e.Value)));
                return Order(p, strategy) + " " + string.Join(",", seen);
            });
            yield return Case("Heuristic_DelegateReadingTheState_SeesTheSimulatedState", 2, p =>
            {
                var strategy = new DeclaredHeuristicStrategy(StateReading());
                return Order(p, strategy);
            }, p =>
            {
                using var strategy = new NativeDeclaredHeuristicStrategy(StateReading().ToDictionary(e => e.Key, e => NativeMethodScores.Custom(e.Value)));
                return Order(p, strategy);
            }, ("cost", 4), ("label", "x"));
            yield return Case("Heuristic_DelegateThrowing_RethrowsItsException", 2, p =>
            {
                var strategy = new DeclaredHeuristicStrategy(new Dictionary<string, MethodScore> { ["pick.m1"] = Throwing });
                return Order(p, strategy);
            }, p =>
            {
                using var strategy = new NativeDeclaredHeuristicStrategy(new Dictionary<string, NativeMethodScore> { ["pick.m1"] = NativeMethodScores.Custom(Throwing) });
                return Order(p, strategy);
            });
            yield return Case("Heuristic_FindUnknownMethodIds_ReturnsTheSortedUnknownIds", 2, p =>
            {
                var strategy = new DeclaredHeuristicStrategy(ManagedScores(Scores(("pick.zz", 1.0), ("pick.m0", 1.0), ("pick.Zz", 1.0), ("other.a", 1.0))));
                return string.Join(",", strategy.FindUnknownMethodIds(p.ManagedDomain));
            }, p =>
            {
                using var strategy = new NativeDeclaredHeuristicStrategy(NativeScores(Scores(("pick.zz", 1.0), ("pick.m0", 1.0), ("pick.Zz", 1.0), ("other.a", 1.0))));
                return string.Join(",", strategy.FindUnknownMethodIds(p.Native));
            });
            yield return Case("Heuristic_FindUnknownMethodIds_AllKnown_ReturnsEmpty", 2, p =>
            {
                var strategy = new DeclaredHeuristicStrategy(ManagedScores(Scores(("pick.m0", 1.0), ("pick.m1", 1.0))));
                return string.Join(",", strategy.FindUnknownMethodIds(p.ManagedDomain)) + "|" + strategy.FindUnknownMethodIds(p.ManagedDomain).Count;
            }, p =>
            {
                using var strategy = new NativeDeclaredHeuristicStrategy(NativeScores(Scores(("pick.m0", 1.0), ("pick.m1", 1.0))));
                return string.Join(",", strategy.FindUnknownMethodIds(p.Native)) + "|" + strategy.FindUnknownMethodIds(p.Native).Count;
            });
            yield return Case("Heuristic_ScoredMethodIds_ListsTheDeclaredIds", 2, p =>
            {
                var strategy = new DeclaredHeuristicStrategy(ManagedScores(Scores(("pick.m1", 1.0), ("pick.m0", 2.0), ("pick.x", 3.0))));
                return string.Join(",", strategy.ScoredMethodIds);
            }, p =>
            {
                using var strategy = new NativeDeclaredHeuristicStrategy(NativeScores(Scores(("pick.m1", 1.0), ("pick.m0", 2.0), ("pick.x", 3.0))));
                return string.Join(",", strategy.ScoredMethodIds);
            });
            yield return Case("Heuristic_NullScore_ThrowsArgumentNullException", 1, p => Outcome(() =>
            {
                new DeclaredHeuristicStrategy(new Dictionary<string, MethodScore> { ["pick.m0"] = null });
                return "created";
            }), p => Outcome(() =>
            {
                using var strategy = new NativeDeclaredHeuristicStrategy(new Dictionary<string, NativeMethodScore> { ["pick.m0"] = null });
                return "created";
            }));
            yield return Case("Heuristic_BlankKey_ThrowsArgumentException", 1, p => Outcome(() =>
            {
                MethodScores.FromKey(" ");
                return "created";
            }), p => Outcome(() =>
            {
                NativeMethodScores.FromKey(" ");
                return "created";
            }));
        }

        // A C# strategy run through the native core: its orders, the calls it receives, the permutation
        // check and its message (the C# planner's), and its exceptions.
        private static IEnumerable<TestCaseData> BridgeCases()
        {
            yield return Case("Bridge_ReverseStrategy_ReturnsItsOrder", 4, p => Order(p, new ReverseStrategy()), p => Bridged(p, new ReverseStrategy()));
            yield return Case("Bridge_DepthFirstStrategy_KeepsPortOrder", 3, p => Order(p, new DepthFirstStrategy()), p => Bridged(p, new DepthFirstStrategy()));
            yield return Case("Bridge_RandomStrategy_SameOrdersOverTwentyCalls", 5, p =>
            {
                var strategy = new RandomStrategy(42);
                return Orders(call => Order(p, strategy, 5), 20);
            }, p =>
            {
                using var strategy = new NativeStrategyBridge(new RandomStrategy(42), p.ManagedDomain);
                return Orders(call => Order(p, strategy, 5), 20);
            });
            yield return Case("Bridge_EmptyList_CallsTheStrategyOnce", 0, p =>
            {
                var strategy = new RecordingStrategy();
                Order(p, strategy, 0, 2);
                return Calls(strategy);
            }, p =>
            {
                var recording = new RecordingStrategy();
                using var strategy = new NativeStrategyBridge(recording, p.ManagedDomain);
                Order(p, strategy, 0, 2);
                return Calls(recording);
            });
            yield return Case("Bridge_RecordingStrategy_ReceivesTheTaskMethodsAndDepth", 3, p =>
            {
                var strategy = new RecordingStrategy();
                Order(p, strategy, 3, 4);
                Order(p, strategy, 2, 0);
                return Calls(strategy);
            }, p =>
            {
                var recording = new RecordingStrategy();
                using var strategy = new NativeStrategyBridge(recording, p.ManagedDomain);
                Order(p, strategy, 3, 4);
                Order(p, strategy, 2, 0);
                return Calls(recording);
            });
            yield return Case("Bridge_StrategyDropsMethod_ThrowsMethodOrderingException", 3, p => Planned(p, new DropFirstStrategy()), p => Bridged(p, new DropFirstStrategy()));
            yield return Case("Bridge_StrategyDuplicatesMethod_ThrowsMethodOrderingException", 3, p => Planned(p, new DuplicateFirstStrategy()), p => Bridged(p, new DuplicateFirstStrategy()));
            yield return Case("Bridge_StrategyAddsMethod_ThrowsMethodOrderingException", 2, p => Planned(p, new AddingStrategy()), p => Bridged(p, new AddingStrategy()));
            yield return Case("Bridge_StrategyReturnsNull_ThrowsMethodOrderingException", 2, p => Planned(p, new NullStrategy()), p => Bridged(p, new NullStrategy()));
            yield return Case("Bridge_StrategyReturnsNullWithoutMethods_ThrowsMethodOrderingException", 0, p => Planned(p, new NullStrategy()), p => Bridged(p, new NullStrategy()));
            yield return Case("Bridge_StrategyReturnsNullEntry_ThrowsMethodOrderingException", 2, p => Planned(p, new NullEntryStrategy()), p => Bridged(p, new NullEntryStrategy()));
            yield return Case("Bridge_StrategyThrowing_RethrowsItsException", 2, p => Order(p, new ThrowingStrategy()), p => Bridged(p, new ThrowingStrategy()));
            yield return Case("Bridge_StrategyReadingTheState_SeesTheSimulatedState", 3, p => Order(p, new StateReadingStrategy()), p => Bridged(p, new StateReadingStrategy()), ("cost", 3), ("name", "npc"));
        }

        private static TestCaseData Heuristic(string name, int methodCount, (string Id, object Score)[] scores, params (string Key, WorldValue Value)[] state)
        {
            return Case("Heuristic_" + name, methodCount, p =>
            {
                var strategy = new DeclaredHeuristicStrategy(ManagedScores(scores));
                return Order(p, strategy);
            }, p =>
            {
                using var strategy = new NativeDeclaredHeuristicStrategy(NativeScores(scores));
                return Order(p, strategy);
            }, state);
        }

        private static TestCaseData Case(string name, int methodCount, Func<Pair, string> managed, Func<Pair, string> native, params (string Key, WorldValue Value)[] state)
        {
            string Run(Func<Pair, string> script)
            {
                using var pair = methodCount == CaseNine ? Pair.CaseNine() : new Pair(methodCount, state);
                return Outcome(() => script(pair));
            }

            return new TestCaseData((Func<string>)(() => Run(managed)), (Func<string>)(() => Run(native))).SetName(name);
        }

        private static string Outcome(Func<string> script)
        {
            try
            {
                return script();
            }
            catch (Exception exception)
            {
                return exception.GetType().Name + ": " + exception.Message
                    + (exception is ArgumentException argument && argument.ParamName != null ? " [" + argument.ParamName + "]" : string.Empty);
            }
        }

        private static string Order(Pair p, IMethodSelectionStrategy strategy, int count = -1, int depth = 0)
        {
            var methods = count < 0 ? p.ManagedMethods : p.ManagedMethods.Take(count).ToList();
            return string.Join(",", strategy.OrderMethods(p.Managed, methods, depth, p.ManagedState).Select(m => m.Id));
        }

        private static string Order(Pair p, NativeStrategy strategy, int count = -1, int depth = 0)
        {
            var methods = count < 0 ? p.NativeMethods : p.NativeMethods.Take(count).ToList();
            return string.Join(",", strategy.OrderMethods(p.State, p.Compound, methods, depth).Select(p.Native.MethodId));
        }

        private static string Orders(Func<int, string> call, int calls = 60)
        {
            return string.Join(" | ", Enumerable.Range(0, calls).Select(call));
        }

        private static string Bridged(Pair p, IMethodSelectionStrategy managed)
        {
            using var strategy = new NativeStrategyBridge(managed, p.ManagedDomain);
            return Order(p, strategy);
        }

        // The C# planner checks the permutation; its exception is the reference for the native check.
        private static string Planned(Pair p, IMethodSelectionStrategy strategy)
        {
            new Planner(p.ManagedDomain, strategy).Plan(new ITask[] { p.Managed }, new WorldState());
            return "planned";
        }

        private static string Calls(RecordingStrategy strategy)
        {
            return string.Join(" ", strategy.Calls.Select(c => c.TaskId + "[" + string.Join(",", c.Feasible) + "]@" + c.Depth));
        }

        private static (string Id, object Score)[] Scores(params (string Id, double Score)[] scores)
        {
            return scores.Select(s => (s.Id, (object)s.Score)).ToArray();
        }

        private static (string Id, object Score)[] Key(params (string Id, string Key)[] keys)
        {
            return keys.Select(k => (k.Id, k.Key == null ? (object)5.0 : k.Key)).ToArray();
        }

        private static Dictionary<string, MethodScore> ManagedScores((string Id, object Score)[] scores)
        {
            return scores.ToDictionary(s => s.Id, s => s.Score is string key ? MethodScores.FromKey(key) : MethodScores.Constant((double)s.Score));
        }

        private static Dictionary<string, NativeMethodScore> NativeScores((string Id, object Score)[] scores)
        {
            return scores.ToDictionary(s => s.Id, s => s.Score is string key ? NativeMethodScores.FromKey(key) : NativeMethodScores.Constant((double)s.Score));
        }

        private static Dictionary<string, MethodScore> Recording(List<string> seen)
        {
            return new Dictionary<string, MethodScore>
            {
                ["pick.m2"] = _ => { seen.Add("m2"); return 0; },
                ["pick.m0"] = _ => { seen.Add("m0"); return 1; },
                ["pick.m1"] = _ => { seen.Add("m1"); return 0; },
            };
        }

        private static Dictionary<string, MethodScore> StateReading()
        {
            return new Dictionary<string, MethodScore>
            {
                ["pick.m0"] = state => state.Count * 10 + (state.ContainsKey("label") ? state["cost"].AsInt() : -1),
                ["pick.m1"] = state => state.GetEntries().Count + state.Copy().Count,
            };
        }

        private static double Throwing(IReadOnlyWorldState state)
        {
            throw new FormatException("score failed");
        }

        /// <summary>The same small domain in both cores, with a state of each holding the same entries.</summary>
        private sealed class Pair : IDisposable
        {
            public Pair(int methodCount, params (string Key, WorldValue Value)[] entries)
                : this(TestDomains.CompoundWithMethods(methodCount), entries)
            {
            }

            private Pair(CompoundTask compound, (string Key, WorldValue Value)[] entries)
            {
                Managed = compound;
                ManagedMethods = TestDomains.Methods(compound);
                ManagedDomain = new HtnGraph.Domain.Domain("test", "Test", new[] { compound });
                ManagedState = TestDomains.State(entries);
                using (var builder = new NativeDomainBuilder("Test", "test"))
                {
                    foreach (var key in new[] { "cost", "far", "flag", "label", "name", "forest_distance" }.Concat(entries.Select(e => e.Key)).Distinct())
                    {
                        builder.InternKey(key);
                    }

                    var native = builder.Compound(compound.Name, compound.Id);
                    foreach (var method in compound.Methods)
                    {
                        var methodBuilder = native.Method(method.Name, method.Id);
                        foreach (var subtask in method.Subtasks)
                        {
                            methodBuilder.Action(subtask.Name, subtask.Id);
                        }
                    }

                    Native = builder.Build();
                }

                State = new NativeWorldState(Native);
                foreach (var (key, value) in entries)
                {
                    State.Set(Native.InternKey(key), value);
                }

                Compound = Native.TryGetCompound(compound.Id, out var index) ? index : -1;
                NativeMethods = ManagedMethods.Select(m => Native.TryGetMethod(m.Id, out var method) ? method : -1).ToList();
            }

            public CompoundTask Managed { get; }

            public IReadOnlyList<Method> ManagedMethods { get; }

            public HtnGraph.Domain.Domain ManagedDomain { get; }

            public WorldState ManagedState { get; }

            public NativeDomain Native { get; }

            public NativeWorldState State { get; }

            public int Compound { get; }

            public IReadOnlyList<int> NativeMethods { get; }

            // Conformance case 9: gather.water, gather.berries, gather.wood, gather.stone, no subtasks.
            public static Pair CaseNine()
            {
                var gather = new CompoundTask("gather", "Gather");
                foreach (var name in new[] { "water", "berries", "wood", "stone" })
                {
                    gather.AddMethod(new Method("gather." + name, name, new Constraint[0], new ITask[0]));
                }

                return new Pair(gather, new (string, WorldValue)[] { ("forest_distance", 2) });
            }

            public void Dispose()
            {
                State.Dispose();
                Native.Dispose();
            }
        }

        private sealed class AddingStrategy : IMethodSelectionStrategy
        {
            public IReadOnlyList<Method> OrderMethods(CompoundTask task, IReadOnlyList<Method> feasibleMethods, int depth, IReadOnlyWorldState state)
            {
                return feasibleMethods.Concat(feasibleMethods.Take(1)).ToList();
            }
        }

        private sealed class NullStrategy : IMethodSelectionStrategy
        {
            public IReadOnlyList<Method> OrderMethods(CompoundTask task, IReadOnlyList<Method> feasibleMethods, int depth, IReadOnlyWorldState state)
            {
                return null;
            }
        }

        private sealed class NullEntryStrategy : IMethodSelectionStrategy
        {
            public IReadOnlyList<Method> OrderMethods(CompoundTask task, IReadOnlyList<Method> feasibleMethods, int depth, IReadOnlyWorldState state)
            {
                return new Method[] { feasibleMethods[0], null };
            }
        }

        private sealed class ThrowingStrategy : IMethodSelectionStrategy
        {
            public IReadOnlyList<Method> OrderMethods(CompoundTask task, IReadOnlyList<Method> feasibleMethods, int depth, IReadOnlyWorldState state)
            {
                throw new NotImplementedException("strategy failed for " + task.Id);
            }
        }

        // Reverses the order when the state holds "cost" > 2, and reads every other member of the view.
        private sealed class StateReadingStrategy : IMethodSelectionStrategy
        {
            public IReadOnlyList<Method> OrderMethods(CompoundTask task, IReadOnlyList<Method> feasibleMethods, int depth, IReadOnlyWorldState state)
            {
                var entries = string.Join(",", state.GetEntries().Select(e => e.Key + "=" + e.Value));
                var reverse = state.TryGetValue("cost", out var cost) && cost.AsInt() > 2 && entries == "cost=3,name=npc" && state.ContentEquals(state.Copy());
                return reverse ? feasibleMethods.Reverse().ToList() : feasibleMethods;
            }
        }
    }
}
