namespace HtnGraph.Demo
{
    /// <summary>Blackboard keys and tuning constants of the courier demo (#40), documented in docs/specs/demo.md.</summary>
    public static class CourierFacts
    {
        /// <summary>Whether door A is open (Bool), published by the door through the shared-fact channel.</summary>
        public const string DoorAOpen = "door_a_open";

        /// <summary>Whether the area around the hazard is calm (Bool); the flicker key drops it for one tick.</summary>
        public const string AreaCalm = "area_calm";

        /// <summary>Whether the robot carries the crate (Bool).</summary>
        public const string HasCrate = "has_crate";

        /// <summary>Battery level from 0 to 100 (Float).</summary>
        public const string Battery = "battery";

        /// <summary>Path steps walked, the time objective's counter (Int).</summary>
        public const string TimeSpent = "time_spent";

        /// <summary>Hazard cells crossed, the risk objective's counter (Int).</summary>
        public const string RiskTaken = "risk_taken";

        /// <summary>Crates delivered (Int).</summary>
        public const string Delivered = "delivered";

        /// <summary>External signal of the danger slider, 0 to 1.</summary>
        public const string DangerSignal = "danger";

        /// <summary>Battery drained per path step.</summary>
        public const double DrainPerStep = 1.0;

        /// <summary>Battery level at or above which recharge.already_charged applies.</summary>
        public const double ChargedLevel = 80.0;

        /// <summary>Battery level below which the cautious robot switches to its "Low battery" rule.</summary>
        public const double LowBatteryLevel = 30.0;
    }
}
