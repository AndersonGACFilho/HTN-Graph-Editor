namespace HtnGraph.Native
{
    using System.Runtime.InteropServices;

    /// <summary>Blittable mirror of <c>htn_error</c> (64 bytes): details of the last native failure.</summary>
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

        /// <summary>Constraint or effect set id involved, or -1.</summary>
        public int Group;

        /// <summary>0 none, 1 constraint, 2 effect set (for a duplicate name: the library).</summary>
        public int GroupKind;

        /// <summary>Which argument an Argument failure is about (<c>HTN_ARG_*</c>), or 0.</summary>
        public int Argument;

        /// <summary>Padding; always 0.</summary>
        public int Reserved;

        /// <summary>
        /// Left operand of an overflow; the code a callback returned, an effect set type or a source
        /// line; the trial depth before a free-logic effect set.
        /// </summary>
        public long A;

        /// <summary>Right operand of an overflow, or the trial depth after a free-logic effect set.</summary>
        public long B;
    }
}
