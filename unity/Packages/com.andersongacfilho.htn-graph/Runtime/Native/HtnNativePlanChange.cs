namespace HtnGraph.Native
{
    using System;
    using System.Runtime.InteropServices;

    /// <summary>Blittable mirror of <c>htn_plan_change</c> (ABI 8): the payload of the plan-changed event, valid during the call.</summary>
    [StructLayout(LayoutKind.Sequential)]
    public struct HtnNativePlanChange
    {
        /// <summary>Tick in which the plan was replaced.</summary>
        public long TickIndex;

        /// <summary>Replan trigger code.</summary>
        public int Trigger;

        /// <summary>Entries at <see cref="Unplanned"/>.</summary>
        public int UnplannedCount;

        /// <summary>The plan discarded (an executable plan handle), with its cursor where it was cut.</summary>
        public IntPtr PreviousPlan;

        /// <summary>The plan adopted (an executable plan handle).</summary>
        public IntPtr NewPlan;

        /// <summary>The validation holding the violation behind the trigger, or IntPtr.Zero.</summary>
        public IntPtr Violation;

        /// <summary>The roots the planner could not plan (<see cref="HtnNativeTaskRef"/>).</summary>
        public IntPtr Unplanned;
    }
}
