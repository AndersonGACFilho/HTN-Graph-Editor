namespace HtnGraph.Demo.Tests
{
    using HtnGraph.Demo.Robots;
    using HtnGraph.Execution;
    using HtnGraph.World;
    using NUnit.Framework;
    using UnityEngine;

    /// <summary>Tests of the navigation primitive with a navigator double.</summary>
    public class NavigateActionTests
    {
        /// <summary>Within the arrive distance the walk succeeds.</summary>
        [Test]
        public void Tick_WithinArriveDistance_ReturnsSuccess()
        {
            var (context, navigator) = Context();
            var action = new NavigateAction(_ => new Vector3(0.3f, 0f, 0f));
            action.OnStart(context);

            Assert.That(action.Tick(context), Is.EqualTo(TaskStatus.Success));
        }

        /// <summary>Without a target the walk fails.</summary>
        [Test]
        public void Tick_NullTarget_ReturnsFailure()
        {
            var (context, _) = Context();
            var action = new NavigateAction(_ => null);
            action.OnStart(context);

            Assert.That(action.Tick(context), Is.EqualTo(TaskStatus.Failure));
        }

        /// <summary>No progress for stuckSeconds fails the walk.</summary>
        [Test]
        public void Tick_NoProgressForStuckSeconds_ReturnsFailure()
        {
            var (context, _) = Context();
            context.DeltaTime = 0.5;
            var action = new NavigateAction(_ => new Vector3(10f, 0f, 0f), stuckSeconds: 1f);
            action.OnStart(context);
            action.Tick(context);

            Assert.That(action.Tick(context), Is.EqualTo(TaskStatus.Failure));
        }

        /// <summary>A target that moved more than 0.25 m resets the destination.</summary>
        [Test]
        public void Tick_TargetMoved_ResetsDestination()
        {
            var (context, navigator) = Context();
            var target = new Vector3(10f, 0f, 0f);
            var action = new NavigateAction(_ => target);
            action.OnStart(context);
            target = new Vector3(10f, 0f, 1f);
            action.Tick(context);

            Assert.That(navigator.Destinations, Is.EqualTo(new[] { new Vector3(10f, 0f, 0f), new Vector3(10f, 0f, 1f) }));
        }

        /// <summary>An abort stops the robot at once.</summary>
        [Test]
        public void OnAbort_ResetsPath()
        {
            var (context, navigator) = Context();
            var action = new NavigateAction(_ => new Vector3(10f, 0f, 0f));
            action.OnStart(context);
            action.OnAbort(context);

            Assert.That(navigator.Resets, Is.EqualTo(1));
        }

        /// <summary>A robot that fell fails its walk.</summary>
        [Test]
        public void Tick_RobotFell_ReturnsFailure()
        {
            var (context, navigator) = Context();
            var action = new NavigateAction(_ => new Vector3(10f, 0f, 0f));
            action.OnStart(context);
            navigator.JumpState = JumpState.Fell;

            Assert.That(action.Tick(context), Is.EqualTo(TaskStatus.Failure));
        }

        private static (AgentContext Context, FakeRobotNavigator Navigator) Context()
        {
            var navigator = new FakeRobotNavigator();
            var context = new AgentContext("robot", new WorldState(), new System.Random(1));
            context.SetService<IRobotNavigator>(navigator);
            return (context, navigator);
        }
    }
}
