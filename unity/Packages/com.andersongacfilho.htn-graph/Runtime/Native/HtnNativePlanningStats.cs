namespace HtnGraph.Native
{
    using System;
    using System.Runtime.InteropServices;

    /// <summary>
    /// Blittable mirror of <c>htn_planning_stats</c>: the payload of the plan-built event (C#
    /// <c>PlanningStats</c>), a view valid during the event callback only.
    /// </summary>
    [StructLayout(LayoutKind.Sequential)]
    public struct HtnNativePlanningStats
    {
        /// <summary>Wall-clock time of the call, in 100 ns ticks.</summary>
        public long DurationTicks;

        /// <summary>Number of entries at <see cref="FeasibleMethods"/>.</summary>
        public int FeasibleCount;

        /// <summary>Number of entries at <see cref="TriedMethods"/>.</summary>
        public int TriedCount;

        /// <summary>Attempts whose decomposition failed.</summary>
        public int Backtracks;

        /// <summary>Deepest compound expanded.</summary>
        public int MaxDepth;

        /// <summary>Method indices of every expansion, in expansion order.</summary>
        public IntPtr FeasibleMethods;

        /// <summary>Method indices in attempt order.</summary>
        public IntPtr TriedMethods;
    }
}
