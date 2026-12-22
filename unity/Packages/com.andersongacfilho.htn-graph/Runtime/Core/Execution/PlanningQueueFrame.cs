namespace HtnGraph.Execution
{
    using System;

    /// <summary>Summary of one ProcessFrame call.</summary>
    public sealed class PlanningQueueFrame
    {
        internal PlanningQueueFrame(int plansBuilt, int deferred, TimeSpan elapsed)
        {
            PlansBuilt = plansBuilt;
            Deferred = deferred;
            Elapsed = elapsed;
        }

        /// <summary>Plans built in the call.</summary>
        public int PlansBuilt { get; }

        /// <summary>Agents still waiting after the call.</summary>
        public int Deferred { get; }

        /// <summary>Time spent planning in the call.</summary>
        public TimeSpan Elapsed { get; }
    }
}
