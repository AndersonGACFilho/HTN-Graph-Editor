namespace HtnGraph.Native
{
    using System;
    using System.Runtime.InteropServices;

    /// <summary>Blittable mirror of <c>htn_shared_fact</c> (ABI 8): a shared fact, valid during the call; a String value travels as text.</summary>
    [StructLayout(LayoutKind.Sequential)]
    public struct HtnNativeSharedFact
    {
        /// <summary>The value; for a String its id is not meaningful (see <see cref="Text"/>).</summary>
        public HtnNativeValue Value;

        /// <summary>Bytes at <see cref="Key"/>.</summary>
        public int KeyLength;

        /// <summary>Bytes at <see cref="Text"/>.</summary>
        public int TextLength;

        /// <summary>UTF-8 key, not terminated.</summary>
        public IntPtr Key;

        /// <summary>UTF-8 text of a String value, not terminated.</summary>
        public IntPtr Text;
    }
}
