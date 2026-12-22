namespace HtnGraph.Demo.Tests
{
    using System.Collections.Generic;
    using HtnGraph.Demo.BehaviorTree;
    using NUnit.Framework;

    /// <summary>Tests of the robot's Behavior Tree over fakes.</summary>
    public class RobotBrainTests
    {
        /// <summary>A low battery sends the robot to recharge.</summary>
        [Test]
        public void Tick_BatteryLow_SetsRechargeRoot()
        {
            var target = new FakeTarget();
            RobotBrain.BuildTree(target, () => true, () => false, () => 5, () => 0f).Tick();

            Assert.That(target.RootIds, Is.EqualTo(new[] { "recharge" }));
        }

        /// <summary>Once recharging, the robot keeps recharging until full.</summary>
        [Test]
        public void Tick_RechargingNotFull_KeepsRechargeRoot()
        {
            var target = new FakeTarget { Roots = new[] { "recharge" } };
            RobotBrain.BuildTree(target, () => false, () => false, () => 5, () => 0f).Tick();

            Assert.That(target.RootIds, Is.EqualTo(new[] { "recharge" }));
        }

        /// <summary>A full battery with coins left collects coins.</summary>
        [Test]
        public void Tick_FullBatteryCoinsLeft_SetsCollectRoot()
        {
            var target = new FakeTarget { Roots = new[] { "recharge" } };
            RobotBrain.BuildTree(target, () => false, () => true, () => 5, () => 0f).Tick();

            Assert.That(target.RootIds, Is.EqualTo(new[] { "collect_coins" }));
        }

        /// <summary>Without coins the robot patrols.</summary>
        [Test]
        public void Tick_NoCoins_SetsPatrolRoot()
        {
            var target = new FakeTarget();
            RobotBrain.BuildTree(target, () => false, () => true, () => 0, () => 0f).Tick();

            Assert.That(target.RootIds, Is.EqualTo(new[] { "patrol" }));
        }

        /// <summary>A stopped agent with the same roots is resumed at most every two seconds.</summary>
        [Test]
        public void Tick_SameRootAgentStopped_ResumesAtMostEveryTwoSeconds()
        {
            var target = new FakeTarget { Roots = new[] { "patrol" }, IsStopped = true };
            var now = 0f;
            var tree = RobotBrain.BuildTree(target, () => false, () => true, () => 0, () => now);
            tree.Tick();
            now = 1f;
            tree.Tick();
            now = 2.5f;
            tree.Tick();

            Assert.That(target.Resumes, Is.EqualTo(2));
        }

        private sealed class FakeTarget : IRootTaskTarget
        {
            public string[] Roots { get; set; } = new string[0];

            public IReadOnlyList<string> RootIds => Roots;

            public bool IsStopped { get; set; }

            public int Resumes { get; private set; }

            public void SetRootTasks(string[] rootIds)
            {
                Roots = rootIds;
            }

            public void Resume()
            {
                Resumes++;
            }
        }
    }
}
