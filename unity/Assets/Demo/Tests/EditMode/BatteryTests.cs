namespace HtnGraph.Demo.Tests
{
    using HtnGraph.Demo.Mechanics;
    using NUnit.Framework;

    /// <summary>Tests of the robot battery.</summary>
    public class BatteryTests
    {
        private readonly DemoTestObjects _objects = new DemoTestObjects();

        /// <summary>Destroys the test objects.</summary>
        [TearDown]
        public void TearDown()
        {
            _objects.DestroyAll();
        }

        /// <summary>Moving for one second removes 0.02.</summary>
        [Test]
        public void Drain_MovingOneSecond_LosesTwoHundredths()
        {
            var battery = _objects.Add<Battery>("Robot");
            battery.Drain(1f, 1f);

            Assert.That(battery.Level, Is.EqualTo(0.98f).Within(1e-6f));
        }

        /// <summary>Idling for one second removes 0.005.</summary>
        [Test]
        public void Drain_IdleOneSecond_LosesFiveThousandths()
        {
            var battery = _objects.Add<Battery>("Robot");
            battery.Drain(1f, 0f);

            Assert.That(battery.Level, Is.EqualTo(0.995f).Within(1e-6f));
        }

        /// <summary>Charging past full clamps to 1.</summary>
        [Test]
        public void Charge_AboveFull_ClampsToOne()
        {
            var battery = _objects.Add<Battery>("Robot");
            battery.Charge(5f);

            Assert.That(battery.Level, Is.EqualTo(1f));
        }

        /// <summary>A quarter of charge is low.</summary>
        [Test]
        public void IsLow_AtQuarter_ReturnsTrue()
        {
            var battery = _objects.Add<Battery>("Robot");
            battery.Drain(37.5f, 1f);

            Assert.That(battery.IsLow, Is.True);
        }
    }
}
