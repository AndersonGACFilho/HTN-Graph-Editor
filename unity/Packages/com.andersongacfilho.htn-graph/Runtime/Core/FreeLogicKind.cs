namespace HtnGraph
{
    /// <summary>How a free-logic constraint or effect set was written.</summary>
    public enum FreeLogicKind
    {
        /// <summary>A lambda passed to Constraint.Custom or EffectSet.Custom (form 5).</summary>
        Lambda,

        /// <summary>A ConstraintBase or EffectBase subclass (form 6).</summary>
        Class,
    }
}
