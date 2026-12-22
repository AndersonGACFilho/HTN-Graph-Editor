namespace HtnGraph.Tests.Conformance
{
    using System.Collections.Generic;

    /// <summary>Expected replan of one tick: the fixture form of a ReplanRecord.</summary>
    public sealed class ExpectedReplan
    {
        /// <summary>Tick whose result carries the replan.</summary>
        public int Tick { get; set; }

        /// <summary>ReplanTrigger name, such as InfeasibleTask.</summary>
        public string Trigger { get; set; }

        /// <summary>Partial or Full.</summary>
        public string Scope { get; set; }

        /// <summary>Compound of the successful attempt; null for a full replan.</summary>
        public string TargetCompound { get; set; }

        /// <summary>Levels climbed above the first target.</summary>
        public int LevelsClimbed { get; set; }

        /// <summary>The method excluded in each attempt, in attempt order.</summary>
        public List<string> ExcludedMethods { get; set; }

        /// <summary>Absolute plan position where the new slice starts.</summary>
        public int SpliceStart { get; set; }

        /// <summary>Primitive IDs removed from the plan.</summary>
        public List<string> Discarded { get; set; }

        /// <summary>Number of tasks inserted.</summary>
        public int Inserted { get; set; }
    }
}
