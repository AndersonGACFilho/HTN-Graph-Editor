namespace HtnGraph.Demo.Robots
{
    using System.Collections.Generic;
    using HtnGraph.Demo.Mechanics;
    using HtnGraph.Unity;
    using HtnGraph.World;
    using UnityEngine;

    /// <summary>Writes the robot's facts before each tick (#29 "Blackboard keys", plus player_near and robot_near).</summary>
    public sealed class RobotSensor : HtnSensor
    {
        /// <summary>z beyond which a position lies on the island.</summary>
        public const float IslandStartZ = 36f;

        private static readonly List<RobotSocial> NoRobots = new List<RobotSocial>();

        private RobotServices _services;
        private Battery _battery;
        private RobotSocial _social;
        private List<RobotSocial> _robots;
        private bool _alarmSeeded;

        /// <inheritdoc/>
        public override void Sense(WorldState blackboard)
        {
            _services = _services != null ? _services : GetComponent<RobotServices>();
            _battery = _battery != null ? _battery : GetComponent<Battery>();
            _social = _social != null ? _social : GetComponent<RobotSocial>();
            var position = transform.position;
            var coins = _services != null ? _services.Coins : null;
            var target = coins != null ? NearestFreeCoin(coins, position) : null;
            blackboard.Set("coins_remaining", coins != null ? coins.ActiveCount : 0);
            blackboard.Set("target_coin_on_island", target != null && target.transform.position.z > IslandStartZ);
            blackboard.Set("platforms_stable", PlatformsStable());
            blackboard.Set("enemy_near", _services != null && _services.Enemies != null && _services.Enemies.DistanceToNearest(position) < 6f);
            blackboard.Set("battery_low", _battery != null && _battery.IsLow);
            blackboard.Set("battery_full", _battery == null || _battery.IsFull);
            blackboard.Set("docked", _services != null && _services.Station != null && _services.Station.IsDocked(transform));
            blackboard.Set("waypoint_count", _services != null ? _services.Waypoints.Count : 0);
            blackboard.Set("player_near", _social != null && _services != null && _social.ShouldGreetPlayer(_services.Player, Time.time));
            blackboard.Set("robot_near", _social != null && _social.FindPartner(Robots(), Time.time) != null);
            blackboard.Set("known_claims", _social != null ? _social.KnownClaims.Count : 0);
            if (!_alarmSeeded)
            {
                _alarmSeeded = true;
                blackboard.Set("alarm_raised", _services != null && _services.Alarm != null && _services.Alarm.IsRaised);
            }
        }

        /// <summary>Nearest active coin by path that no robot this one met is walking to.</summary>
        /// <param name="coins">The coin field.</param>
        /// <param name="from">Start of the paths.</param>
        /// <returns>The coin, or null.</returns>
        public Coin NearestFreeCoin(CoinField coins, Vector3 from)
        {
            var nearest = coins.FindNearest(from);
            if (nearest == null || _social == null || !_social.IsClaimedByOthers(nearest))
            {
                return nearest;
            }

            Coin best = null;
            var bestDistance = float.PositiveInfinity;
            foreach (var coin in coins.Coins)
            {
                if (coin != null && coin.IsActive && !_social.IsClaimedByOthers(coin))
                {
                    var distance = Vector3.Distance(from, coin.transform.position);
                    if (distance < bestDistance)
                    {
                        bestDistance = distance;
                        best = coin;
                    }
                }
            }

            return best ?? nearest;
        }

        private bool PlatformsStable()
        {
            if (_services == null)
            {
                return false;
            }

            foreach (var link in _services.JumpRoute)
            {
                if (link == null || !link.IsUsable)
                {
                    return false;
                }
            }

            return _services.JumpRoute.Count > 0;
        }

        private List<RobotSocial> Robots()
        {
            if (_robots == null || _robots.Count == 0 || Time.frameCount % 60 == 0)
            {
                _robots = new List<RobotSocial>(FindObjectsByType<RobotSocial>());
            }

            return _robots ?? NoRobots;
        }
    }
}
