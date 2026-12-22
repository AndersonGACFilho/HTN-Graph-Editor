namespace HtnGraph
{
    using System;
    using HtnGraph.Effects;
    using HtnGraph.World;

    /// <summary>An effect other than Set targets a missing key and declares no Default.</summary>
    public sealed class MissingWorldKeyException : Exception
    {
        /// <summary>Creates the exception for a key and operator.</summary>
        /// <param name="key">The missing key.</param>
        /// <param name="op">The operator that needed a current value.</param>
        public MissingWorldKeyException(string key, EffectOperator op)
            : base("Cannot apply operator '" + OperatorSymbols.ToSymbol(op) + "' to missing world state key '"
                + key + "' without a Default.")
        {
            Key = key;
            Operator = op;
        }

        /// <summary>The missing key.</summary>
        public string Key { get; }

        /// <summary>The operator that needed a current value.</summary>
        public EffectOperator Operator { get; }
    }
}
