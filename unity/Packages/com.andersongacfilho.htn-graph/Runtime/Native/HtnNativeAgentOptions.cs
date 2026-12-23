namespace HtnGraph.Native
{
    using System;
    using System.Runtime.InteropServices;

    /// <summary>Blittable mirror of <c>htn_agent_options</c> (ABI 8): the settings of a new agent.</summary>
    [StructLayout(LayoutKind.Sequential)]
    public struct HtnNativeAgentOptions
    {
        /// <summary>Consecutive failing ticks that stall the agent; at least 1.</summary>
        public int StallLimit;

        /// <summary>1 to validate only after a change or an ended action, 0 to validate every tick.</summary>
        public int ValidateOnlyWhenChanged;

        /// <summary>The goal's check function, or IntPtr.Zero for none.</summary>
        public IntPtr Goal;

        /// <summary>The pointer handed to the goal function.</summary>
        public IntPtr GoalUser;

        /// <summary>The goal's name (null-terminated UTF-8), or IntPtr.Zero.</summary>
        public IntPtr GoalName;

        /// <summary>The planning queue handle, or IntPtr.Zero to plan immediately.</summary>
        public IntPtr PlanningQueue;

        /// <summary>The authority function, or IntPtr.Zero to read the value of <see cref="HtnNative.AgentSetAuthority"/>.</summary>
        public IntPtr Authority;

        /// <summary>The pointer handed to the authority function.</summary>
        public IntPtr AuthorityUser;
    }
}
