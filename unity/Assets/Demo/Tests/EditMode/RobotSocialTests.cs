namespace HtnGraph.Demo.Tests
{
    using System.Collections.Generic;
    using HtnGraph.Demo.Robots;
    using NUnit.Framework;

    /// <summary>Tests of the robots' social memory.</summary>
    public class RobotSocialTests
    {
        private readonly DemoTestObjects _objects = new DemoTestObjects();

        /// <summary>Destroys the test objects.</summary>
        [TearDown]
        public void TearDown()
        {
            _objects.DestroyAll();
        }

        /// <summary>A greeting left open by an interrupted plan expires.</summary>
        [Test]
        public void FindPartner_AfterGreetingTimeout_DropsPartner()
        {
            var social = _objects.Add<RobotSocial>("Robot A");
            social.BeginGreeting(_objects.Add<RobotSocial>("Robot B"), 0f);

            Assert.That(social.FindPartner(new List<RobotSocial>(), 60f), Is.Null);
        }

        /// <summary>Cancelling drops the partner.</summary>
        [Test]
        public void CancelGreeting_WithPartner_ClearsPartner()
        {
            var social = _objects.Add<RobotSocial>("Robot A");
            social.BeginGreeting(_objects.Add<RobotSocial>("Robot B"), 0f);
            social.CancelGreeting();

            Assert.That(social.Partner, Is.Null);
        }
    }
}
