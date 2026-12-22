namespace HtnGraph.Demo.Robots
{
    using System.Collections.Generic;
    using HtnGraph.Demo.Mechanics;
    using UnityEngine;

    /// <summary>References from a robot to the scene services its actions use.</summary>
    public sealed class RobotServices : MonoBehaviour
    {
        [SerializeField]
        private CoinField _coins;

        [SerializeField]
        private EnemyRegistry _enemies;

        [SerializeField]
        private RechargeStation _station;

        [SerializeField]
        private List<Transform> _waypoints = new List<Transform>();

        /// <summary>Coins of the scene.</summary>
        public CoinField Coins => _coins;

        /// <summary>Enemies of the scene.</summary>
        public EnemyRegistry Enemies => _enemies;

        /// <summary>The recharge station.</summary>
        public RechargeStation Station => _station;

        /// <summary>Patrol waypoints in loop order.</summary>
        public IReadOnlyList<Transform> Waypoints => _waypoints;

        /// <summary>Assigns the scene services (used by the level builder and tests).</summary>
        /// <param name="coins">The coin field.</param>
        /// <param name="enemies">The enemy registry.</param>
        /// <param name="station">The recharge station.</param>
        /// <param name="waypoints">Patrol waypoints in loop order.</param>
        public void Assign(CoinField coins, EnemyRegistry enemies, RechargeStation station, IEnumerable<Transform> waypoints)
        {
            _coins = coins;
            _enemies = enemies;
            _station = station;
            _waypoints = new List<Transform>(waypoints ?? new Transform[0]);
        }
    }
}
