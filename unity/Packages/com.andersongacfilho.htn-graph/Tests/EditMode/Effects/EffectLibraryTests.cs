namespace HtnGraph.Tests.Effects
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using HtnGraph.Effects;
    using NUnit.Framework;

    /// <summary>Tests of the effect set library addressed by name.</summary>
    public class EffectLibraryTests
    {
        /// <summary>Two sets with the same name are rejected.</summary>
        [Test]
        public void Constructor_DuplicateName_ThrowsArgumentException()
        {
            var sets = new[] { new EffectSet("Shoot", EffectType.PlanOnly), new EffectSet("Shoot", EffectType.PlanAndExecute) };

            Assert.Throws<ArgumentException>(() => new EffectLibrary(sets));
        }

        /// <summary>A known name finds its set.</summary>
        [Test]
        public void TryGet_KnownName_ReturnsSet()
        {
            var set = new EffectSet("Shoot", EffectType.PlanOnly);
            new EffectLibrary(new[] { set }).TryGet("Shoot", out var found);

            Assert.That(found, Is.SameAs(set));
        }

        /// <summary>An unknown name fails with the name in the message.</summary>
        [Test]
        public void Get_UnknownName_ThrowsKeyNotFoundException()
        {
            Assert.That(
                () => EffectLibrary.Empty.Get("Shoot"),
                Throws.TypeOf<KeyNotFoundException>().With.Message.EqualTo("No effect set named 'Shoot'"));
        }

        /// <summary>The library keeps the order given.</summary>
        [Test]
        public void EffectSets_AfterConstruction_KeepGivenOrder()
        {
            var library = new EffectLibrary(new[] { new EffectSet("Zeta", EffectType.PlanOnly), new EffectSet("Alpha", EffectType.PlanOnly) });

            Assert.That(library.EffectSets.Select(set => set.Name), Is.EqualTo(new[] { "Zeta", "Alpha" }));
        }

        /// <summary>The empty library has no set.</summary>
        [Test]
        public void Empty_Count_IsZero()
        {
            Assert.That(EffectLibrary.Empty.Count, Is.EqualTo(0));
        }
    }
}
