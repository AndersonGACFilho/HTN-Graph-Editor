namespace HtnGraph.Tests.Support
{
    using System;
    using System.Collections.Generic;
    using HtnGraph.Conditions;
    using HtnGraph.Domain;
    using HtnGraph.Execution;
    using HtnGraph.Planning;
    using HtnGraph.World;

    /// <summary>
    /// What an <see cref="AgentParity"/> agent is made of: a domain (built fresh for each core), roots, strategy,
    /// options, initial blackboard, scripted action statuses, hooks and what is subscribed.
    /// </summary>
    public sealed class AgentSpec
    {
        /// <summary>Agent ID.</summary>
        public string Id { get; set; } = "guard";

        /// <summary>Builds the C# domain.</summary>
        public Func<HtnGraph.Domain.Domain> Domain { get; set; }

        /// <summary>Picks the roots from the domain.</summary>
        public Func<HtnGraph.Domain.Domain, ITask[]> Roots { get; set; }

        /// <summary>Makes the strategy; null for depth-first.</summary>
        public Func<IMethodSelectionStrategy> Strategy { get; set; }

        /// <summary>Planner options, or null.</summary>
        public PlannerOptions PlannerOptions { get; set; }

        /// <summary>Initial blackboard.</summary>
        public (string Key, WorldValue Value)[] State { get; set; }

        /// <summary>Statuses each action ID returns on successive ticks (then Success; -1 throws).</summary>
        public Dictionary<string, TaskStatus[]> Scripts { get; set; }

        /// <summary>The action IDs registered; null registers every action ID of the domain.</summary>
        public Func<HtnGraph.Domain.Domain, IEnumerable<string>> ActionIds { get; set; }

        /// <summary>Called in every action phase ("OnStart", "Tick", "OnEnd:Success", "OnAbort") with the action ID.</summary>
        public Action<string, string, AgentContext> Hook { get; set; }

        /// <summary>Goal, or null.</summary>
        public Constraint Goal { get; set; }

        /// <summary>Stall limit.</summary>
        public int StallLimit { get; set; } = HtnAgentOptions.DefaultStallLimit;

        /// <summary>Whether validation runs only after a change.</summary>
        public bool ValidateOnlyWhenChanged { get; set; } = true;

        /// <summary>Index of the planning queue, or -1.</summary>
        public int Queue { get; set; } = -1;

        /// <summary>Whether the agent uses a switchable authority (otherwise the local one).</summary>
        public bool SwitchableAuthority { get; set; }

        /// <summary>Seed of the context's generator.</summary>
        public int Seed { get; set; } = 1;

        /// <summary>Whether the agent events are logged.</summary>
        public bool Subscribe { get; set; } = true;

        /// <summary>Whether the planner events are logged.</summary>
        public bool SubscribePlanner { get; set; } = true;

        /// <summary>Whether the agent's log lines (AgentLogging) are logged.</summary>
        public bool Logging { get; set; } = true;

        /// <summary>Subscribes a Ticked handler that throws.</summary>
        public bool ThrowOnTicked { get; set; }

        /// <summary>Subscribes a PlanDecided handler that throws.</summary>
        public bool ThrowOnPlanDecided { get; set; }

        /// <summary>A key a Ticked handler writes with the tick index, or null.</summary>
        public string WriteOnTicked { get; set; }
    }
}
