namespace HtnGraph.Hddl
{
    /// <summary>Kind of information an export could not express in HDDL.</summary>
    public enum HddlLossKind
    {
        /// <summary>A Method invariant was exported as an ordinary precondition.</summary>
        InvariantAsPrecondition,

        /// <summary>The PlanOnly / PlanAndExecute type of an effect set.</summary>
        EffectType,

        /// <summary>A condition on a non-boolean value or with an ordering operator.</summary>
        NonBooleanCondition,

        /// <summary>A Set effect with a non-boolean value.</summary>
        NonBooleanEffect,

        /// <summary>An arithmetic effect (Add, Subtract, Multiply, Divide, Modulo, Power, FloorDivide).</summary>
        ArithmeticEffect,

        /// <summary>A Not effect, whose result depends on the current value.</summary>
        NotEffect,

        /// <summary>The action bound to a Primitive and its parameters.</summary>
        ActionBinding,

        /// <summary>The Behavior tag of a Compound.</summary>
        BehaviorTag,

        /// <summary>Names of constraints and effect sets; HDDL flattens them into literals.</summary>
        Grouping,

        /// <summary>An identifier or key renamed to be a valid HDDL name.</summary>
        Renamed,

        /// <summary>The display name of a Compound, Method or Primitive (HDDL keeps only identifiers).</summary>
        DisplayName,

        /// <summary>A non-boolean fact of the initial state (problem export).</summary>
        NonBooleanFact,

        /// <summary>A free-logic constraint or effect set (#59), which has no symbolic form; never preserved.</summary>
        FreeLogic,
    }
}
