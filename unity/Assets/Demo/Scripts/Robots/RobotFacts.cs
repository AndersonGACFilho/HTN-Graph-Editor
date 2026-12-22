namespace HtnGraph.Demo.Robots
{
    /// <summary>Blackboard keys the demo sensors write and the demo domains read.</summary>
    public static class RobotFacts
    {
        /// <summary>Active coins in the level (Int).</summary>
        public const string CoinsRemaining = "coins_remaining";

        /// <summary>Whether the coin the robot would pick next lies on the island (Bool).</summary>
        public const string TargetCoinOnIsland = "target_coin_on_island";

        /// <summary>Whether every falling platform of the jump route is usable (Bool).</summary>
        public const string PlatformsStable = "platforms_stable";

        /// <summary>Whether an enemy is within its threat radius (Bool).</summary>
        public const string EnemyNear = "enemy_near";

        /// <summary>Whether the battery is at or below its low threshold (Bool).</summary>
        public const string BatteryLow = "battery_low";

        /// <summary>Whether the battery is full (Bool).</summary>
        public const string BatteryFull = "battery_full";

        /// <summary>Whether the robot stands on the recharge dock (Bool).</summary>
        public const string Docked = "docked";

        /// <summary>Patrol waypoints of the robot (Int).</summary>
        public const string WaypointCount = "waypoint_count";

        /// <summary>Whether the player is close and was not greeted recently (Bool).</summary>
        public const string PlayerNear = "player_near";

        /// <summary>Whether another robot is close and both are off their greeting cooldown (Bool).</summary>
        public const string RobotNear = "robot_near";

        /// <summary>Coins this robot knows other robots are walking to (Int).</summary>
        public const string KnownClaims = "known_claims";

        /// <summary>Whether the level alarm is raised; a shared fact of the world (Bool).</summary>
        public const string AlarmRaised = "alarm_raised";

        /// <summary>A raised alarm this robot hears (close to its point) and has not checked yet.</summary>
        public const string AlarmToCheck = "alarm_to_check";
    }
}
