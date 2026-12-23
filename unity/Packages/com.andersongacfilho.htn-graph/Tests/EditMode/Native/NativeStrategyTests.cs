namespace HtnGraph.Tests.Native
{
    using System;
    using System.Collections.Generic;
    using HtnGraph.Domain;
    using HtnGraph.Native;
    using HtnGraph.Planning;
    using HtnGraph.World;
    using NUnit.Framework;

    /// <summary>Tests of the native strategy wrappers that have no C# core counterpart (#64).</summary>
    public class NativeStrategyTests
    {
        /// <summary>A disposed strategy refuses to order.</summary>
        [Test]
        public void OrderMethods_AfterDispose_ThrowsObjectDisposedException()
        {
            using var domain = Pick(out var compound, out var methods);
            using var state = new NativeWorldState(domain);
            var strategy = new NativeDepthFirstStrategy();
            strategy.Dispose();

            Assert.Throws<ObjectDisposedException>(() => strategy.OrderMethods(state, compound, methods, 0));
        }

        /// <summary>Disposing twice does nothing the second time.</summary>
        [Test]
        public void Dispose_Twice_DoesNotThrow()
        {
            var strategy = new NativeRandomStrategy(1);
            strategy.Dispose();

            Assert.DoesNotThrow(strategy.Dispose);
        }

        /// <summary>A method index outside the domain is an argument error.</summary>
        [Test]
        public void OrderMethods_MethodOutsideTheDomain_ThrowsArgumentException()
        {
            using var domain = Pick(out var compound, out _);
            using var state = new NativeWorldState(domain);
            using var strategy = new NativeDepthFirstStrategy();

            Assert.Throws<ArgumentException>(() => strategy.OrderMethods(state, compound, new[] { 99 }, 0));
        }

        /// <summary>A null state is rejected before the native call.</summary>
        [Test]
        public void OrderMethods_NullState_ThrowsArgumentNullException()
        {
            using var strategy = new NativeDepthFirstStrategy();

            Assert.That(() => strategy.OrderMethods(null, 0, new int[0], 0), Throws.ArgumentNullException.With.Property("ParamName").EqualTo("state"));
        }

        /// <summary>Before any call a random strategy has no draws.</summary>
        [Test]
        public void LastDraws_BeforeAnyCall_IsEmpty()
        {
            using var strategy = new NativeRandomStrategy(3);

            Assert.That(strategy.LastDraws, Is.Empty);
        }

        /// <summary>A failed call leaves no last scores.</summary>
        [Test]
        public void LastScores_AfterAFailedCall_IsEmpty()
        {
            using var domain = Pick(out var compound, out var methods);
            using var state = new NativeWorldState(domain);
            using var strategy = new NativeDeclaredHeuristicStrategy(new Dictionary<string, NativeMethodScore> { ["pick.m1"] = NativeMethodScores.FromKey("cost") });
            Assert.Catch(() => strategy.OrderMethods(state, compound, methods, 0));

            Assert.That(strategy.LastScores, Is.Empty);
        }

        /// <summary>A state view kept by a managed score throws once its call returned.</summary>
        [Test]
        public void StateView_KeptAfterItsCall_ThrowsInvalidOperationException()
        {
            using var domain = Pick(out var compound, out var methods);
            using var state = new NativeWorldState(domain);
            IReadOnlyWorldState kept = null;
            using var strategy = new NativeDeclaredHeuristicStrategy(new Dictionary<string, NativeMethodScore>
            {
                ["pick.m0"] = NativeMethodScores.Custom(view =>
                {
                    kept = view;
                    return 0;
                }),
            });
            strategy.OrderMethods(state, compound, methods, 0);

            Assert.Throws<InvalidOperationException>(() => _ = kept.Count);
        }

        /// <summary>A bridged strategy's exception is rethrown as the same object.</summary>
        [Test]
        public void OrderMethods_BridgedStrategyThrows_RethrowsTheSameException()
        {
            using var domain = Pick(out var compound, out var methods);
            using var state = new NativeWorldState(domain);
            var thrown = new FormatException("strategy failed");
            using var strategy = new NativeStrategyBridge(new ThrowingStrategy(thrown), Managed());

            Assert.That(Assert.Catch(() => strategy.OrderMethods(state, compound, methods, 0)), Is.SameAs(thrown));
        }

        /// <summary>A bridge needs a managed domain that holds the native methods.</summary>
        [Test]
        public void OrderMethods_ManagedDomainWithoutTheMethod_ThrowsInvalidOperationException()
        {
            using var domain = Pick(out var compound, out var methods);
            using var state = new NativeWorldState(domain);
            var other = new CompoundTask("pick", "Pick");
            using var strategy = new NativeStrategyBridge(new DepthFirstStrategy(), new HtnGraph.Domain.Domain("test", "Test", new[] { other }));

            Assert.That(
                () => strategy.OrderMethods(state, compound, methods, 0),
                Throws.InvalidOperationException.With.Message.EqualTo("Method 'pick.m0' of the native domain is not in the managed domain."));
        }

        /// <summary>A null strategy is rejected.</summary>
        [Test]
        public void Bridge_NullStrategy_ThrowsArgumentNullException()
        {
            Assert.That(() => new NativeStrategyBridge(null, Managed()), Throws.ArgumentNullException.With.Property("ParamName").EqualTo("strategy"));
        }

        /// <summary>A null score delegate is rejected by the factory.</summary>
        [Test]
        public void Custom_NullScore_ThrowsArgumentNullException()
        {
            Assert.That(() => NativeMethodScores.Custom(null), Throws.ArgumentNullException.With.Property("ParamName").EqualTo("score"));
        }

        private static NativeDomain Pick(out int compound, out IReadOnlyList<int> methods)
        {
            NativeDomain domain;
            using (var builder = new NativeDomainBuilder("Test", "test"))
            {
                builder.InternKey("cost");
                var pick = builder.Compound("Pick", "pick");
                pick.Method("M0", "pick.m0").Action("Step 0", "step0");
                pick.Method("M1", "pick.m1").Action("Step 1", "step1");
                domain = builder.Build();
            }

            domain.TryGetCompound("pick", out compound);
            domain.TryGetMethod("pick.m0", out var first);
            domain.TryGetMethod("pick.m1", out var second);
            methods = new[] { first, second };
            return domain;
        }

        private static HtnGraph.Domain.Domain Managed()
        {
            return new HtnGraph.Domain.Domain("test", "Test", new[] { HtnGraph.Tests.Planning.TestDomains.CompoundWithMethods(2) });
        }

        private sealed class ThrowingStrategy : IMethodSelectionStrategy
        {
            private readonly Exception _exception;

            public ThrowingStrategy(Exception exception)
            {
                _exception = exception;
            }

            public IReadOnlyList<Method> OrderMethods(CompoundTask task, IReadOnlyList<Method> feasibleMethods, int depth, IReadOnlyWorldState state)
            {
                throw _exception;
            }
        }
    }
}
