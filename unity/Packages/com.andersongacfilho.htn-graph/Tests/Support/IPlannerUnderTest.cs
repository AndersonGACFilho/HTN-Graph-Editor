namespace HtnGraph.Tests.Support
{
    using System;
    using System.Collections.Generic;
    using HtnGraph.Domain;
    using HtnGraph.Events;
    using HtnGraph.Planning;
    using HtnGraph.World;

    /// <summary>
    /// The planner API shared by the C# core's <see cref="Planner"/> and the native core's
    /// <c>NativeCorePlanner</c>, so a parity script runs unchanged on both.
    /// </summary>
    public interface IPlannerUnderTest : IDisposable
    {
        /// <summary>Raised once per Plan call with its cost.</summary>
        HtnEvent<PlanningStats> PlanBuilt { get; }

        /// <summary>Raised once per Plan call, after PlanBuilt, with the returned records.</summary>
        HtnEvent<IReadOnlyList<MethodDecomposition>> PlanDecided { get; }

        /// <summary>Raised for each step of the search.</summary>
        HtnEvent<PlanningTraceEntry> TraceRecorded { get; }

        /// <summary>Plans the roots from a copy of the state.</summary>
        /// <param name="rootTasks">The roots.</param>
        /// <param name="state">The state; never written.</param>
        /// <returns>The result.</returns>
        PlanningResult Plan(IReadOnlyList<ITask> rootTasks, IReadOnlyWorldState state);

        /// <summary>Attaches the planner's cost recorder (the C# core's, or the native core's for the native planner).</summary>
        void AttachCost();

        /// <summary>The cost summed by the recorder: counts, and its text with the duration left out.</summary>
        /// <returns>The line.</returns>
        string CostLine();
    }
}
