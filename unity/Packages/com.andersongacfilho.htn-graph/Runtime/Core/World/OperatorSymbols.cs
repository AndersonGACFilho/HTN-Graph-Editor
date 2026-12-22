namespace HtnGraph.World
{
    using System;
    using HtnGraph.Conditions;
    using HtnGraph.Effects;

    /// <summary>Maps operators to and from the spec's symbols (=, !=, +, //, not, ...).</summary>
    public static class OperatorSymbols
    {
        /// <summary>Returns the spec symbol of a condition operator.</summary>
        /// <param name="op">The operator.</param>
        /// <returns>One of =, !=, &gt;, &lt;, &gt;=, &lt;=.</returns>
        /// <exception cref="ArgumentOutOfRangeException">op is outside the enum.</exception>
        public static string ToSymbol(ConditionOperator op)
        {
            switch (op)
            {
                case ConditionOperator.Equal:
                    return "=";
                case ConditionOperator.NotEqual:
                    return "!=";
                case ConditionOperator.Greater:
                    return ">";
                case ConditionOperator.Less:
                    return "<";
                case ConditionOperator.GreaterOrEqual:
                    return ">=";
                case ConditionOperator.LessOrEqual:
                    return "<=";
                default:
                    throw new ArgumentOutOfRangeException(nameof(op), op, "Invalid condition operator");
            }
        }

        /// <summary>Returns the spec symbol of an effect operator.</summary>
        /// <param name="op">The operator.</param>
        /// <returns>One of =, +, -, *, /, %, **, //, not.</returns>
        /// <exception cref="ArgumentOutOfRangeException">op is outside the enum.</exception>
        public static string ToSymbol(EffectOperator op)
        {
            switch (op)
            {
                case EffectOperator.Set:
                    return "=";
                case EffectOperator.Add:
                    return "+";
                case EffectOperator.Subtract:
                    return "-";
                case EffectOperator.Multiply:
                    return "*";
                case EffectOperator.Divide:
                    return "/";
                case EffectOperator.Modulo:
                    return "%";
                case EffectOperator.Power:
                    return "**";
                case EffectOperator.FloorDivide:
                    return "//";
                case EffectOperator.Not:
                    return "not";
                default:
                    throw new ArgumentOutOfRangeException(nameof(op), op, "Invalid effect operator");
            }
        }

        /// <summary>Parses a condition symbol; false for anything else.</summary>
        /// <param name="symbol">The spec symbol, or null.</param>
        /// <param name="op">The parsed operator; Equal when parsing fails.</param>
        /// <returns>Whether the symbol is a condition operator.</returns>
        public static bool TryParseCondition(string symbol, out ConditionOperator op)
        {
            switch (symbol)
            {
                case "=":
                    op = ConditionOperator.Equal;
                    return true;
                case "!=":
                    op = ConditionOperator.NotEqual;
                    return true;
                case ">":
                    op = ConditionOperator.Greater;
                    return true;
                case "<":
                    op = ConditionOperator.Less;
                    return true;
                case ">=":
                    op = ConditionOperator.GreaterOrEqual;
                    return true;
                case "<=":
                    op = ConditionOperator.LessOrEqual;
                    return true;
                default:
                    op = ConditionOperator.Equal;
                    return false;
            }
        }

        /// <summary>Parses an effect symbol; false for anything else.</summary>
        /// <param name="symbol">The spec symbol, or null.</param>
        /// <param name="op">The parsed operator; Set when parsing fails.</param>
        /// <returns>Whether the symbol is an effect operator.</returns>
        public static bool TryParseEffect(string symbol, out EffectOperator op)
        {
            switch (symbol)
            {
                case "=":
                    op = EffectOperator.Set;
                    return true;
                case "+":
                    op = EffectOperator.Add;
                    return true;
                case "-":
                    op = EffectOperator.Subtract;
                    return true;
                case "*":
                    op = EffectOperator.Multiply;
                    return true;
                case "/":
                    op = EffectOperator.Divide;
                    return true;
                case "%":
                    op = EffectOperator.Modulo;
                    return true;
                case "**":
                    op = EffectOperator.Power;
                    return true;
                case "//":
                    op = EffectOperator.FloorDivide;
                    return true;
                case "not":
                    op = EffectOperator.Not;
                    return true;
                default:
                    op = EffectOperator.Set;
                    return false;
            }
        }
    }
}
