namespace HtnGraph.Planning
{
    using System;
    using System.Globalization;

    /// <summary>Planning cost accumulated over several Plan calls.</summary>
    public sealed class PlanningCost
    {
        /// <summary>Creates the cost.</summary>
        /// <param name="plansBuilt">Plan calls recorded.</param>
        /// <param name="totalDuration">Sum of the durations.</param>
        /// <param name="feasibleMethods">Feasible methods counted across every call.</param>
        /// <param name="triedMethods">Methods attempted across every call.</param>
        /// <param name="backtracks">Failed attempts across every call.</param>
        /// <param name="maxDepth">Deepest compound task expanded in any call.</param>
        /// <param name="decisions">Kept records with more than one feasible method.</param>
        /// <exception cref="ArgumentOutOfRangeException">A count is negative.</exception>
        public PlanningCost(
            int plansBuilt, TimeSpan totalDuration, int feasibleMethods, int triedMethods, int backtracks, int maxDepth, int decisions)
        {
            PlansBuilt = NotNegative(plansBuilt, nameof(plansBuilt));
            FeasibleMethods = NotNegative(feasibleMethods, nameof(feasibleMethods));
            TriedMethods = NotNegative(triedMethods, nameof(triedMethods));
            Backtracks = NotNegative(backtracks, nameof(backtracks));
            MaxDepth = NotNegative(maxDepth, nameof(maxDepth));
            Decisions = NotNegative(decisions, nameof(decisions));
            TotalDuration = totalDuration;
        }

        /// <summary>Plan calls recorded, the first included.</summary>
        public int PlansBuilt { get; }

        /// <summary>Plan calls after the first: max(PlansBuilt - 1, 0).</summary>
        public int Replans => Math.Max(PlansBuilt - 1, 0);

        /// <summary>Sum of the durations.</summary>
        public TimeSpan TotalDuration { get; }

        /// <summary>Feasible methods counted across every call.</summary>
        public int FeasibleMethods { get; }

        /// <summary>Methods attempted across every call.</summary>
        public int TriedMethods { get; }

        /// <summary>Failed attempts across every call.</summary>
        public int Backtracks { get; }

        /// <summary>Deepest compound task expanded in any call.</summary>
        public int MaxDepth { get; }

        /// <summary>Kept records whose compound task had more than one feasible method.</summary>
        public int Decisions { get; }

        /// <summary>
        /// One-line summary, for example "Planning: 3 plans (2 replans), 4 of 7 feasible methods tried,
        /// 0 backtracks, depth 1, 2 decisions, 0.12 ms".
        /// </summary>
        /// <returns>The summary.</returns>
        public override string ToString()
        {
            return string.Format(
                CultureInfo.InvariantCulture,
                "Planning: {0} {1} ({2} {3}), {4} of {5} feasible {6} tried, {7} {8}, depth {9}, {10} {11}, {12:0.00} ms",
                PlansBuilt,
                Noun(PlansBuilt, "plan"),
                Replans,
                Noun(Replans, "replan"),
                TriedMethods,
                FeasibleMethods,
                Noun(FeasibleMethods, "method"),
                Backtracks,
                Noun(Backtracks, "backtrack"),
                MaxDepth,
                Decisions,
                Noun(Decisions, "decision"),
                TotalDuration.TotalMilliseconds);
        }

        private static string Noun(int count, string singular)
        {
            return count == 1 ? singular : singular + "s";
        }

        private static int NotNegative(int value, string name)
        {
            return value >= 0 ? value : throw new ArgumentOutOfRangeException(name, value, "Must not be negative.");
        }
    }
}
