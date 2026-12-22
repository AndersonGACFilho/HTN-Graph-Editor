namespace HtnGraph.Planning
{
    using HtnGraph.Cost;

    /// <summary>How a branch-and-bound Plan call ended.</summary>
    public sealed class OptimalSearchReport
    {
        internal OptimalSearchReport(
            CostVector cost, bool foundCompletePlan, bool budgetExhausted, bool pruningDisabled, int expansions, int completePlansFound, int prunes)
        {
            Cost = cost;
            FoundCompletePlan = foundCompletePlan;
            BudgetExhausted = budgetExhausted;
            PruningDisabled = pruningDisabled;
            Expansions = expansions;
            CompletePlansFound = completePlansFound;
            Prunes = prunes;
        }

        /// <summary>Predicted cost of the returned plan.</summary>
        public CostVector Cost { get; }

        /// <summary>Whether a plan covering every root was found.</summary>
        public bool FoundCompletePlan { get; }

        /// <summary>Whether the search space was exhausted with pruning safe throughout.</summary>
        public bool ProvedOptimal => FoundCompletePlan && !BudgetExhausted && !PruningDisabled;

        /// <summary>Whether the expansion or time budget stopped the search.</summary>
        public bool BudgetExhausted { get; }

        /// <summary>Whether an unsafe step (a gain) disabled pruning.</summary>
        public bool PruningDisabled { get; }

        /// <summary>Method attempts made.</summary>
        public int Expansions { get; }

        /// <summary>Complete plans reached, the returned one included.</summary>
        public int CompletePlansFound { get; }

        /// <summary>Branches cut by the bound.</summary>
        public int Prunes { get; }
    }
}
