namespace HtnGraph.Tests.Native
{
    using System;
    using HtnGraph.Native;
    using HtnGraph.World;
    using NUnit.Framework;

    /// <summary>Tests of the native world state wrapper: values, strings, trials, copies and text.</summary>
    public class NativeWorldStateTests
    {
        /// <summary>A Float written is read back with its kind and payload.</summary>
        [Test]
        public void Set_Float_TryGetReturnsIt()
        {
            using var domain = new NativeDomain();
            var key = domain.InternKey("speed");
            using var state = new NativeWorldState(domain);
            state.Set(key, WorldValue.FromFloat(2.5));
            state.TryGet(key, out var value);

            Assert.That(value, Is.EqualTo(WorldValue.FromFloat(2.5)));
        }

        /// <summary>A key never written is missing.</summary>
        [Test]
        public void TryGet_KeyNeverWritten_ReturnsFalse()
        {
            using var domain = new NativeDomain();
            var key = domain.InternKey("speed");
            using var state = new NativeWorldState(domain);

            Assert.That(state.TryGet(key, out _), Is.False);
        }

        /// <summary>A String the domain never interned is kept by the state and read back.</summary>
        [Test]
        public void Set_RuntimeString_TryGetReturnsIt()
        {
            using var domain = new NativeDomain();
            var key = domain.InternKey("name");
            using var state = new NativeWorldState(domain);
            state.Set(key, WorldValue.FromString("bob é"));
            state.TryGet(key, out var value);

            Assert.That(value, Is.EqualTo(WorldValue.FromString("bob é")));
        }

        /// <summary>A key id the domain never interned is rejected.</summary>
        [Test]
        public void Set_UnknownKey_ThrowsArgumentOutOfRange()
        {
            using var domain = new NativeDomain();
            using var state = new NativeWorldState(domain);

            Assert.That(() => state.Set(3, WorldValue.FromInt(1)), Throws.TypeOf<ArgumentOutOfRangeException>());
        }

        /// <summary>A String written at an unknown key id is rejected the same way.</summary>
        [Test]
        public void Set_StringAtUnknownKey_ThrowsArgumentOutOfRange()
        {
            using var domain = new NativeDomain();
            using var state = new NativeWorldState(domain);

            Assert.That(() => state.Set(3, WorldValue.FromString("x")), Throws.TypeOf<ArgumentOutOfRangeException>());
        }

        /// <summary>Disposing an uncommitted trial restores the value written before it.</summary>
        [Test]
        public void Dispose_Uncommitted_RestoresOverwrittenValue()
        {
            using var domain = new NativeDomain();
            var key = domain.InternKey("a");
            using var state = new NativeWorldState(domain);
            state.Set(key, WorldValue.FromInt(1));
            using (state.BeginTrial())
            {
                state.Set(key, WorldValue.FromInt(2));
            }

            state.TryGet(key, out var value);
            Assert.That(value, Is.EqualTo(WorldValue.FromInt(1)));
        }

        /// <summary>A committed inner trial is undone by the outer trial's rollback (#8 worked example).</summary>
        [Test]
        public void Dispose_OuterUncommittedAfterInnerCommitted_UndoesInnerWrites()
        {
            using var domain = new NativeDomain();
            var a = domain.InternKey("a");
            var b = domain.InternKey("b");
            using var state = new NativeWorldState(domain);
            state.Set(a, WorldValue.FromInt(1));
            var outer = state.BeginTrial();
            state.Set(a, WorldValue.FromInt(2));
            var inner = state.BeginTrial();
            state.Set(b, WorldValue.FromBool(true));
            inner.Commit();
            inner.Dispose();
            outer.Dispose();

            Assert.That(state.ToString(), Is.EqualTo("WorldState(a: 1)"));
        }

        /// <summary>Closing an outer trial first throws the C# core's exception and message.</summary>
        [Test]
        public void Dispose_OuterWhileInnerOpen_ThrowsTheCoreMessage()
        {
            using var domain = new NativeDomain();
            using var state = new NativeWorldState(domain);
            var outer = state.BeginTrial();
            state.BeginTrial();
            var expected = MessageOf(() =>
            {
                var managed = new WorldState();
                var managedOuter = managed.BeginTrial();
                managed.BeginTrial();
                managedOuter.Dispose();
            });

            Assert.That(() => outer.Dispose(), Throws.InvalidOperationException.With.Message.EqualTo(expected));
        }

        /// <summary>Committing a closed trial throws the C# core's exception and message.</summary>
        [Test]
        public void Commit_AfterDispose_ThrowsTheCoreMessage()
        {
            using var domain = new NativeDomain();
            using var state = new NativeWorldState(domain);
            var trial = state.BeginTrial();
            trial.Dispose();
            var expected = MessageOf(() =>
            {
                var managed = new WorldState().BeginTrial();
                managed.Dispose();
                managed.Commit();
            });

            Assert.That(() => trial.Commit(), Throws.InvalidOperationException.With.Message.EqualTo(expected));
        }

        /// <summary>A disposed trial is no longer open.</summary>
        [Test]
        public void IsOpen_AfterDispose_IsFalse()
        {
            using var domain = new NativeDomain();
            using var state = new NativeWorldState(domain);
            var trial = state.BeginTrial();
            trial.Dispose();

            Assert.That(trial.IsOpen, Is.False);
        }

        /// <summary>Two writes and one rollback count three versions, as in the C# core.</summary>
        [Test]
        public void Version_RollbackWithWrites_IncrementsOnce()
        {
            using var domain = new NativeDomain();
            var a = domain.InternKey("a");
            var b = domain.InternKey("b");
            using var state = new NativeWorldState(domain);
            using (state.BeginTrial())
            {
                state.Set(a, WorldValue.FromInt(1));
                state.Set(b, WorldValue.FromInt(2));
            }

            Assert.That(state.Version, Is.EqualTo(3));
        }

        /// <summary>A copy keeps the state's run-time strings.</summary>
        [Test]
        public void Copy_RuntimeString_KeepsTheText()
        {
            using var domain = new NativeDomain();
            var key = domain.InternKey("name");
            using var state = new NativeWorldState(domain);
            state.Set(key, WorldValue.FromString("bob"));
            using var copy = state.Copy();
            copy.TryGet(key, out var value);

            Assert.That(value, Is.EqualTo(WorldValue.FromString("bob")));
        }

        /// <summary>A copy has no open trial and starts at version 0.</summary>
        [Test]
        public void Copy_DuringTrial_HasNoOpenTrialAndVersionZero()
        {
            using var domain = new NativeDomain();
            var key = domain.InternKey("a");
            using var state = new NativeWorldState(domain);
            using (state.BeginTrial())
            {
                state.Set(key, WorldValue.FromInt(2));
                using var copy = state.Copy();

                Assert.That(copy.TrialDepth + copy.Version, Is.EqualTo(0));
            }
        }

        /// <summary>The text of the native state is the C# state's text for the same entries.</summary>
        [Test]
        public void ToString_MixedValues_MatchesTheCSharpState()
        {
            using var domain = new NativeDomain();
            var keys = new[] { "b", "a", "B", "speed", "name" };
            var values = new[]
            {
                WorldValue.FromBool(true), WorldValue.FromInt(-3), WorldValue.FromFloat(2.0),
                WorldValue.FromFloat(1.0 / 3.0), WorldValue.FromString("guard"),
            };
            var ids = new int[keys.Length];
            for (var i = 0; i < keys.Length; i++)
            {
                ids[i] = domain.InternKey(keys[i]);
            }

            using var state = new NativeWorldState(domain);
            var managed = new WorldState();
            for (var i = 0; i < keys.Length; i++)
            {
                state.Set(ids[i], values[i]);
                managed.Set(keys[i], values[i]);
            }

            Assert.That(state.ToString(), Is.EqualTo(managed.ToString()));
        }

        /// <summary>The count of present keys follows writes.</summary>
        [Test]
        public void Count_TwoKeysWritten_IsTwo()
        {
            using var domain = new NativeDomain();
            var a = domain.InternKey("a");
            var b = domain.InternKey("b");
            domain.InternKey("c");
            using var state = new NativeWorldState(domain);
            state.Set(a, WorldValue.FromInt(1));
            state.Set(b, WorldValue.FromInt(1));

            Assert.That(state.Count, Is.EqualTo(2));
        }

        private static string MessageOf(Action call)
        {
            try
            {
                call();
            }
            catch (Exception exception)
            {
                return exception.Message;
            }

            return null;
        }
    }
}
