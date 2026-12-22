namespace HtnGraph.Demo.Robots
{
    using System.Collections.Generic;
    using HtnGraph.Demo.Mechanics;
    using HtnGraph.Demo.World;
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

        [SerializeField]
        private List<JumpLink> _jumpRoute = new List<JumpLink>();

        [SerializeField]
        private Transform _bridgeStart;

        [SerializeField]
        private Transform _bridgeEnd;

        [SerializeField]
        private AlarmService _alarm;

        [SerializeField]
        private SafePoints _safePoints;

        [SerializeField]
        private Transform _player;

        [SerializeField]
        private IslandArea _island;

        /// <summary>Coins of the scene.</summary>
        public CoinField Coins => _coins;

        /// <summary>Enemies of the scene.</summary>
        public EnemyRegistry Enemies => _enemies;

        /// <summary>The recharge station.</summary>
        public RechargeStation Station => _station;

        /// <summary>Patrol waypoints in loop order.</summary>
        public IReadOnlyList<Transform> Waypoints => _waypoints;

        /// <summary>Jump links of the platform route, in order.</summary>
        public IReadOnlyList<JumpLink> JumpRoute => _jumpRoute;

        /// <summary>Start of the bridge path to the island.</summary>
        public Transform BridgeStart => _bridgeStart;

        /// <summary>End of the bridge path, on the island.</summary>
        public Transform BridgeEnd => _bridgeEnd;

        /// <summary>The level's alarm.</summary>
        public AlarmService Alarm => _alarm;

        /// <summary>Points the robots flee to.</summary>
        public SafePoints SafePoints => _safePoints;

        /// <summary>The player.</summary>
        public Transform Player => _player;

        /// <summary>Ground area of the island.</summary>
        public IslandArea Island => _island;

        /// <summary>Assigns the scenario services of #29 (used by the level builder and tests).</summary>
        /// <param name="jumpRoute">Jump links of the platform route, in order.</param>
        /// <param name="bridgeStart">Start of the bridge path.</param>
        /// <param name="bridgeEnd">End of the bridge path.</param>
        /// <param name="alarm">The alarm.</param>
        /// <param name="safePoints">The safe points.</param>
        /// <param name="player">The player.</param>
        /// <param name="island">Ground area of the island.</param>
        public void AssignScenario(
            IEnumerable<JumpLink> jumpRoute, Transform bridgeStart, Transform bridgeEnd, AlarmService alarm, SafePoints safePoints, Transform player, IslandArea island)
        {
            _jumpRoute = new List<JumpLink>(jumpRoute ?? new JumpLink[0]);
            _bridgeStart = bridgeStart;
            _bridgeEnd = bridgeEnd;
            _alarm = alarm;
            _safePoints = safePoints;
            _player = player;
            _island = island;
        }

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
