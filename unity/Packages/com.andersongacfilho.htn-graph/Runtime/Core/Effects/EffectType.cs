namespace HtnGraph.Effects
{
    /// <summary>When an effect set applies.</summary>
    public enum EffectType
    {
        /// <summary>Only to the planner's simulated state.</summary>
        PlanOnly,

        /// <summary>To the simulated state and, when the action succeeds, to the agent's blackboard.</summary>
        PlanAndExecute,
    }
}
