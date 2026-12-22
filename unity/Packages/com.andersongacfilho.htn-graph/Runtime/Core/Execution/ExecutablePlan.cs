namespace HtnGraph.Execution
{
    using System;
    using System.Collections.Generic;
    using System.Collections.ObjectModel;
    using System.Linq;
    using HtnGraph.Domain;
    using HtnGraph.Planning;

    /// <summary>Planned primitive tasks with their decomposition records and an execution cursor; immutable.</summary>
    public sealed class ExecutablePlan
    {
        private IReadOnlyList<PrimitiveTask> _remainingTasks;

        private ExecutablePlan(
            IReadOnlyList<PrimitiveTask> tasks, IReadOnlyList<MethodDecomposition> decompositions, int executedCount, bool currentStarted)
        {
            Tasks = tasks;
            Decompositions = decompositions;
            ExecutedCount = executedCount;
            CurrentStarted = currentStarted;
        }

        /// <summary>Creates a plan whose cursor is at the first task and has not started.</summary>
        /// <param name="tasks">The planned tasks.</param>
        /// <param name="decompositions">The records, with absolute spans.</param>
        /// <exception cref="ArgumentNullException">A list is null or holds null.</exception>
        /// <exception cref="ArgumentOutOfRangeException">A record's span lies outside [0, tasks.Count].</exception>
        public ExecutablePlan(IReadOnlyList<PrimitiveTask> tasks, IReadOnlyList<MethodDecomposition> decompositions)
            : this(Copy(tasks, nameof(tasks)), Copy(decompositions, nameof(decompositions)), 0, false)
        {
            foreach (var record in Decompositions)
            {
                if (record.EndIndex > Tasks.Count)
                {
                    throw new ArgumentOutOfRangeException(nameof(decompositions), "Decomposition of method '" + record.Method.Id
                        + "' spans [" + record.StartIndex + "," + record.EndIndex + ") outside a plan of " + Tasks.Count + " tasks.");
                }
            }
        }

        /// <summary>The plan without tasks.</summary>
        public static ExecutablePlan Empty { get; } = new ExecutablePlan(Array.Empty<PrimitiveTask>(), Array.Empty<MethodDecomposition>());

        /// <summary>Every task of the plan, executed ones included.</summary>
        public IReadOnlyList<PrimitiveTask> Tasks { get; }

        /// <summary>Records as produced by the planner, with absolute spans.</summary>
        public IReadOnlyList<MethodDecomposition> Decompositions { get; }

        /// <summary>Number of tasks that already succeeded; the cursor.</summary>
        public int ExecutedCount { get; }

        /// <summary>Whether the task at the cursor has started running.</summary>
        public bool CurrentStarted { get; }

        /// <summary>True when every task has been executed (or the plan is empty).</summary>
        public bool IsComplete => ExecutedCount >= Tasks.Count;

        /// <summary>The task at the cursor, or null when the plan is complete.</summary>
        public PrimitiveTask Current => IsComplete ? null : Tasks[ExecutedCount];

        /// <summary>Tasks not yet executed, starting with the current one.</summary>
        public IReadOnlyList<PrimitiveTask> RemainingTasks =>
            _remainingTasks ?? (_remainingTasks = new ReadOnlyCollection<PrimitiveTask>(Tasks.Skip(ExecutedCount).ToList()));

        /// <summary>Records still relevant to the remaining tasks, rebased on them and flagged as opened or not.</summary>
        public IReadOnlyList<MethodDecomposition> RemainingDecompositions
        {
            get
            {
                var cursor = ExecutedCount;
                return Decompositions
                    .Where(d => d.EndIndex > cursor || (d.StartIndex == cursor && d.EndIndex == cursor))
                    .Select(d => d.Rebased(Math.Max(d.StartIndex - cursor, 0), d.EndIndex - cursor, IsOpened(d)))
                    .ToList();
            }
        }

        /// <summary>A plan with a given cursor; checks the spans like the public constructor.</summary>
        internal static ExecutablePlan WithCursor(
            IReadOnlyList<PrimitiveTask> tasks, IReadOnlyList<MethodDecomposition> decompositions, int executedCount, bool currentStarted)
        {
            var plan = new ExecutablePlan(tasks, decompositions);
            return new ExecutablePlan(plan.Tasks, plan.Decompositions, executedCount, currentStarted);
        }

        /// <summary>Creates a plan from a planning result.</summary>
        /// <param name="result">The planning result.</param>
        /// <returns>The plan.</returns>
        /// <exception cref="ArgumentNullException">result is null.</exception>
        public static ExecutablePlan FromResult(PlanningResult result)
        {
            if (result == null)
            {
                throw new ArgumentNullException(nameof(result));
            }

            return new ExecutablePlan(result.Tasks, result.Decompositions);
        }

        /// <summary>Returns the plan with the current task executed and the next one not started.</summary>
        /// <returns>The advanced plan.</returns>
        /// <exception cref="InvalidOperationException">The plan is complete.</exception>
        public ExecutablePlan Advance()
        {
            RequireCurrent();
            return new ExecutablePlan(Tasks, Decompositions, ExecutedCount + 1, false);
        }

        /// <summary>Returns the plan with the current task marked as running.</summary>
        /// <returns>The started plan.</returns>
        /// <exception cref="InvalidOperationException">The plan is complete.</exception>
        public ExecutablePlan StartCurrent()
        {
            RequireCurrent();
            return CurrentStarted ? this : new ExecutablePlan(Tasks, Decompositions, ExecutedCount, true);
        }

        /// <summary>Whether execution has entered the span of a record of this plan (absolute indices).</summary>
        /// <param name="decomposition">A record of this plan.</param>
        /// <returns>Whether its method is opened.</returns>
        /// <exception cref="ArgumentNullException">decomposition is null.</exception>
        public bool IsOpened(MethodDecomposition decomposition)
        {
            if (decomposition == null)
            {
                throw new ArgumentNullException(nameof(decomposition));
            }

            var cursor = ExecutedCount;
            return decomposition.StartIndex < cursor
                || (CurrentStarted && decomposition.StartIndex == cursor && cursor < decomposition.EndIndex);
        }

        private static IReadOnlyList<T> Copy<T>(IReadOnlyList<T> items, string name)
            where T : class
        {
            if (items == null)
            {
                throw new ArgumentNullException(name);
            }

            if (items.Any(item => item == null))
            {
                throw new ArgumentNullException(name, "An element is null");
            }

            return new ReadOnlyCollection<T>(items.ToArray());
        }

        private void RequireCurrent()
        {
            if (IsComplete)
            {
                throw new InvalidOperationException("The plan has no current task.");
            }
        }
    }
}
