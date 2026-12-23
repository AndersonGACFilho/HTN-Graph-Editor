namespace HtnGraph.Native
{
    using System;
    using HtnGraph.Conditions;
    using HtnGraph.Execution;

    /// <summary>
    /// Settings of one <see cref="NativeCoreAgent"/>: the C# <see cref="HtnAgentOptions"/> with immediate full
    /// replanning (the native agent has no partial replanning or replan policy yet, #74).
    /// </summary>
    public sealed class NativeAgentOptions
    {
        /// <summary>Creates options.</summary>
        /// <param name="goal">Condition group that stops the agent with GoalReached when it holds; null for none.</param>
        /// <param name="stallLimit">Consecutive Failure statuses that stop the agent with Stalled; at least 1.</param>
        /// <param name="validateOnlyWhenChanged">Validate only when the blackboard changed or an action ended (true), or on every tick.</param>
        /// <param name="planningQueue">Queue the agent plans through; null plans immediately.</param>
        /// <param name="authority">Authority consulted every tick; null means LocalAuthority.Instance.</param>
        /// <exception cref="ArgumentOutOfRangeException">stallLimit is below 1.</exception>
        public NativeAgentOptions(
            Constraint goal = null,
            int stallLimit = HtnAgentOptions.DefaultStallLimit,
            bool validateOnlyWhenChanged = true,
            NativePlanningQueue planningQueue = null,
            IAuthority authority = null)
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
        }

        /// <summary>Goal condition group, or null.</summary>
        public Constraint Goal { get; }

        /// <summary>Consecutive failing ticks that stall the agent.</summary>
        public int StallLimit { get; }

        /// <summary>Whether validation runs only after a change or an ended action.</summary>
        public bool ValidateOnlyWhenChanged { get; }

        /// <summary>Queue the agent plans through, or null.</summary>
        public NativePlanningQueue PlanningQueue { get; }

        /// <summary>Authority consulted every tick.</summary>
        public IAuthority Authority { get; }
    }
}
