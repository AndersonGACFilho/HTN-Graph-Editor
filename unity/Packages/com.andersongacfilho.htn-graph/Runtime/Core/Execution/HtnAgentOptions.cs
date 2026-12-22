namespace HtnGraph.Execution
{
    using System;
    using HtnGraph.Conditions;

    /// <summary>Settings of one agent.</summary>
    public sealed class HtnAgentOptions
    {
        /// <summary>Default number of consecutive failing ticks that stall the agent.</summary>
        public const int DefaultStallLimit = 5;

        /// <summary>Creates options.</summary>
        /// <param name="goal">Condition group that stops the agent with GoalReached when it holds; null for none.</param>
        /// <param name="stallLimit">Consecutive Failure statuses that stop the agent with Stalled; at least 1.</param>
        /// <param name="validateOnlyWhenChanged">Validate only when the blackboard changed or an action ended (true), or on every tick.</param>
        /// <param name="planningQueue">Queue the agent plans through; null plans immediately.</param>
        /// <param name="authority">Authority consulted every tick; null means LocalAuthority.Instance.</param>
        /// <param name="replanMode">How a plan that stopped being valid is repaired; Full reproduces the spec.</param>
        /// <param name="replanPolicy">Decides whether an unjustified method replans now; null means a new ImmediateReplanPolicy per agent.</param>
        /// <exception cref="ArgumentOutOfRangeException">stallLimit is below 1.</exception>
        public HtnAgentOptions(
            Constraint goal = null,
            int stallLimit = DefaultStallLimit,
            bool validateOnlyWhenChanged = true,
            PlanningQueue planningQueue = null,
            IAuthority authority = null,
            ReplanMode replanMode = ReplanMode.Partial,
            IReplanPolicy replanPolicy = null)
        {
            if (stallLimit < 1)
            {
                throw new ArgumentOutOfRangeException(nameof(stallLimit), stallLimit, "Must be at least 1.");
            }

            Goal = goal;
            StallLimit = stallLimit;
            ValidateOnlyWhenChanged = validateOnlyWhenChanged;
            PlanningQueue = planningQueue;
            Authority = authority ?? LocalAuthority.Instance;
            ReplanMode = replanMode;
            ReplanPolicy = replanPolicy;
        }

        /// <summary>Goal condition group, or null.</summary>
        public Constraint Goal { get; }

        /// <summary>Consecutive failing ticks that stall the agent.</summary>
        public int StallLimit { get; }

        /// <summary>Whether validation runs only after a change or an ended action.</summary>
        public bool ValidateOnlyWhenChanged { get; }

        /// <summary>Queue the agent plans through, or null.</summary>
        public PlanningQueue PlanningQueue { get; }

        /// <summary>Authority consulted every tick.</summary>
        public IAuthority Authority { get; }

        /// <summary>How a plan that stopped being valid is repaired.</summary>
        public ReplanMode ReplanMode { get; }

        /// <summary>Policy for unjustified methods, or null for the immediate policy.</summary>
        public IReplanPolicy ReplanPolicy { get; }
    }
}
