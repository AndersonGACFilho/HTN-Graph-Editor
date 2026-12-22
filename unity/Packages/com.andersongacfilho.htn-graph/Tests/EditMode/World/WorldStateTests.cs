namespace HtnGraph.Tests.World
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using HtnGraph.World;
    using NUnit.Framework;

    /// <summary>Tests of WorldState storage, copies, entries, equality, text and Version.</summary>
    public class WorldStateTests
    {
        /// <summary>A written key is present.</summary>
        [Test]
        public void Set_NewKey_ContainsKey()
        {
            var state = new WorldState();
            state.Set("ammo", 3);

            Assert.That(state.ContainsKey("ammo"), Is.True);
        }

        /// <summary>Writing an existing key replaces its value.</summary>
        [Test]
        public void Set_ExistingKey_OverwritesValue()
        {
            var state = new WorldState();
            state.Set("ammo", 3);
            state.Set("ammo", 2);

            Assert.That(state["ammo"], Is.EqualTo(WorldValue.FromInt(2)));
        }

        /// <summary>A null key is rejected.</summary>
        [Test]
        public void Set_NullKey_ThrowsArgumentNullException()
        {
            Assert.Throws<ArgumentNullException>(() => new WorldState().Set(null, 1));
        }

        /// <summary>The empty string is a valid key, as in the spec.</summary>
        [Test]
        public void Set_EmptyKey_IsAllowed()
        {
            var state = new WorldState();
            state.Set(string.Empty, true);

            Assert.That(state.ContainsKey(string.Empty), Is.True);
        }

        /// <summary>An absent key is reported as absent.</summary>
        [Test]
        public void TryGetValue_AbsentKey_ReturnsFalse()
        {
            Assert.That(new WorldState().TryGetValue("missing", out _), Is.False);
        }

        /// <summary>Keys are case-sensitive.</summary>
        [Test]
        public void ContainsKey_KeysDifferingInCase_AreDistinct()
        {
            var state = new WorldState();
            state.Set("Key", 1);

            Assert.That(state.ContainsKey("key"), Is.False);
        }

        /// <summary>Reading an absent key through the indexer fails with the key in the message.</summary>
        [Test]
        public void Indexer_AbsentKey_ThrowsKeyNotFoundException()
        {
            Assert.That(
                () => new WorldState()["missing"],
                Throws.TypeOf<KeyNotFoundException>().With.Message.EqualTo("World state has no key 'missing'"));
        }

        /// <summary>Duplicate keys in the constructor are rejected.</summary>
        [Test]
        public void Constructor_DuplicateKeys_ThrowsArgumentException()
        {
            var entries = new[]
            {
                new KeyValuePair<string, WorldValue>("a", 1),
                new KeyValuePair<string, WorldValue>("a", 2),
            };

            Assert.Throws<ArgumentException>(() => new WorldState(entries));
        }

        /// <summary>A copy is independent of the original.</summary>
        [Test]
        public void Copy_LaterWriteToCopy_LeavesOriginalUnchanged()
        {
            var state = new WorldState();
            state.Set("a", 1);
            var copy = state.Copy();
            copy.Set("a", 2);

            Assert.That(state["a"], Is.EqualTo(WorldValue.FromInt(1)));
        }

        /// <summary>A copy taken inside a trial holds the uncommitted values.</summary>
        [Test]
        public void Copy_DuringTrial_CopiesUncommittedValues()
        {
            var state = new WorldState();
            state.Set("a", 1);
            using (state.BeginTrial())
            {
                state.Set("a", 2);
                var copy = state.Copy();

                Assert.That(copy["a"], Is.EqualTo(WorldValue.FromInt(2)));
            }
        }

        /// <summary>A copy taken inside a trial has no open trial.</summary>
        [Test]
        public void Copy_DuringTrial_HasNoOpenTrial()
        {
            var state = new WorldState();
            using (state.BeginTrial())
            {
                Assert.That(state.Copy().TrialDepth, Is.EqualTo(0));
            }
        }

        /// <summary>Entries are listed in ordinal key order.</summary>
        [Test]
        public void GetEntries_UnorderedInsertion_ReturnsOrdinalOrder()
        {
            var state = new WorldState();
            state.Set("b", 1);
            state.Set("a", 1);
            state.Set("B", 1);

            Assert.That(state.GetEntries().Select(entry => entry.Key), Is.EqualTo(new[] { "B", "a", "b" }));
        }

        /// <summary>States with the same entries have equal contents.</summary>
        [Test]
        public void ContentEquals_SameEntries_IsTrue()
        {
            var first = new WorldState();
            first.Set("a", 1);
            var second = new WorldState();
            second.Set("a", 1);

            Assert.That(first.ContentEquals(second), Is.True);
        }

        /// <summary>Content equality is strict: 1 and 1.0 differ.</summary>
        [Test]
        public void ContentEquals_IntAndEqualFloat_IsFalse()
        {
            var first = new WorldState();
            first.Set("a", 1);
            var second = new WorldState();
            second.Set("a", 1.0);

            Assert.That(first.ContentEquals(second), Is.False);
        }

        /// <summary>The text lists keys in ordinal order.</summary>
        [Test]
        public void ToString_TwoKeys_ListsInOrdinalOrder()
        {
            var state = new WorldState();
            state.Set("b", true);
            state.Set("a", 1);

            Assert.That(state.ToString(), Is.EqualTo("WorldState(a: 1, b: true)"));
        }

        /// <summary>Every write increments the version, even with an unchanged value.</summary>
        [Test]
        public void Version_EachSet_Increments()
        {
            var state = new WorldState();
            state.Set("a", 1);
            state.Set("a", 1);

            Assert.That(state.Version, Is.EqualTo(2));
        }

        /// <summary>A rollback that undoes writes increments the version once.</summary>
        [Test]
        public void Version_RollbackWithWrites_IncrementsOnce()
        {
            var state = new WorldState();
            using (state.BeginTrial())
            {
                state.Set("a", 1);
                state.Set("b", 2);
            }

            Assert.That(state.Version, Is.EqualTo(3));
        }

        /// <summary>A rollback with nothing to undo leaves the version unchanged.</summary>
        [Test]
        public void Version_RollbackWithoutWrites_IsUnchanged()
        {
            var state = new WorldState();
            state.Set("a", 1);
            state.BeginTrial().Dispose();

            Assert.That(state.Version, Is.EqualTo(1));
        }

        /// <summary>A copy starts at version 0.</summary>
        [Test]
        public void Version_Copy_StartsAtZero()
        {
            var state = new WorldState();
            state.Set("a", 1);

            Assert.That(state.Copy().Version, Is.EqualTo(0));
        }
    }
}
