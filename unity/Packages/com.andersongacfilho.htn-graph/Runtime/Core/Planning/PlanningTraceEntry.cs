namespace HtnGraph.Planning
{
    using System;
    using System.Collections.Generic;
    using HtnGraph.Conditions;
    using HtnGraph.Domain;

    /// <summary>One step of the search, raised through Planner.TraceRecorded.</summary>
    public sealed class PlanningTraceEntry
    {
        private PlanningTraceEntry(
            PlanningTraceKind kind,
            ITask task,
            int depth,
            Method method = null,
            IReadOnlyList<Method> feasibleMethods = null,
            IReadOnlyList<Method> offeredMethods = null,
            IReadOnlyList<InfeasibleMethod> infeasibleMethods = null,
            IReadOnlyList<UnsatisfiedCondition> failedConditions = null,
            int startIndex = -1,
            int endIndex = -1)
        {
            Kind = kind;
            Task = task;
            Depth = depth;
            Method = method;
            FeasibleMethods = feasibleMethods ?? Array.Empty<Method>();
            OfferedMethods = offeredMethods ?? Array.Empty<Method>();
            InfeasibleMethods = infeasibleMethods ?? Array.Empty<InfeasibleMethod>();
            FailedConditions = failedConditions ?? Array.Empty<UnsatisfiedCondition>();
            StartIndex = startIndex;
            EndIndex = endIndex;
        }

        /// <summary>What happened.</summary>
        public PlanningTraceKind Kind { get; }

        /// <summary>Task concerned: root, compound or primitive.</summary>
        public ITask Task { get; }

        /// <summary>Depth of <see cref="Task"/>.</summary>
        public int Depth { get; }

        /// <summary>Method applied or failed; null for other kinds.</summary>
        public Method Method { get; }

        /// <summary>Feasible methods in declaration order (CompoundExpanded only, else empty).</summary>
        public IReadOnlyList<Method> FeasibleMethods { get; }

        /// <summary>Order returned by the strategy (CompoundExpanded only, else empty).</summary>
        public IReadOnlyList<Method> OfferedMethods { get; }

        /// <summary>Methods filtered out with their failed conditions (CompoundExpanded only, else empty).</summary>
        public IReadOnlyList<InfeasibleMethod> InfeasibleMethods { get; }

        /// <summary>Failed preconditions of a rejected primitive (PrimitiveRejected only, else empty).</summary>
        public IReadOnlyList<UnsatisfiedCondition> FailedConditions { get; }

        /// <summary>Plan index of a planned primitive or start of an applied method; -1 otherwise.</summary>
        public int StartIndex { get; }

        /// <summary>End of an applied method's span; -1 otherwise.</summary>
        public int EndIndex { get; }

        internal static PlanningTraceEntry RootStarted(ITask root)
        {
            return new PlanningTraceEntry(PlanningTraceKind.RootStarted, root, 0);
        }

        internal static PlanningTraceEntry RootUnplanned(ITask root)
        {
            return new PlanningTraceEntry(PlanningTraceKind.RootUnplanned, root, 0);
        }

        internal static PlanningTraceEntry CompoundExpanded(
            CompoundTask task, int depth, IReadOnlyList<Method> feasible, IReadOnlyList<Method> offered, IReadOnlyList<InfeasibleMethod> infeasible)
        {
            return new PlanningTraceEntry(PlanningTraceKind.CompoundExpanded, task, depth, feasibleMethods: feasible, offeredMethods: offered, infeasibleMethods: infeasible);
        }

        internal static PlanningTraceEntry MethodApplied(CompoundTask task, int depth, Method method, int startIndex, int endIndex)
        {
            return new PlanningTraceEntry(PlanningTraceKind.MethodApplied, task, depth, method, startIndex: startIndex, endIndex: endIndex);
        }

        internal static PlanningTraceEntry MethodFailed(CompoundTask task, int depth, Method method)
        {
            return new PlanningTraceEntry(PlanningTraceKind.MethodFailed, task, depth, method);
        }

        internal static PlanningTraceEntry PrimitivePlanned(PrimitiveTask task, int depth, int index)
        {
            return new PlanningTraceEntry(PlanningTraceKind.PrimitivePlanned, task, depth, startIndex: index);
        }

        internal static PlanningTraceEntry PrimitiveRejected(PrimitiveTask task, int depth, IReadOnlyList<UnsatisfiedCondition> failed)
        {
            return new PlanningTraceEntry(PlanningTraceKind.PrimitiveRejected, task, depth, failedConditions: failed);
        }

        internal static PlanningTraceEntry DepthLimitReached(CompoundTask task, int depth)
        {
            return new PlanningTraceEntry(PlanningTraceKind.DepthLimitReached, task, depth);
        }
    }
}
