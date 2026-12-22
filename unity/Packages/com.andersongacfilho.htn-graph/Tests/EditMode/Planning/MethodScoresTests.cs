namespace HtnGraph.Tests.Planning
{
    using System;
    using System.Collections.Generic;
    using HtnGraph.Planning;
    using HtnGraph.World;
    using NUnit.Framework;

    /// <summary>Tests of the method score factory.</summary>
    public class MethodScoresTests
    {
        /// <summary>A constant score ignores the state.</summary>
        [Test]
        public void Constant_AnyState_ReturnsValue()
        {
            Assert.That(MethodScores.Constant(3.5)(new WorldState()), Is.EqualTo(3.5));
        }

        /// <summary>An Int reads as a double.</summary>
        [Test]
        public void FromKey_IntValue_ReturnsDouble()
        {
            Assert.That(MethodScores.FromKey("cost")(TestDomains.State(("cost", 2))), Is.EqualTo(2.0));
        }

        /// <summary>A Float reads as is.</summary>
        [Test]
        public void FromKey_FloatValue_ReturnsValue()
        {
            Assert.That(MethodScores.FromKey("cost")(TestDomains.State(("cost", 1.5))), Is.EqualTo(1.5));
        }

        /// <summary>An absent key fails.</summary>
        [Test]
        public void FromKey_MissingKey_ThrowsKeyNotFoundException()
        {
            Assert.That(
                () => MethodScores.FromKey("cost")(new WorldState()),
                Throws.TypeOf<KeyNotFoundException>().With.Message.EqualTo("Score key 'cost' is missing from the world state."));
        }

        /// <summary>A Bool value fails.</summary>
        [Test]
        public void FromKey_BoolValue_ThrowsWorldValueException()
        {
            Assert.Throws<WorldValueException>(() => MethodScores.FromKey("cost")(TestDomains.State(("cost", true))));
        }

        /// <summary>A blank key is rejected.</summary>
        [Test]
        public void FromKey_BlankKey_ThrowsArgumentException()
        {
            Assert.Throws<ArgumentException>(() => MethodScores.FromKey(" "));
        }
    }
}
