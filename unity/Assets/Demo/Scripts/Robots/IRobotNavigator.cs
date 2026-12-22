namespace HtnGraph.Demo.Robots
{
    using HtnGraph.Demo.Mechanics;
    using UnityEngine;

    /// <summary>What NavigateAction needs from a robot's movement; implemented over NavMeshAgent and RobotJumper.</summary>
    public interface IRobotNavigator
    {
        /// <summary>Current position.</summary>
        Vector3 Position { get; }

        /// <summary>Jump state of the robot.</summary>
        JumpState JumpState { get; }

        /// <summary>Sets a destination; returns false when no complete path exists.</summary>
        /// <param name="target">The destination.</param>
        /// <returns>Whether a complete path was set.</returns>
        bool TrySetDestination(Vector3 target);

        /// <summary>Clears the path and stops.</summary>
        void ResetPath();

        /// <summary>Whether the robot stands at the start of an off-mesh link.</summary>
        /// <param name="link">The jump link, when true.</param>
        /// <returns>Whether the robot is on a jump link.</returns>
        bool IsOnJumpLink(out JumpLink link);

        /// <summary>Starts a jump across the link.</summary>
        /// <param name="link">The link.</param>
        void BeginJump(JumpLink link);
    }
}
