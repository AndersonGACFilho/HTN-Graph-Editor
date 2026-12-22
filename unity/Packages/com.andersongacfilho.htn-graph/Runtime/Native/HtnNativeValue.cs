namespace HtnGraph.Native
{
    using System.Runtime.InteropServices;

    /// <summary>
    /// Blittable mirror of <c>htn_value</c> (16 bytes): Bool, Int and String (an interned string id)
    /// use <see cref="Int"/>, Float uses <see cref="Float"/>.
    /// </summary>
    [StructLayout(LayoutKind.Explicit, Size = 16)]
    public struct HtnNativeValue
    {
        /// <summary>Kind code: 0 Bool, 1 Int, 2 Float, 3 String (the order of <c>WorldValueKind</c>).</summary>
        [FieldOffset(0)]
        public int Kind;

        /// <summary>Payload of Bool (0 or 1), Int, and String (its id).</summary>
        [FieldOffset(8)]
        public long Int;

        /// <summary>Payload of Float.</summary>
        [FieldOffset(8)]
        public double Float;
    }
}
