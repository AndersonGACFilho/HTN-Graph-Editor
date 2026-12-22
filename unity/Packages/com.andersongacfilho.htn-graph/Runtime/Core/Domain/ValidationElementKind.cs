namespace HtnGraph.Domain
{
    /// <summary>Kind of domain element an issue points at.</summary>
    public enum ValidationElementKind
    {
        /// <summary>The domain itself.</summary>
        Domain,

        /// <summary>A compound task.</summary>
        Compound,

        /// <summary>A method.</summary>
        Method,

        /// <summary>A primitive task.</summary>
        Primitive,

        /// <summary>A named constraint.</summary>
        Constraint,

        /// <summary>A named effect set.</summary>
        EffectSet,
    }
}
