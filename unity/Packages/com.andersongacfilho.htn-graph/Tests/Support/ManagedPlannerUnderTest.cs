namespace HtnGraph.Tests.Support
{
    using System;
    using System.Collections.Generic;
    using HtnGraph.Domain;
    using HtnGraph.Events;
    using HtnGraph.Planning;
    using HtnGraph.World;

    /// <summary>The C# core's planner, with the C# core's cost recorder.</summary>
    public sealed class ManagedPlannerUnderTest : IPlannerUnderTest
    {
        private readonly PlanningCostRecorder _recorder = new PlanningCostRecorder();
        private IDisposable _attachment;

        /// <summary>Creates the planner.</summary>
        /// <param name="domain">The domain.</param>
        /// <param name="strategy">The strategy.</param>
        /// <param name="options">Limits, or null.</param>
        public ManagedPlannerUnderTest(HtnGraph.Domain.Domain domain, IMethodSelectionStrategy strategy, PlannerOptions options)
        {
            Planner = new Planner(domain, strategy, options);
        }

        /// <summary>The planner.</summary>
        public Planner Planner { get; }

        /// <inheritdoc/>
        public HtnEvent<PlanningStats> PlanBuilt => Planner.PlanBuilt;

        /// <inheritdoc/>
        public HtnEvent<IReadOnlyList<MethodDecomposition>> PlanDecided => Planner.PlanDecided;

        /// <inheritdoc/>
        public HtnEvent<PlanningTraceEntry> TraceRecorded => Planner.TraceRecorded;

        /// <inheritdoc/>
        public PlanningResult Plan(IReadOnlyList<ITask> rootTasks, IReadOnlyWorldState state)
        {
            return Planner.Plan(rootTasks, state);
        }

        /// <inheritdoc/>
        public void AttachCost()
        {
            _attachment = _recorder.Attach(Planner);
        }

        /// <inheritdoc/>
        public string CostLine()
        {
            return PlannerParity.Describe(_recorder.Snapshot(), PlannerParity.Text(_recorder.Snapshot()));
        }

        /// <inheritdoc/>
        public void Dispose()
        {
            _attachment?.Dispose();
        }
    }
}
