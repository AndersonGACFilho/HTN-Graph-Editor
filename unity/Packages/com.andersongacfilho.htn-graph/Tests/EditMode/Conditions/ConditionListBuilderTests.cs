namespace HtnGraph.Tests.Conditions
{
    using System;
    using System.Linq;
    using HtnGraph.Conditions;
    using HtnGraph.World;
    using NUnit.Framework;

    /// <summary>Tests of the fluent condition builder, one method per operator.</summary>
    public class ConditionListBuilderTests
    {
        /// <summary>Is adds "=".</summary>
        [Test]
        public void Is_Called_AddsEqualCondition()
        {
            Assert.That(Single(b => b.Is("a", 1)).Operator, Is.EqualTo(ConditionOperator.Equal));
        }

        /// <summary>IsNot adds "!=".</summary>
        [Test]
        public void IsNot_Called_AddsNotEqualCondition()
        {
            Assert.That(Single(b => b.IsNot("a", 1)).Operator, Is.EqualTo(ConditionOperator.NotEqual));
        }

        /// <summary>Greater adds "&gt;".</summary>
        [Test]
        public void Greater_Called_AddsGreaterCondition()
        {
            Assert.That(Single(b => b.Greater("a", 1)).Operator, Is.EqualTo(ConditionOperator.Greater));
        }

        /// <summary>Less adds "&lt;".</summary>
        [Test]
        public void Less_Called_AddsLessCondition()
        {
            Assert.That(Single(b => b.Less("a", 1)).Operator, Is.EqualTo(ConditionOperator.Less));
        }

        /// <summary>GreaterOrEqual adds "&gt;=".</summary>
        [Test]
        public void GreaterOrEqual_Called_AddsGreaterOrEqualCondition()
        {
            Assert.That(Single(b => b.GreaterOrEqual("a", 1)).Operator, Is.EqualTo(ConditionOperator.GreaterOrEqual));
        }

        /// <summary>LessOrEqual adds "&lt;=".</summary>
        [Test]
        public void LessOrEqual_Called_AddsLessOrEqualCondition()
        {
            Assert.That(Single(b => b.LessOrEqual("a", 1)).Operator, Is.EqualTo(ConditionOperator.LessOrEqual));
        }

        /// <summary>Validation errors surface at the faulty call.</summary>
        [Test]
        public void Greater_BoolValue_ThrowsWorldValueException()
        {
            Assert.Throws<WorldValueException>(() => new ConditionListBuilder().Greater("a", true));
        }

        /// <summary>A null condition is rejected.</summary>
        [Test]
        public void AddCondition_Null_ThrowsArgumentNullException()
        {
            Assert.Throws<ArgumentNullException>(() => new ConditionListBuilder().AddCondition(null));
        }

        /// <summary>A snapshot does not change with later additions.</summary>
        [Test]
        public void ToList_LaterAddition_DoesNotChangeSnapshot()
        {
            var builder = new ConditionListBuilder().Is("a", 1);
            var snapshot = builder.ToList();
            builder.Is("b", 2);

            Assert.That(snapshot.Count, Is.EqualTo(1));
        }

        private static Condition Single(Action<ConditionListBuilder> add)
        {
            var builder = new ConditionListBuilder();
            add(builder);
            return builder.ToList().Single();
        }
    }
}
