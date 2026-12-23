namespace HtnGraph.Native
{
    using System.Runtime.InteropServices;

    /// <summary>Blittable mirror of <c>htn_plan_cursor</c> (24 bytes): the shape and cursor of an executable plan.</summary>
    [StructLayout(LayoutKind.Sequential)]
    public struct HtnNativePlanCursor
    {
        /// <summary>Every task, executed ones included.</summary>
        public int TaskCount;

        /// <summary>Number of decomposition records.</summary>
        public int RecordCount;

        /// <summary>Size of the plan's candidate pool.</summary>
        public int CandidateCount;

        /// <summary>The cursor: tasks that already succeeded.</summary>
        public int ExecutedCount;

        /// <summary>Primitive id at the cursor, -1 when the plan is complete.</summary>
        public int Current;

        /// <summary>1 when the task at the cursor runs, 0 otherwise.</summary>
        public int CurrentStarted;
    }
}
