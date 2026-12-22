namespace HtnGraph.Native
{
    using System.Runtime.InteropServices;

    /// <summary>Blittable mirror of <c>htn_group_info</c> (24 bytes): the shape of a constraint or effect set.</summary>
    [StructLayout(LayoutKind.Sequential)]
    public struct HtnNativeGroupInfo
    {
        /// <summary>Number of conditions or effects; 0 for free logic.</summary>
        public int Count;

        /// <summary>1 for free logic, 0 for data.</summary>
        public int Opaque;

        /// <summary>Effect set type (the order of <c>EffectType</c>); 0 for a constraint.</summary>
        public int Type;

        /// <summary>0 lambda, 1 class for free logic; -1 for data.</summary>
        public int OriginKind;

        /// <summary>Line of a lambda; 0 otherwise.</summary>
        public int SourceLine;

        /// <summary>Padding; always 0.</summary>
        public int Reserved;
    }
}
