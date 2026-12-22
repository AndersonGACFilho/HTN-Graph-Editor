namespace HtnGraph.Demo.Robots
{
    /// <summary>Stable IDs of the demo's actions, shared by the registrations and the domains.</summary>
    public static class RobotActionIds
    {
        /// <summary>Walks to the coin the robot claimed.</summary>
        public const string WalkToCoin = "demo.walk_to_coin";

        /// <summary>Picks up the claimed coin.</summary>
        public const string PickCoin = "demo.pick_coin";

        /// <summary>Walks to the start of the platform route.</summary>
        public const string WalkToPlatforms = "demo.walk_to_platforms";

        /// <summary>Jumps onto the first falling platform.</summary>
        public const string JumpToPlatform = "demo.jump_to_platform";

        /// <summary>Jumps from the last falling platform onto the island.</summary>
        public const string JumpToIsland = "demo.jump_to_island";

        /// <summary>Walks to the start of the bridge.</summary>
        public const string WalkToBridge = "demo.walk_to_bridge";

        /// <summary>Crosses the bridge to the island.</summary>
        public const string CrossBridge = "demo.cross_bridge";

        /// <summary>Runs to the safe point farthest from the enemies.</summary>
        public const string FleeFromEnemy = "demo.flee_from_enemy";

        /// <summary>Walks to where the player was last seen.</summary>
        public const string GoToAlarmPoint = "demo.go_to_alarm_point";

        /// <summary>Turns in place, searching.</summary>
        public const string LookAround = "demo.look_around";

        /// <summary>Walks onto the recharge dock.</summary>
        public const string GoToStation = "demo.go_to_station";

        /// <summary>Charges the battery on the dock.</summary>
        public const string Charge = "demo.charge";

        /// <summary>Turns to face the player.</summary>
        public const string FacePlayer = "demo.face_player";

        /// <summary>Waves at the partner or the player.</summary>
        public const string Wave = "demo.wave";

        /// <summary>Walks to the greeting partner.</summary>
        public const string WalkToRobot = "demo.walk_to_robot";

        /// <summary>Tells the partner which coins this robot is walking to.</summary>
        public const string ShareCoinClaims = "demo.share_coin_claims";

        /// <summary>Walks to the next patrol waypoint.</summary>
        public const string GoToNextWaypoint = "demo.go_to_next_waypoint";
    }
}
