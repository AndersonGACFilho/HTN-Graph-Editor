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
        /// <summary>Robots farther than this from the alarm point ignore the alarm.</summary>
        public const float AlarmHearingRadius = 14f;

        private static readonly List<RobotSocial> NoRobots = new List<RobotSocial>();

        [SerializeField]
        private float _robotListRefreshSeconds = 1f;

        private RobotServices _services;
        private Battery _battery;
        private RobotSocial _social;
        private List<RobotSocial> _robots;
        private float _robotListAge;
        private bool _alarmSeeded;
        private int _checkedSighting;

        /// <inheritdoc/>
        public override void Sense(WorldState blackboard)
        {
            _services = _services != null ? _services : GetComponent<RobotServices>();
            _battery = _battery != null ? _battery : GetComponent<Battery>();
            _social = _social != null ? _social : GetComponent<RobotSocial>();
            var position = transform.position;
            var coins = _services != null ? _services.Coins : null;
            var target = coins != null ? NearestFreeCoin(coins, position) : null;
            blackboard.Set(RobotFacts.CoinsRemaining, coins != null ? coins.FreeCount(gameObject, Time.time) : 0);
            blackboard.Set(RobotFacts.TargetCoinOnIsland, target != null && _services.Island != null && _services.Island.Contains(target.transform.position));
            blackboard.Set(RobotFacts.PlatformsStable, PlatformsStable());
            blackboard.Set(RobotFacts.EnemyNear, _services != null && _services.Enemies != null && _services.Enemies.IsThreatNear(position));
            blackboard.Set(RobotFacts.BatteryLow, _battery != null && _battery.IsLow);
            blackboard.Set(RobotFacts.BatteryFull, _battery == null || _battery.IsFull);
            blackboard.Set(RobotFacts.Docked, _services != null && _services.Station != null && _services.Station.IsDocked(transform));
            blackboard.Set(RobotFacts.WaypointCount, _services != null ? _services.Waypoints.Count : 0);
            blackboard.Set(RobotFacts.PlayerNear, _social != null && _services != null && _social.ShouldGreetPlayer(_services.Player, Time.time));
            blackboard.Set(RobotFacts.RobotNear, _social != null && _social.FindPartner(Robots(), Time.time) != null);
            blackboard.Set(RobotFacts.KnownClaims, _social != null ? _social.KnownClaims.Count : 0);
            if (!_alarmSeeded)
            {
                _alarmSeeded = true;
                blackboard.Set(RobotFacts.AlarmRaised, _services != null && _services.Alarm != null && _services.Alarm.IsRaised);
            }

            blackboard.Set(RobotFacts.AlarmToCheck, AlarmToCheck(blackboard, position));
        }

        /// <summary>Remembers the current sighting as checked, so this robot stops investigating it.</summary>
        public void MarkAlarmChecked()
        {
            _services = _services != null ? _services : GetComponent<RobotServices>();
            if (_services != null && _services.Alarm != null)
            {
                _checkedSighting = _services.Alarm.Sighting;
            }
        }

        /// <summary>
        /// The coin this robot holds a reservation on; otherwise the nearest coin nobody reserved, preferring one no
        /// robot this one met is walking to.
        /// </summary>
        /// <param name="coins">The coin field.</param>
        /// <param name="from">Start of the paths.</param>
        /// <returns>The coin, or null.</returns>
        public Coin NearestFreeCoin(CoinField coins, Vector3 from)
        {
            var held = coins.ReservedBy(gameObject, Time.time);
            if (held != null)
            {
                return held;
            }

            var nearest = coins.FindNearestFree(from, gameObject, Time.time);
            if (nearest == null || _social == null || !_social.IsClaimedByOthers(nearest))
            {
                return nearest;
            }

            Coin best = null;
            var bestDistance = float.PositiveInfinity;
            foreach (var coin in coins.Coins)
            {
                if (coins.IsFreeFor(coin, gameObject, Time.time) && !_social.IsClaimedByOthers(coin))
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

        private bool AlarmToCheck(WorldState blackboard, Vector3 position)
        {
            var alarm = _services != null ? _services.Alarm : null;
            return alarm != null && blackboard.TryGetValue(RobotFacts.AlarmRaised, out var raised) && raised.Equals(WorldValue.FromBool(true))
                && alarm.Sighting != _checkedSighting && Vector3.Distance(position, alarm.LastSeenPosition) <= AlarmHearingRadius;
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
            _robotListAge += Time.deltaTime;
            if (_robots == null || _robots.Count == 0 || _robotListAge >= _robotListRefreshSeconds)
            {
                _robotListAge = 0f;
                _robots = new List<RobotSocial>(FindObjectsByType<RobotSocial>());
            }

            return _robots ?? NoRobots;
        }
    }
}
