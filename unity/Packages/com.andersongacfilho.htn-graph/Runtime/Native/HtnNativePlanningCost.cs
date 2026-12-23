namespace HtnGraph.Native
{
    using System.Runtime.InteropServices;

    /// <summary>Blittable mirror of <c>htn_planning_cost</c> (40 bytes): the cost a recorder summed (C# <c>PlanningCost</c>).</summary>
    [StructLayout(LayoutKind.Sequential)]
    public struct HtnNativePlanningCost
    {
        /// <summary>Sum of the durations, in 100 ns ticks.</summary>
        public long TotalDurationTicks;

        /// <summary>Plan calls recorded.</summary>
        public int PlansBuilt;

        /// <summary>Plan calls after the first.</summary>
        public int Replans;

        /// <summary>Feasible methods counted across every call.</summary>
        public int FeasibleMethods;

        /// <summary>Methods attempted across every call.</summary>
        public int TriedMethods;

        /// <summary>Failed attempts across every call.</summary>
        public int Backtracks;

        /// <summary>Deepest compound expanded in any call.</summary>
        public int MaxDepth;

        /// <summary>Kept records with more than one candidate.</summary>
        public int Decisions;

        /// <summary>Padding; always 0.</summary>
        public int Reserved;
    }
}
