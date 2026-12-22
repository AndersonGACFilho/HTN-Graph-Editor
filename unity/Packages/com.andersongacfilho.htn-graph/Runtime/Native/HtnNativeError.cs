namespace HtnGraph.Native
{
    using System.Runtime.InteropServices;

    /// <summary>Blittable mirror of <c>htn_error</c> (48 bytes): details of the last native failure.</summary>
    [StructLayout(LayoutKind.Sequential)]
    public struct HtnNativeError
    {
        /// <summary>The status code.</summary>
        public int Code;

        /// <summary>Task or method id involved, or -1.</summary>
        public int Element;

        /// <summary>0 none, 1 task, 2 method.</summary>
        public int ElementKind;

        /// <summary>Interned key involved, or -1.</summary>
        public int Key;

        /// <summary>Condition or effect operator involved, or -1.</summary>
        public int Operator;

        /// <summary>0 none, 1 condition operator, 2 effect operator.</summary>
        public int OperatorKind;

        /// <summary>Kind of the left operand of a type error, or -1.</summary>
        public int LeftKind;

        /// <summary>Kind of the right operand of a type error, or -1.</summary>
        public int RightKind;

        /// <summary>Left operand of an overflow, or the code a callback returned.</summary>
        public long A;

        /// <summary>Right operand of an overflow.</summary>
        public long B;
    }
}
