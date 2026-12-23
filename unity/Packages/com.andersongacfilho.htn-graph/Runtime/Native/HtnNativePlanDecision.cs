namespace HtnGraph.Native
{
    using System;
    using System.Runtime.InteropServices;

    /// <summary>
    /// Blittable mirror of <c>htn_plan_decision</c>: the payload of the plan-decided event, the returned
    /// records and their candidate pool, valid during the event callback only.
    /// </summary>
    [StructLayout(LayoutKind.Sequential)]
    public struct HtnNativePlanDecision
    {
        /// <summary>Number of records at <see cref="Records"/>.</summary>
        public int RecordCount;

        /// <summary>Number of entries at <see cref="Candidates"/>.</summary>
        public int CandidateCount;

        /// <summary>The records (<see cref="HtnNativeRecord"/>), children before their parent.</summary>
        public IntPtr Records;

        /// <summary>The candidate pool the records index.</summary>
        public IntPtr Candidates;
    }
}
