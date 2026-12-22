namespace HtnGraph.Native
{
    using System.Runtime.InteropServices;

    /// <summary>Blittable mirror of <c>htn_effect</c> (48 bytes): <c>key op= operand</c> with an optional default.</summary>
    [StructLayout(LayoutKind.Sequential)]
    public struct HtnNativeEffect
    {
        /// <summary>Key id.</summary>
        public int Key;

        /// <summary>Effect operator code (the order of <c>EffectOperator</c>).</summary>
        public int Operator;

        /// <summary>Operand; a String holds a literal id of the domain.</summary>
        public HtnNativeValue Operand;

        /// <summary>1 when <see cref="Default"/> is the start value for a missing key, 0 for none.</summary>
        public int HasDefault;

        /// <summary>Padding; always 0.</summary>
        public int Reserved;

        /// <summary>Start value for a missing key, read only when <see cref="HasDefault"/> is 1.</summary>
        public HtnNativeValue Default;
    }
}
