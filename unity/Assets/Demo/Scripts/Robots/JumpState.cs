namespace HtnGraph.Demo.Robots
{
    /// <summary>Jump progress of a robot.</summary>
    public enum JumpState
    {
        /// <summary>Not jumping.</summary>
        Idle,

        /// <summary>In the air.</summary>
        Jumping,

        /// <summary>Landed on the far side.</summary>
        Landed,

        /// <summary>Missed the landing and fell.</summary>
        Fell,
    }
}
