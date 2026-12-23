namespace HtnGraph.Tests.Support
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using HtnGraph.Conditions;
    using HtnGraph.Domain;
    using HtnGraph.Planning;
    using HtnGraph.World;

    /// <summary>
    /// Runs planning scripts on an <see cref="IPlannerUnderTest"/> and writes everything observable as text:
    /// results (tasks, records with candidates and failed methods, roots, final state), exceptions, the
    /// event sequence (plan built with its counters, plan decided with its records, every trace entry with
    /// its payload) and the planning cost. Two planners are equal for a script when their texts are equal.
    /// Durations are left out: they are the only values that differ between runs.
    /// </summary>
    public static class PlannerParity
    {
        /// <summary>
        /// Plans <paramref name="roots"/> <paramref name="calls"/> times, each from a fresh state, and describes
        /// every result or exception; with <paramref name="subscribe"/>, also every event and the cost.
        /// </summary>
        /// <param name="planner">The planner.</param>
        /// <param name="roots">The roots.</param>
        /// <param name="state">Makes the state of each call.</param>
        /// <param name="calls">Number of calls.</param>
        /// <param name="subscribe">Whether to subscribe to the events and attach the cost recorder.</param>
        /// <returns>The text.</returns>
        public static string Run(IPlannerUnderTest planner, IReadOnlyList<ITask> roots, Func<WorldState> state, int calls = 1, bool subscribe = true)
        {
            var log = new List<string>();
            IReadOnlyList<MethodDecomposition> decided = null;
            var subscriptions = new List<IDisposable>();
            if (subscribe)
            {
                subscriptions.Add(planner.PlanBuilt.Subscribe(stats => log.Add(Describe(stats))));
                subscriptions.Add(planner.PlanDecided.Subscribe(records =>
                {
                    decided = records;
                    log.Add("decided " + Describe(records));
                }));
                subscriptions.Add(planner.TraceRecorded.Subscribe(entry => log.Add(Describe(entry))));
                planner.AttachCost();
            }

            for (var call = 0; call < calls; call++)
            {
                var input = state();
                var before = input.ToString();
                decided = null;
                log.Add(Outcome(() =>
                {
                    var result = planner.Plan(roots, input);
                    return Describe(result) + (subscribe ? " decidedIsResult=" + ReferenceEquals(decided, result.Decompositions) : string.Empty);
                }));
                log.Add("input unchanged=" + (input.ToString() == before));
            }

            if (subscribe)
            {
                log.Add(planner.CostLine());
            }

            foreach (var subscription in subscriptions)
            {
                subscription.Dispose();
            }

            return string.Join("\n", log);
        }

        /// <summary>The result of <paramref name="script"/>, or the type, message and parameter name of the exception it threw.</summary>
        /// <param name="script">The script.</param>
        /// <returns>The text.</returns>
        public static string Outcome(Func<string> script)
        {
            try
            {
                return script();
            }
            catch (Exception exception)
            {
                return exception.GetType().Name + ": " + exception.Message
                    + (exception is ArgumentException argument && argument.ParamName != null ? " [" + argument.ParamName + "]" : string.Empty);
            }
        }

        /// <summary>Tasks, records, roots and final state of a result.</summary>
        /// <param name="result">The result.</param>
        /// <returns>The text.</returns>
        public static string Describe(PlanningResult result)
        {
            return "tasks=[" + Ids(result.Tasks) + "] records=" + Describe(result.Decompositions)
                + " planned=[" + Ids(result.PlannedRoots) + "] unplanned=[" + Ids(result.UnplannedRoots) + "] hasPlan=" + result.HasPlan
                + " final=" + result.FinalState;
        }

        /// <summary>Every record with its span, depth, opened flag, candidates and failed methods.</summary>
        /// <param name="records">The records.</param>
        /// <returns>The text.</returns>
        public static string Describe(IReadOnlyList<MethodDecomposition> records)
        {
            return "[" + string.Join("; ", records.Select(r => r + " of " + r.CompoundTask.Id + " opened=" + r.Opened
                + " candidates=[" + Ids(r.Candidates) + "] failed=[" + Ids(r.Failed) + "]")) + "]";
        }

        /// <summary>The counters of one call (the duration only as non-negative).</summary>
        /// <param name="stats">The stats.</param>
        /// <returns>The text.</returns>
        public static string Describe(PlanningStats stats)
        {
            return "built feasible=[" + string.Join(",", stats.FeasibleMethodIds) + "] tried=[" + string.Join(",", stats.TriedMethodIds)
                + "] backtracks=" + stats.Backtracks + " depth=" + stats.MaxDepth + " durationValid=" + (stats.Duration >= TimeSpan.Zero);
        }

        /// <summary>One trace entry with its whole payload.</summary>
        /// <param name="entry">The entry.</param>
        /// <returns>The text.</returns>
        public static string Describe(PlanningTraceEntry entry)
        {
            return "trace " + entry.Kind + " " + entry.Task.Id + " depth=" + entry.Depth + " method=" + (entry.Method?.Id ?? "-")
                + " span=[" + entry.StartIndex + "," + entry.EndIndex + ") feasible=[" + Ids(entry.FeasibleMethods)
                + "] offered=[" + Ids(entry.OfferedMethods) + "] infeasible=["
                + string.Join("; ", entry.InfeasibleMethods.Select(m => m.Method.Id + ": " + Describe(m.FailedConditions)))
                + "] failed=[" + Describe(entry.FailedConditions) + "]";
        }

        /// <summary>The counts of a cost and a text of it.</summary>
        /// <param name="cost">The cost.</param>
        /// <param name="text">Its text, with the duration left out.</param>
        /// <returns>The line.</returns>
        public static string Describe(PlanningCost cost, string text)
        {
            return "cost plans=" + cost.PlansBuilt + " replans=" + cost.Replans + " feasible=" + cost.FeasibleMethods + " tried=" + cost.TriedMethods
                + " backtracks=" + cost.Backtracks + " depth=" + cost.MaxDepth + " decisions=" + cost.Decisions
                + " durationValid=" + (cost.TotalDuration >= TimeSpan.Zero) + " text=" + text;
        }

        /// <summary>The C# core's text of a cost with its duration left out.</summary>
        /// <param name="cost">The cost.</param>
        /// <returns>The text.</returns>
        public static string Text(PlanningCost cost)
        {
            return WithoutDuration(cost).ToString();
        }

        /// <summary>The same cost with a zero duration.</summary>
        /// <param name="cost">The cost.</param>
        /// <returns>The copy.</returns>
        public static PlanningCost WithoutDuration(PlanningCost cost)
        {
            return new PlanningCost(cost.PlansBuilt, TimeSpan.Zero, cost.FeasibleMethods, cost.TriedMethods, cost.Backtracks, cost.MaxDepth, cost.Decisions);
        }

        private static string Describe(IReadOnlyList<UnsatisfiedCondition> conditions)
        {
            return string.Join(" | ", conditions.Select(c => c.ToString()));
        }

        private static string Ids<T>(IEnumerable<T> tasks)
            where T : class
        {
            return string.Join(",", tasks.Select(task => task is ITask t ? t.Id : task is Method m ? m.Id : "?"));
        }
    }
}
