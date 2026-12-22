namespace HtnGraph.Tests.Domain
{
    using System;
    using HtnGraph.Domain;
    using NUnit.Framework;

    /// <summary>Tests of the stable ID grammar and helpers.</summary>
    public class StableIdTests
    {
        /// <summary>Lowercase letters with an underscore form a segment.</summary>
        [Test]
        public void IsValidSegment_LowercaseWithUnderscore_IsTrue()
        {
            Assert.That(StableId.IsValidSegment("acquire_key"), Is.True);
        }

        /// <summary>A segment cannot start with a digit.</summary>
        [Test]
        public void IsValidSegment_LeadingDigit_IsFalse()
        {
            Assert.That(StableId.IsValidSegment("2nd"), Is.False);
        }

        /// <summary>combat/attack is a task ID.</summary>
        [Test]
        public void IsValidTaskId_QualifiedPath_IsTrue()
        {
            Assert.That(StableId.IsValidTaskId("combat/attack"), Is.True);
        }

        /// <summary>The spec's namespace.method format is a method ID.</summary>
        [Test]
        public void IsValidMethodId_SpecFormat_IsTrue()
        {
            Assert.That(StableId.IsValidMethodId("ensure_has_key.acquire_key"), Is.True);
        }

        /// <summary>combat/attack.shoot is a method ID.</summary>
        [Test]
        public void IsValidMethodId_Qualified_IsTrue()
        {
            Assert.That(StableId.IsValidMethodId("combat/attack.shoot"), Is.True);
        }

        /// <summary>Uppercase letters are not allowed.</summary>
        [Test]
        public void IsValidMethodId_Uppercase_IsFalse()
        {
            Assert.That(StableId.IsValidMethodId("Attack.Fire"), Is.False);
        }

        /// <summary>A method ID needs a dot.</summary>
        [Test]
        public void IsValidMethodId_NoDot_IsFalse()
        {
            Assert.That(StableId.IsValidMethodId("attack"), Is.False);
        }

        /// <summary>"Get C" becomes get_c.</summary>
        [Test]
        public void FromName_TwoWords_JoinsWithUnderscore()
        {
            Assert.That(StableId.FromName("Get C"), Is.EqualTo("get_c"));
        }

        /// <summary>"Já tem A e B" becomes ja_tem_a_e_b.</summary>
        [Test]
        public void FromName_Accents_RemovesDiacritics()
        {
            Assert.That(StableId.FromName("Já tem A e B"), Is.EqualTo("ja_tem_a_e_b"));
        }

        /// <summary>"Atacar!" becomes atacar.</summary>
        [Test]
        public void FromName_Punctuation_Trimmed()
        {
            Assert.That(StableId.FromName("Atacar!"), Is.EqualTo("atacar"));
        }

        /// <summary>"Ensure  door-open" becomes ensure_door_open.</summary>
        [Test]
        public void FromName_RunOfSeparators_CollapsesToOneUnderscore()
        {
            Assert.That(StableId.FromName("Ensure  door-open"), Is.EqualTo("ensure_door_open"));
        }

        /// <summary>"2nd try" has no valid segment.</summary>
        [Test]
        public void FromName_LeadingDigit_ThrowsArgumentException()
        {
            Assert.Throws<ArgumentException>(() => StableId.FromName("2nd try"));
        }

        /// <summary>"!!!" has no valid segment.</summary>
        [Test]
        public void FromName_OnlySymbols_ThrowsArgumentException()
        {
            Assert.Throws<ArgumentException>(() => StableId.FromName("!!!"));
        }

        /// <summary>Qualifying a method ID prefixes it with a slash path.</summary>
        [Test]
        public void Qualify_MethodId_PrefixesWithSlash()
        {
            Assert.That(StableId.Qualify("combat", "attack.shoot"), Is.EqualTo("combat/attack.shoot"));
        }

        /// <summary>The prefix must be a task ID.</summary>
        [Test]
        public void Qualify_InvalidPrefix_ThrowsArgumentException()
        {
            Assert.Throws<ArgumentException>(() => StableId.Qualify("Combat", "attack.shoot"));
        }
    }
}
