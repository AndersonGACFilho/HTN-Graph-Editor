namespace HtnGraph.Native
{
    using System.Runtime.InteropServices;

    /// <summary>Blittable mirror of <c>htn_compound_summary</c> (8 bytes): the shape of a compound.</summary>
    [StructLayout(LayoutKind.Sequential)]
    public struct HtnNativeCompoundSummary
    {
        /// <summary>Number of methods.</summary>
        public int MethodCount;

        /// <summary>1 when tagged Behavior.</summary>
        public int IsBehavior;
    }
}
