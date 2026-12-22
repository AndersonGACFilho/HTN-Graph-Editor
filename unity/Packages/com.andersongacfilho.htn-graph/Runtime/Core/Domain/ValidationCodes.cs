namespace HtnGraph.Domain
{
    /// <summary>Stable codes of the built-in validation rules.</summary>
    public static class ValidationCodes
    {
        /// <summary>A primitive has no action bound.</summary>
        public const string PrimitiveWithoutAction = "primitive-without-action";

        /// <summary>A primitive's action ID is not registered.</summary>
        public const string UnregisteredAction = "unregistered-action";

        /// <summary>An invariant key is written by an effect in the method's own subtree.</summary>
        public const string InvariantWrittenInSubtree = "invariant-written-in-subtree";

        /// <summary>A recursion has no condition on its path.</summary>
        public const string UnguardedRecursion = "unguarded-recursion";

        /// <summary>A method ID's prefix is not its compound's ID.</summary>
        public const string MethodIdPrefixMismatch = "method-id-prefix-mismatch";

        /// <summary>A key is tested by both a precondition and an invariant of one method.</summary>
        public const string PreconditionInvariantSameKey = "precondition-invariant-same-key";

        /// <summary>A method has no subtasks.</summary>
        public const string MethodWithoutSubtasks = "method-without-subtasks";

        /// <summary>A constraint or effect set is free logic and opaque to data-based tools.</summary>
        public const string OpaqueLogic = "opaque-logic";
    }
}
