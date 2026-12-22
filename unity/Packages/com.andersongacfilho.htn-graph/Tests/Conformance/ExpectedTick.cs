namespace HtnGraph.Tests.Conformance
{
    using System.Collections.Generic;

    /// <summary>Expected record of one tick.</summary>
    public sealed class ExpectedTick
    {
        /// <summary>Tick number, starting at 1.</summary>
        public int Tick { get; set; }

        /// <summary>Primitive ID executed in the tick, or null.</summary>
        public string Task { get; set; }

        /// <summary>Status of the action: running, success, failure, or null.</summary>
        public string Status { get; set; }

        /// <summary>Whether the agent built a plan in the tick.</summary>
        public bool Replanned { get; set; }

        /// <summary>Primitive IDs of the plan in effect, from its start.</summary>
        public List<string> Planned { get; set; }

        /// <summary>Primitive IDs left after the tick.</summary>
        public List<string> Remaining { get; set; }

        /// <summary>Violation found in the tick, or null when none.</summary>
        public ExpectedViolation Violation { get; set; }
    }
}
