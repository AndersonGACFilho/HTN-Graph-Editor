namespace HtnGraph.Demo.Tests
{
    using HtnGraph.Demo.World;
    using NUnit.Framework;
    using UnityEngine;

    /// <summary>Tests of the level alarm.</summary>
    public class AlarmServiceTests
    {
        private readonly DemoTestObjects _objects = new DemoTestObjects();

        /// <summary>Destroys the test objects.</summary>
        [TearDown]
        public void TearDown()
        {
            _objects.DestroyAll();
        }

        /// <summary>A refresh keeps the first point, so robots do not follow the player.</summary>
        [Test]
        public void Raise_WhileRaised_KeepsFirstPoint()
        {
            var alarm = _objects.Add<AlarmService>("Alarm");
            alarm.Raise(new Vector3(1f, 0f, 0f));
            alarm.Raise(new Vector3(9f, 0f, 0f));

            Assert.That(alarm.LastSeenPosition, Is.EqualTo(new Vector3(1f, 0f, 0f)));
        }

        /// <summary>A refresh is the same sighting.</summary>
        [Test]
        public void Raise_WhileRaised_KeepsSighting()
        {
            var alarm = _objects.Add<AlarmService>("Alarm");
            alarm.Raise(Vector3.zero);
            alarm.Raise(Vector3.one);

            Assert.That(alarm.Sighting, Is.EqualTo(1));
        }
    }
}
