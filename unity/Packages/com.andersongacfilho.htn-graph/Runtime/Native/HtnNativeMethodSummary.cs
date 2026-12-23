namespace HtnGraph.Native
{
    using System.Runtime.InteropServices;

    /// <summary>Blittable mirror of <c>htn_method_summary</c> (16 bytes): the shape of a method.</summary>
    [StructLayout(LayoutKind.Sequential)]
    public struct HtnNativeMethodSummary
    {
        /// <summary>Index of the compound whose methods include it.</summary>
        public int Compound;

        /// <summary>Number of preconditions.</summary>
        public int PreconditionCount;

        /// <summary>Number of invariants.</summary>
        public int InvariantCount;

        /// <summary>Number of subtasks.</summary>
        public int SubtaskCount;
    }
}
