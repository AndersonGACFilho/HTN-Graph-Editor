namespace HtnGraph.Native
{
    using System.Runtime.InteropServices;

    /// <summary>Blittable mirror of <c>htn_task_ref</c> (8 bytes): a primitive or compound of a domain by index.</summary>
    [StructLayout(LayoutKind.Sequential)]
    public struct HtnNativeTaskRef
    {
        /// <summary>0 primitive, 1 compound (<c>HTN_TASK_*</c>).</summary>
        public int Kind;

        /// <summary>Index among the domain's primitives or compounds.</summary>
        public int Index;
    }
}
