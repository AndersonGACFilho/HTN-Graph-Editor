namespace HtnGraph.Native
{
    using System.Runtime.InteropServices;

    /// <summary>Blittable mirror of <c>htn_record</c> (24 bytes): one decomposition of the last plan.</summary>
    [StructLayout(LayoutKind.Sequential)]
    public struct HtnNativeRecord
    {
        /// <summary>Method id.</summary>
        public int Method;

        /// <summary>Compound task id.</summary>
        public int Compound;

        /// <summary>First plan index of the span.</summary>
        public int Start;

        /// <summary>Plan index after the span.</summary>
        public int End;

        /// <summary>Depth of the compound (roots are 0).</summary>
        public int Depth;

        /// <summary>Padding; always 0.</summary>
        public int Reserved;
    }
}
