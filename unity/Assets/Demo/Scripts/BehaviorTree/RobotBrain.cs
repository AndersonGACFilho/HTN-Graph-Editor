namespace HtnGraph.Demo.BehaviorTree
{
    using System.Collections.Generic;
    using System.Linq;
    using HtnGraph.Demo.Mechanics;
    using HtnGraph.Demo.Robots;
    using HtnGraph.Unity;
    using UnityEngine;

    /// <summary>Builds and ticks the robot's Behavior Tree (robots B): recharge, collect coins or patrol.</summary>
    public sealed class RobotBrain : MonoBehaviour, IRootTaskTarget
    {
        [SerializeField]
        private float _tickSeconds = 0.25f;

        private HtnAgentBehaviour _agent;
        private BehaviorNode _tree;
        private string[] _roots = new string[0];
        private float _timer;

        /// <summary>Root ids the tree chose last.</summary>
        public IReadOnlyList<string> RootIds => _roots;

        /// <inheritdoc/>
        public bool IsStopped => _agent != null && _agent.Agent != null && _agent.Agent.IsStopped;

        /// <summary>Builds the tree over an agent target, a battery and a coin count (also used by tests).</summary>
        /// <param name="target">The agent.</param>
        /// <param name="isLow">Whether the battery is low.</param>
        /// <param name="isFull">Whether the battery is full.</param>
        /// <param name="coinsLeft">Coins on the ground.</param>
        /// <param name="clock">Current time.</param>
        /// <returns>The tree.</returns>
        public static BehaviorNode BuildTree(IRootTaskTarget target, System.Func<bool> isLow, System.Func<bool> isFull, System.Func<int> coinsLeft, System.Func<float> clock)
        {
            System.Func<bool> needsCharge = () => isLow() || (target.RootIds.Count == 1 && target.RootIds[0] == RobotTaskIds.Recharge && !isFull());
            return new SelectorNode(
                new SequenceNode(new ConditionNode(needsCharge), new SetRootTasksNode(target, clock, RobotTaskIds.Recharge)),
                new SequenceNode(new ConditionNode(() => coinsLeft() > 0), new SetRootTasksNode(target, clock, RobotTaskIds.CollectCoins)),
                new SetRootTasksNode(target, clock, RobotTaskIds.Patrol));
        }

        /// <inheritdoc/>
        public void SetRootTasks(string[] rootIds)
        {
            _roots = rootIds.ToArray();
            _agent?.SetRootTasks(rootIds);
        }

        /// <inheritdoc/>
        public void Resume()
        {
            _agent?.Agent?.Resume();
        }

        private void Start()
        {
            _agent = GetComponent<HtnAgentBehaviour>();
            var battery = GetComponent<Battery>();
            var services = GetComponent<RobotServices>();
            _tree = BuildTree(
                this,
                () => battery != null && battery.IsLow,
                () => battery == null || battery.IsFull,
                () => services != null && services.Coins != null ? services.Coins.ActiveCount : 0,
                () => Time.time);
        }

        private void Update()
        {
            _timer -= Time.deltaTime;
            if (_tree == null || _timer > 0f || _agent == null || _agent.Agent == null)
            {
                return;
            }

            _timer = _tickSeconds;
            _tree.Tick();
        }
    }
}
