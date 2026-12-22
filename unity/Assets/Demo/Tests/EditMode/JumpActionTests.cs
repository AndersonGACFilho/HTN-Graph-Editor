namespace HtnGraph.Demo.Tests
{
    using HtnGraph.Demo.Mechanics;
    using HtnGraph.Demo.Robots;
    using HtnGraph.Execution;
    using HtnGraph.World;
    using NUnit.Framework;

    /// <summary>Tests of the jump action with a navigator double.</summary>
    public class JumpActionTests
    {
        private readonly DemoTestObjects _objects = new DemoTestObjects();

        /// <summary>Destroys the test objects.</summary>
        [TearDown]
        public void TearDown()
        {
            _objects.DestroyAll();
        }

        /// <summary>Landing succeeds.</summary>
        [Test]
        public void Tick_Landed_ReturnsSuccess()
        {
            var (context, navigator) = Context();
            var action = new JumpAction(0);
            action.OnStart(context);
            navigator.JumpState = JumpState.Landed;

            Assert.That(action.Tick(context), Is.EqualTo(TaskStatus.Success));
        }

        /// <summary>A fall keeps the action running until the recovery is over.</summary>
        [Test]
        public void Tick_FellAndRecovering_ReturnsRunning()
        {
            var (context, navigator) = Context();
            var action = new JumpAction(0);
            action.OnStart(context);
            navigator.JumpState = JumpState.Fell;

            Assert.That(action.Tick(context), Is.EqualTo(TaskStatus.Running));
        }

        private (AgentContext Context, FakeRobotNavigator Navigator) Context()
        {
            var services = _objects.Add<RobotServices>("Robot");
            services.AssignScenario(new[] { _objects.Add<JumpLink>("Jump") }, null, null, null, null, null, null);
            var navigator = new FakeRobotNavigator { JumpState = JumpState.Jumping };
            var context = new AgentContext("robot", new WorldState(), new System.Random(1));
            context.SetService<IRobotNavigator>(navigator);
            context.SetService(services);
            return (context, navigator);
        }
    }
}
