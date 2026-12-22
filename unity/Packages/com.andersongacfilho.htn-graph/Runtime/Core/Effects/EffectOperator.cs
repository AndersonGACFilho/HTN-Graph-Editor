namespace HtnGraph.Effects
{
    /// <summary>Operator of an effect on one world state key.</summary>
    public enum EffectOperator
    {
        /// <summary>Assigns the operand (=).</summary>
        Set,

        /// <summary>Adds the operand (+).</summary>
        Add,

        /// <summary>Subtracts the operand (-).</summary>
        Subtract,

        /// <summary>Multiplies by the operand (*).</summary>
        Multiply,

        /// <summary>Divides by the operand; the result is always Float (/).</summary>
        Divide,

        /// <summary>Remainder with the sign of the divisor (%).</summary>
        Modulo,

        /// <summary>Raises to the operand (**).</summary>
        Power,

        /// <summary>Division rounded down (//).</summary>
        FloorDivide,

        /// <summary>Negates the current Bool; the operand is ignored (not).</summary>
        Not,
    }
}
