namespace HtnGraph.Native
{
    using System.Runtime.InteropServices;

    /// <summary>Blittable mirror of <c>htn_condition</c> (24 bytes): <c>key op expected</c>.</summary>
    [StructLayout(LayoutKind.Sequential)]
    public struct HtnNativeCondition
    {
        /// <summary>Key id.</summary>
        public int Key;

        /// <summary>Condition operator code (the order of <c>ConditionOperator</c>).</summary>
        public int Operator;

        /// <summary>Expected value; a String holds a literal id of the domain.</summary>
        public HtnNativeValue Expected;
    }
}
