namespace HtnGraph.Tests.Support
{
    using System;
    using System.Collections.Generic;
    using HtnGraph.Domain;
    using HtnGraph.Events;
    using HtnGraph.Native;
    using HtnGraph.Planning;
    using HtnGraph.World;

    /// <summary>The native core's planner behind the C# API, with the native core's cost recorder.</summary>
    public sealed class NativePlannerUnderTest : IPlannerUnderTest
    {
        private readonly NativePlanningCostRecorder _recorder = new NativePlanningCostRecorder();
        private readonly NativeDomain _ownedDomain;
        private IDisposable _attachment;

        /// <summary>Creates the planner over a mirror of <paramref name="domain"/>, or over <paramref name="nativeDomain"/>, which it then owns.</summary>
        /// <param name="domain">The C# domain.</param>
        /// <param name="nativeDomain">Its native counterpart built separately, or null to mirror it.</param>
        /// <param name="strategy">The strategy.</param>
        /// <param name="options">Limits, or null.</param>
        public NativePlannerUnderTest(HtnGraph.Domain.Domain domain, NativeDomain nativeDomain, IMethodSelectionStrategy strategy, PlannerOptions options)
        {
            _ownedDomain = nativeDomain;
            Planner = new NativeCorePlanner(domain, nativeDomain, strategy, options);
        }

        /// <summary>The planner.</summary>
        public NativeCorePlanner Planner { get; }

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
            var cost = _recorder.Snapshot();
            return PlannerParity.Describe(cost, NativePlanningCostRecorder.Format(PlannerParity.WithoutDuration(cost)));
        }

        /// <inheritdoc/>
        public void Dispose()
        {
            _attachment?.Dispose();
            _recorder.Dispose();
            Planner.Dispose();
            _ownedDomain?.Dispose();
        }
    }
}
