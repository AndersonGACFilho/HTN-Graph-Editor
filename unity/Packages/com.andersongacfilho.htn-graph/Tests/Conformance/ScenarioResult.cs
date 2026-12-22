namespace HtnGraph.Tests.Conformance
{
    using System.Collections.Generic;
    using Newtonsoft.Json;

    /// <summary>Result of running a scenario; the same shape serves the expectation and the harness output.</summary>
    public sealed class ScenarioResult
    {
        /// <summary>Why the episode stopped: goal, failure, no_plan, stall or budget.</summary>
        public string End { get; set; }

        /// <summary>Ticks executed.</summary>
        public int Ticks { get; set; }

        /// <summary>Whether the episode reached its goal.</summary>
        public bool Succeeded { get; set; }

        /// <summary>Decompositions kept by each plan built, in build order; each list in planner emission order.</summary>
        public List<List<ExpectedDecomposition>> Plans { get; set; }

        /// <summary>Planning counters of each plan built, in build order.</summary>
        public List<ExpectedPlanStats> PlanStats { get; set; }

        /// <summary>Planning cost summed over the episode.</summary>
        public ExpectedPlanningCost Cost { get; set; }

        /// <summary>One record per tick that executed (fixture field "ticksLog").</summary>
        [JsonProperty("ticksLog")]
        public List<ExpectedTick> TickLog { get; set; }

        /// <summary>Method returns per plan segment; null when the scenario has no rewards.</summary>
        public List<ExpectedPlanReturns> Returns { get; set; }

        /// <summary>One entry per tick whose result has a replan; null when the fixture does not check replans.</summary>
        public List<ExpectedReplan> Replans { get; set; }

        /// <summary>OnAbort calls in order; null when the fixture does not check aborts.</summary>
        public List<ExpectedAbort> Aborts { get; set; }
    }
}
