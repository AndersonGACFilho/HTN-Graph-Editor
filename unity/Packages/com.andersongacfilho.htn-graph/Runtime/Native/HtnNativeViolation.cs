namespace HtnGraph.Native
{
    using System.Runtime.InteropServices;

    /// <summary>Blittable mirror of <c>htn_violation</c> (32 bytes): the first violation of a validated plan.</summary>
    [StructLayout(LayoutKind.Sequential)]
    public struct HtnNativeViolation
    {
        /// <summary>0 infeasible task, 1 unjustified method (<see cref="HtnGraph.Execution.PlanViolationKind"/>).</summary>
        public int Kind;

        /// <summary>Position in the remaining plan where validation stopped.</summary>
        public int PlanIndex;

        /// <summary>Compound id to decompose again, -1 when no record contains the position.</summary>
        public int ReplanTarget;

        /// <summary>Method id whose conditions failed (unjustified method), else -1.</summary>
        public int Method;

        /// <summary>Primitive id that cannot execute (infeasible task), else -1.</summary>
        public int Task;

        /// <summary>Number of failed conditions.</summary>
        public int ConditionCount;

        /// <summary>Number of distinct failed keys.</summary>
        public int KeyCount;

        /// <summary>Unused; 0.</summary>
        public int Reserved;
    }
}
