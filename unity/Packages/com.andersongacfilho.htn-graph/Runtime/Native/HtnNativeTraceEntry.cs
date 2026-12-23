namespace HtnGraph.Native
{
    using System;
    using System.Runtime.InteropServices;

    /// <summary>
    /// Blittable mirror of <c>htn_trace_entry</c>: the payload of the trace event (C#
    /// <c>PlanningTraceEntry</c>), a view valid during the event callback only. Fields that do not apply to
    /// the kind are -1 or empty.
    /// </summary>
    [StructLayout(LayoutKind.Sequential)]
    public struct HtnNativeTraceEntry
    {
        /// <summary>Kind, as the C# core's <c>PlanningTraceKind</c> values.</summary>
        public int Kind;

        /// <summary>Depth of the task.</summary>
        public int Depth;

        /// <summary>Root, compound or primitive concerned (index -1 for a root of an unknown type).</summary>
        public HtnNativeTaskRef Task;

        /// <summary>Method applied or failed.</summary>
        public int Method;

        /// <summary>Plan index of a planned primitive or start of an applied method.</summary>
        public int Start;

        /// <summary>End of an applied method's span.</summary>
        public int End;

        /// <summary>Number of feasible methods.</summary>
        public int FeasibleCount;

        /// <summary>Number of offered methods.</summary>
        public int OfferedCount;

        /// <summary>Number of infeasible methods.</summary>
        public int InfeasibleCount;

        /// <summary>Number of failed conditions.</summary>
        public int ConditionCount;

        /// <summary>Padding; always 0.</summary>
        public int Reserved;

        /// <summary>Feasible method indices, port order.</summary>
        public IntPtr Feasible;

        /// <summary>The strategy's order.</summary>
        public IntPtr Offered;

        /// <summary>Methods filtered out (<see cref="HtnNativeInfeasible"/>), port order.</summary>
        public IntPtr Infeasible;

        /// <summary>Failed conditions (<see cref="HtnNativeUnsatisfied"/>).</summary>
        public IntPtr Conditions;

        /// <summary>The simulated state, read-only.</summary>
        public IntPtr State;
    }
}
