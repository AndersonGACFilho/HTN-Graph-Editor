namespace HtnGraph.Conditions
{
    /// <summary>Comparison operator of a condition.</summary>
    public enum ConditionOperator
    {
        /// <summary>Equal (=).</summary>
        Equal,

        /// <summary>Not equal (!=).</summary>
        NotEqual,

        /// <summary>Greater than (&gt;); numbers only.</summary>
        Greater,

        /// <summary>Less than (&lt;); numbers only.</summary>
        Less,

        /// <summary>Greater than or equal (&gt;=); numbers only.</summary>
        GreaterOrEqual,

        /// <summary>Less than or equal (&lt;=); numbers only.</summary>
        LessOrEqual,
    }
}
