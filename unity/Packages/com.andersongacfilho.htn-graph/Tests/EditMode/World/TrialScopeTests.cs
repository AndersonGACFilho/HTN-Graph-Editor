namespace HtnGraph.Tests.World
{
    using System;
    using HtnGraph.World;
    using NUnit.Framework;
    using UnityEngine.TestTools.Constraints;
    using Is = UnityEngine.TestTools.Constraints.Is;

    /// <summary>Tests of nested trials: rollback, commit, ordering and allocation.</summary>
    public class TrialScopeTests
    {
        /// <summary>Rollback restores an overwritten value.</summary>
        [Test]
        public void Dispose_Uncommitted_RestoresOverwrittenValue()
        {
            var state = StateWith("a", 1);
            using (state.BeginTrial())
            {
                state.Set("a", 2);
            }

            Assert.That(state["a"], Is.EqualTo(WorldValue.FromInt(1)));
        }

        /// <summary>Rollback removes a key created inside the trial.</summary>
        [Test]
        public void Dispose_Uncommitted_RemovesCreatedKey()
        {
            var state = new WorldState();
            using (state.BeginTrial())
            {
                state.Set("b", true);
            }

            Assert.That(state.ContainsKey("b"), Is.False);
        }

        /// <summary>A committed trial keeps its writes.</summary>
        [Test]
        public void Dispose_Committed_KeepsWrites()
        {
            var state = StateWith("a", 1);
            using (var trial = state.BeginTrial())
            {
                state.Set("a", 2);
                trial.Commit();
            }

            Assert.That(state["a"], Is.EqualTo(WorldValue.FromInt(2)));
        }

        /// <summary>Writing a key twice and rolling back restores the value from before the trial.</summary>
        [Test]
        public void Dispose_SameKeyWrittenTwice_RestoresValueBeforeTrial()
        {
            var state = StateWith("a", 1);
            using (state.BeginTrial())
            {
                state.Set("a", 2);
                state.Set("a", 3);
            }

            Assert.That(state["a"], Is.EqualTo(WorldValue.FromInt(1)));
        }

        /// <summary>The worked example: an uncommitted outer trial undoes a committed inner one.</summary>
        [Test]
        public void Dispose_OuterUncommittedAfterInnerCommitted_UndoesInnerWrites()
        {
            var state = StateWith("a", 1);
            var outer = state.BeginTrial();
            state.Set("a", 2);
            var inner = state.BeginTrial();
            state.Set("b", true);
            inner.Commit();
            inner.Dispose();
            outer.Dispose();

            Assert.That(state.ContentEquals(StateWith("a", 1)), Is.True);
        }

        /// <summary>An uncommitted inner trial inside a committed outer one keeps only the outer writes.</summary>
        [Test]
        public void Dispose_InnerUncommittedOuterCommitted_KeepsOnlyOuterWrites()
        {
            var state = new WorldState();
            var outer = state.BeginTrial();
            state.Set("a", 2);
            var inner = state.BeginTrial();
            state.Set("b", true);
            inner.Dispose();
            outer.Commit();
            outer.Dispose();

            Assert.That(state.ContentEquals(StateWith("a", 2)), Is.True);
        }

        /// <summary>An exception inside a using trial rolls it back.</summary>
        [Test]
        public void Dispose_ExceptionInsideUsing_RollsBack()
        {
            var state = StateWith("a", 1);
            try
            {
                using (state.BeginTrial())
                {
                    state.Set("a", 2);
                    throw new InvalidOperationException("boom");
                }
            }
            catch (InvalidOperationException)
            {
            }

            Assert.That(state["a"], Is.EqualTo(WorldValue.FromInt(1)));
        }

        /// <summary>Disposing a closed trial does nothing.</summary>
        [Test]
        public void Dispose_Twice_IsNoOp()
        {
            var state = new WorldState();
            var trial = state.BeginTrial();
            trial.Dispose();
            state.Set("a", 1);
            trial.Dispose();

            Assert.That(state.ContainsKey("a"), Is.True);
        }

        /// <summary>Disposing an outer trial while an inner one is open fails.</summary>
        [Test]
        public void Dispose_OuterWhileInnerOpen_ThrowsInvalidOperationException()
        {
            var state = new WorldState();
            var outer = state.BeginTrial();
            state.BeginTrial();

            Assert.That(
                () => outer.Dispose(),
                Throws.InvalidOperationException.With.Message
                    .EqualTo("Trials must be disposed in reverse order of creation"));
        }

        /// <summary>The failed out-of-order dispose changes nothing.</summary>
        [Test]
        public void Dispose_OuterWhileInnerOpen_LeavesStateUnchanged()
        {
            var state = new WorldState();
            var outer = state.BeginTrial();
            state.Set("a", 1);
            state.BeginTrial();
            try
            {
                outer.Dispose();
            }
            catch (InvalidOperationException)
            {
            }

            Assert.That(state.TrialDepth, Is.EqualTo(2));
        }

        /// <summary>Disposing a default handle does nothing.</summary>
        [Test]
        public void Dispose_DefaultHandle_IsNoOp()
        {
            Assert.DoesNotThrow(() => default(TrialScope).Dispose());
        }

        /// <summary>Committing a disposed trial fails.</summary>
        [Test]
        public void Commit_AfterDispose_ThrowsInvalidOperationException()
        {
            var trial = new WorldState().BeginTrial();
            trial.Dispose();

            Assert.Throws<InvalidOperationException>(() => trial.Commit());
        }

        /// <summary>Committing a default handle fails.</summary>
        [Test]
        public void Commit_DefaultHandle_ThrowsInvalidOperationException()
        {
            Assert.Throws<InvalidOperationException>(() => default(TrialScope).Commit());
        }

        /// <summary>Committing twice still keeps the writes.</summary>
        [Test]
        public void Commit_Twice_KeepsWrites()
        {
            var state = new WorldState();
            var trial = state.BeginTrial();
            state.Set("a", 1);
            trial.Commit();
            trial.Commit();
            trial.Dispose();

            Assert.That(state.ContainsKey("a"), Is.True);
        }

        /// <summary>A write made before a trial is not undone by its rollback.</summary>
        [Test]
        public void Set_OutsideTrial_IsNotRolledBackByLaterTrial()
        {
            var state = new WorldState();
            state.Set("a", 1);
            using (state.BeginTrial())
            {
                state.Set("b", 2);
            }

            Assert.That(state.ContentEquals(StateWith("a", 1)), Is.True);
        }

        /// <summary>Two nested trials give depth 2.</summary>
        [Test]
        public void TrialDepth_TwoNestedTrials_IsTwo()
        {
            var state = new WorldState();
            state.BeginTrial();
            state.BeginTrial();

            Assert.That(state.TrialDepth, Is.EqualTo(2));
        }

        /// <summary>A disposed handle reports itself closed.</summary>
        [Test]
        public void IsOpen_AfterDispose_IsFalse()
        {
            var trial = new WorldState().BeginTrial();
            trial.Dispose();

            Assert.That(trial.IsOpen, Is.False);
        }

        /// <summary>After warm-up, a nested begin, set, commit and dispose cycle allocates nothing.</summary>
        [Test]
        public void TrialCycle_AfterWarmUp_DoesNotAllocate()
        {
            var state = StateWith("a", 1);
            Cycle(state);

            Assert.That(() => Cycle(state), Is.Not.AllocatingGCMemory());
        }

        private static WorldState StateWith(string key, WorldValue value)
        {
            var state = new WorldState();
            state.Set(key, value);
            return state;
        }

        private static void Cycle(WorldState state)
        {
            var outer = state.BeginTrial();
            state.Set("a", 2);
            var inner = state.BeginTrial();
            state.Set("a", 3);
            inner.Commit();
            inner.Dispose();
            outer.Dispose();
        }
    }
}
