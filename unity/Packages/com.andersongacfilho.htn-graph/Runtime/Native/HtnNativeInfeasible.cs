namespace HtnGraph.Native
{
    using System.Runtime.InteropServices;

    /// <summary>
    /// Blittable mirror of <c>htn_infeasible</c> (16 bytes): a method filtered out of an expansion, whose
    /// failed conditions are a slice of its trace entry's conditions.
    /// </summary>
    [StructLayout(LayoutKind.Sequential)]
    public struct HtnNativeInfeasible
    {
        /// <summary>Method index.</summary>
        public int Method;

        /// <summary>First failed condition in the entry's conditions.</summary>
        public int ConditionStart;

        /// <summary>Number of failed conditions: preconditions, then invariants.</summary>
        public int ConditionCount;

        /// <summary>Padding; always 0.</summary>
        public int Reserved;
    }
}
