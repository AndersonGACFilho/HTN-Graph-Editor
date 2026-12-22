namespace HtnGraph.Tests.Cost
{
    using HtnGraph.Cost;
    using NUnit.Framework;
    using static CostTestData;

    /// <summary>Tests of the fixed-scale calibration.</summary>
    public class ObjectiveScaleCalibratorTests
    {
        private static ObjectiveSet Objectives()
        {
            return new ObjectiveSet(new IObjective[] { new DeltaObjective("time", "t", 1), new DeltaObjective("risk", "r", 1) });
        }

        /// <summary>The scale is the largest absolute cost observed.</summary>
        [Test]
        public void BuildScaledSet_ObservedMagnitudes_UsesLargestAbsoluteValue()
        {
            var calibrator = new ObjectiveScaleCalibrator(Objectives());
            calibrator.Observe(State(("t", 0), ("r", 0)), State(("t", 2), ("r", 0)));
            calibrator.Observe(State(("t", 0), ("r", 0)), State(("t", -5), ("r", 0)));

            Assert.That(((ScaledObjective)calibrator.BuildScaledSet()[0]).Scale, Is.EqualTo(5.0));
        }

        /// <summary>An objective never seen non-zero gets scale 1.</summary>
        [Test]
        public void BuildScaledSet_UnobservedObjective_UsesScaleOne()
        {
            var calibrator = new ObjectiveScaleCalibrator(Objectives());
            calibrator.Observe(State(("t", 0), ("r", 0)), State(("t", 2), ("r", 0)));

            Assert.That(((ScaledObjective)calibrator.BuildScaledSet()[1]).Scale, Is.EqualTo(ObjectiveScaleCalibrator.UnobservedScale));
        }

        /// <summary>A later transition worse than every observed one exceeds 1 and is not clipped.</summary>
        [Test]
        public void BuildScaledSet_LaterWorseTransition_IsNotClipped()
        {
            var calibrator = new ObjectiveScaleCalibrator(Objectives());
            calibrator.Observe(State(("t", 0), ("r", 0)), State(("t", 2), ("r", 0)));

            Assert.That(calibrator.BuildScaledSet().Measure(State(("t", 0), ("r", 0)), State(("t", 6), ("r", 0)))[0], Is.EqualTo(3.0));
        }
    }
}
