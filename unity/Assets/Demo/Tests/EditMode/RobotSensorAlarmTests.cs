namespace HtnGraph.Demo.Tests
{
    using HtnGraph.Demo.Robots;
    using HtnGraph.Demo.World;
    using HtnGraph.World;
    using NUnit.Framework;
    using UnityEngine;

    /// <summary>Tests of the sensor's <c>alarm_to_check</c> fact.</summary>
    public class RobotSensorAlarmTests
    {
        private readonly DemoTestObjects _objects = new DemoTestObjects();

        /// <summary>Destroys the test objects.</summary>
        [TearDown]
        public void TearDown()
        {
            _objects.DestroyAll();
        }

        /// <summary>A raised alarm close by is to check.</summary>
        [Test]
        public void Sense_AlarmNearby_SetsAlarmToCheck()
        {
            Assert.That(AlarmToCheck(new Vector3(5f, 0f, 0f), checkedFirst: false), Is.True);
        }

        /// <summary>A robot that looked around stops investigating the same sighting.</summary>
        [Test]
        public void Sense_AfterMarkAlarmChecked_ClearsAlarmToCheck()
        {
            Assert.That(AlarmToCheck(new Vector3(5f, 0f, 0f), checkedFirst: true), Is.False);
        }

        /// <summary>Robots far from the alarm ignore it.</summary>
        [Test]
        public void Sense_AlarmFarAway_ClearsAlarmToCheck()
        {
            Assert.That(AlarmToCheck(new Vector3(RobotSensor.AlarmHearingRadius + 1f, 0f, 0f), checkedFirst: false), Is.False);
        }

        private bool AlarmToCheck(Vector3 alarmPoint, bool checkedFirst)
        {
            var alarm = _objects.Add<AlarmService>("Alarm");
            alarm.Raise(alarmPoint);
            var services = _objects.Add<RobotServices>("Robot");
            services.AssignScenario(null, null, null, alarm, null, null, null);
            var sensor = services.gameObject.AddComponent<RobotSensor>();
            if (checkedFirst)
            {
                sensor.MarkAlarmChecked();
            }

            var blackboard = new WorldState();
            sensor.Sense(blackboard);
            blackboard.TryGetValue(RobotFacts.AlarmToCheck, out var value);
            return value.Equals(WorldValue.FromBool(true));
        }
    }
}
