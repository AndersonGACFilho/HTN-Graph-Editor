namespace HtnGraph.Native
{
    using System.Runtime.InteropServices;

    /// <summary>Blittable mirror of <c>htn_unsatisfied</c> (32 bytes): one entry of an unsatisfied-condition report.</summary>
    [StructLayout(LayoutKind.Sequential)]
    public struct HtnNativeUnsatisfied
    {
        /// <summary>Constraint id.</summary>
        public int Constraint;

        /// <summary>Index of the failed condition in the constraint; -1 for free logic.</summary>
        public int Condition;

        /// <summary>Key id of the failed condition; -1 for free logic.</summary>
        public int Key;

        /// <summary>1 when the key was present (its value in <see cref="Actual"/>), 0 when missing.</summary>
        public int HasActual;

        /// <summary>The value the state held; a String holds an id of the evaluated state.</summary>
        public HtnNativeValue Actual;
    }
}
