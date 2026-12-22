namespace HtnGraph.Execution
{
    using System;

    /// <summary>A request to repair the plan at a position.</summary>
    public readonly struct PartialReplanRequest
    {
        /// <summary>Creates a request.</summary>
        /// <param name="trigger">InfeasibleTask, UnjustifiedMethod or ActionFailed.</param>
        /// <param name="absolutePosition">Absolute plan position of the failure (cursor for ActionFailed).</param>
        /// <param name="violation">The violation, for InfeasibleTask and UnjustifiedMethod; null otherwise.</param>
        /// <exception cref="ArgumentException">Trigger other than InfeasibleTask, UnjustifiedMethod or ActionFailed.</exception>
        public PartialReplanRequest(ReplanTrigger trigger, int absolutePosition, PlanViolation violation)
        {
            if (trigger != ReplanTrigger.InfeasibleTask && trigger != ReplanTrigger.UnjustifiedMethod && trigger != ReplanTrigger.ActionFailed)
            {
                throw new ArgumentException("A partial replan serves InfeasibleTask, UnjustifiedMethod or ActionFailed, not " + trigger + ".", nameof(trigger));
            }

            Trigger = trigger;
            AbsolutePosition = absolutePosition;
            Violation = violation;
        }

        /// <summary>The trigger.</summary>
        public ReplanTrigger Trigger { get; }

        /// <summary>Absolute plan position of the failure (cursor for ActionFailed).</summary>
        public int AbsolutePosition { get; }

        /// <summary>The violation, for InfeasibleTask and UnjustifiedMethod; null otherwise.</summary>
        public PlanViolation Violation { get; }
    }
}
