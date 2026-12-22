namespace HtnGraph.Tests.Preferences
{
    using System;
    using System.Collections.Generic;
    using HtnGraph.Conditions;
    using HtnGraph.Preferences;
    using NUnit.Framework;

    /// <summary>Tests of conditions on external signals.</summary>
    public class SignalConditionTests
    {
        /// <summary>An absent signal fails.</summary>
        [Test]
        public void IsSatisfied_SignalAbsent_ReturnsFalse()
        {
            Assert.That(new SignalCondition("difficulty", ConditionOperator.LessOrEqual, 5).IsSatisfied(new Dictionary<string, double>()), Is.False);
        }

        /// <summary>Equality compares exactly.</summary>
        [Test]
        public void IsSatisfied_EqualExactValue_ReturnsTrue()
        {
            Assert.That(new SignalCondition("difficulty", ConditionOperator.Equal, 2.5).IsSatisfied(new Dictionary<string, double> { ["difficulty"] = 2.5 }), Is.True);
        }

        /// <summary>NaN is rejected.</summary>
        [Test]
        public void Constructor_NaNValue_ThrowsArgumentException()
        {
            Assert.That(
                () => new SignalCondition("difficulty", ConditionOperator.Equal, double.NaN),
                Throws.ArgumentException.With.Message.StartsWith("Signal 'difficulty' must be finite, got NaN."));
        }
    }
}
