namespace HtnGraph.Tests.Conformance
{
    using System.Collections.Generic;
    using System.Globalization;
    using System.Threading;
    using NUnit.Framework;

    /// <summary>Tests of the canonical JSON used to compare results.</summary>
    public class ScenarioResultSerializerTests
    {
        /// <summary>Two equal results serialize to identical text.</summary>
        [Test]
        public void Serialize_EqualResults_ProduceEqualText()
        {
            var first = ScenarioResultSerializer.Serialize(SampleResult());
            var second = ScenarioResultSerializer.Serialize(SampleResult());

            Assert.That(first, Is.EqualTo(second));
        }

        /// <summary>Floats are rounded to six decimals.</summary>
        [Test]
        public void Serialize_FloatValue_RoundsToSixDecimals()
        {
            var text = ScenarioResultSerializer.Serialize(new ExpectedMethodReturn { Value = 0.1234567 });

            Assert.That(text, Does.Contain("0.123457"));
        }

        /// <summary>The decimal separator is a dot under a culture that uses a comma.</summary>
        [Test]
        public void Serialize_UnderPortugueseCulture_UsesDotDecimalSeparator()
        {
            var previous = Thread.CurrentThread.CurrentCulture;
            string text;
            try
            {
                Thread.CurrentThread.CurrentCulture = new CultureInfo("pt-BR");
                text = ScenarioResultSerializer.Serialize(new ExpectedMethodReturn { Value = 1.5 });
            }
            finally
            {
                Thread.CurrentThread.CurrentCulture = previous;
            }

            Assert.That(text, Does.Contain("\"value\": 1.5,"));
        }

        /// <summary>A missing violation is written as null.</summary>
        [Test]
        public void Serialize_NullViolation_WritesNull()
        {
            var text = ScenarioResultSerializer.Serialize(new ExpectedTick { Violation = null });

            Assert.That(text, Does.Contain("\"violation\": null"));
        }

        private static ScenarioResult SampleResult()
        {
            return new ScenarioResult
            {
                End = "goal",
                Ticks = 1,
                Succeeded = true,
                Plans = new List<List<ExpectedDecomposition>>(),
                PlanStats = new List<ExpectedPlanStats>(),
                Cost = new ExpectedPlanningCost { PlansBuilt = 1 },
                TickLog = new List<ExpectedTick> { new ExpectedTick { Tick = 1, Task = "do_work" } },
            };
        }
    }
}
