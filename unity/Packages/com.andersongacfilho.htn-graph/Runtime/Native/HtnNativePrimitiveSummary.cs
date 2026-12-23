namespace HtnGraph.Native
{
    using System.Runtime.InteropServices;

    /// <summary>Blittable mirror of <c>htn_primitive_summary</c> (16 bytes): the shape of a primitive.</summary>
    [StructLayout(LayoutKind.Sequential)]
    public struct HtnNativePrimitiveSummary
    {
        /// <summary>1 when an action ID is bound.</summary>
        public int HasAction;

        /// <summary>Number of preconditions.</summary>
        public int PreconditionCount;

        /// <summary>Number of effect sets.</summary>
        public int EffectSetCount;

        /// <summary>Padding; always 0.</summary>
        public int Reserved;
    }
}
