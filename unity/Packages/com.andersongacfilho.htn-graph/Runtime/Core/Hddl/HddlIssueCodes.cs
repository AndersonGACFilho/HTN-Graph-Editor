namespace HtnGraph.Hddl
{
    /// <summary>Codes of the issues an HDDL import reports.</summary>
    public static class HddlIssueCodes
    {
        /// <summary>Malformed text; the message gives line and column (Error).</summary>
        public const string Syntax = "hddl-syntax";

        /// <summary>A requirement flag the importer does not support (Warning).</summary>
        public const string UnsupportedRequirement = "hddl-unsupported-requirement";

        /// <summary>Parameters, constants or objects: lifted HDDL is not supported (Error).</summary>
        public const string Parameters = "hddl-parameters";

        /// <summary>A partially ordered task network was linearized (Warning).</summary>
        public const string PartialOrder = "hddl-partial-order";

        /// <summary>The ordering constraints of a task network form a cycle (Error).</summary>
        public const string OrderingCycle = "hddl-ordering-cycle";

        /// <summary>A construct outside the supported fragment (Error).</summary>
        public const string UnsupportedConstruct = "hddl-unsupported-construct";

        /// <summary>A method with non-empty :constraints (Error).</summary>
        public const string MethodConstraints = "hddl-method-constraints";

        /// <summary>A predicate used without declaration, declared implicitly (Warning).</summary>
        public const string UndeclaredPredicate = "hddl-undeclared-predicate";

        /// <summary>A reference to a task or action that does not exist (Error).</summary>
        public const string UnknownTask = "hddl-unknown-task";

        /// <summary>A structured comment that was not applied (Warning).</summary>
        public const string CommentIgnored = "hddl-comment-ignored";

        /// <summary>An HDDL name changed to become a plugin id (Info).</summary>
        public const string IdSanitized = "hddl-id-sanitized";

        /// <summary>A problem :goal, which the plugin does not use (Warning).</summary>
        public const string GoalIgnored = "hddl-goal-ignored";

        /// <summary>Two elements of one kind with the same name or id (Error).</summary>
        public const string Duplicate = "hddl-duplicate";

        /// <summary>Method preconditions without the :htn-method-prec requirement (Info).</summary>
        public const string MethodPrecUndeclared = "hddl-method-prec-undeclared";

        /// <summary>The :effects keyword, read as :effect (Info).</summary>
        public const string EffectsKeyword = "hddl-effects-keyword";

        /// <summary>A problem for another domain, or for a failed domain import (Error).</summary>
        public const string DomainMismatch = "hddl-domain-mismatch";
    }
}
