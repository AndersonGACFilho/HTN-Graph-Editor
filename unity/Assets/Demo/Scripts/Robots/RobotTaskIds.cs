namespace HtnGraph.Demo.Robots
{
    /// <summary>Stable IDs of the demo's compound tasks that agents, the Behavior Tree and the level builder name.</summary>
    public static class RobotTaskIds
    {
        /// <summary>Root of robots A: re-chooses by method priority after every step.</summary>
        public const string Live = "live";

        /// <summary>Recursive coin collection (#29).</summary>
        public const string CollectCoins = "collect_coins";

        /// <summary>Reaches the next coin on the ground, over the platforms or over the bridge.</summary>
        public const string GoToCoin = "go_to_coin";

        /// <summary>Docks and charges.</summary>
        public const string Recharge = "recharge";

        /// <summary>Walks to the next patrol waypoint.</summary>
        public const string Patrol = "patrol";
    }
}
