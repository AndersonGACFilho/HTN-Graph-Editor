namespace HtnGraph.Execution
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using HtnGraph.Conditions;
    using HtnGraph.Domain;
    using HtnGraph.Planning;
    using HtnGraph.World;

    /// <summary>Validates the remaining plan and the decomposition that produced it. Stateless.</summary>
    public sealed class PlanValidator
    {
        /// <summary>Validates remaining tasks and rebased records starting from <paramref name="state"/>.</summary>
        /// <param name="remainingTasks">Tasks not yet executed, current first.</param>
        /// <param name="remainingDecompositions">Records rebased on <paramref name="remainingTasks"/>, with opened flags.</param>
        /// <param name="state">State the remaining plan starts from; never written.</param>
        /// <returns>The outcome with the first violation, if any.</returns>
        /// <exception cref="ArgumentNullException">An argument or list element is null.</exception>
        /// <exception cref="ArgumentOutOfRangeException">A record spans beyond the remaining tasks.</exception>
        public PlanValidation Validate(
            IReadOnlyList<PrimitiveTask> remainingTasks, IReadOnlyList<MethodDecomposition> remainingDecompositions, IReadOnlyWorldState state)
        {
            if (remainingTasks == null || remainingTasks.Any(t => t == null))
            {
                throw new ArgumentNullException(nameof(remainingTasks));
            }

            if (remainingDecompositions == null || remainingDecompositions.Any(d => d == null))
            {
                throw new ArgumentNullException(nameof(remainingDecompositions));
            }

            if (state == null)
            {
                throw new ArgumentNullException(nameof(state));
            }

            foreach (var record in remainingDecompositions)
            {
                if (record.EndIndex > remainingTasks.Count)
                {
                    throw new ArgumentOutOfRangeException(nameof(remainingDecompositions), "Decomposition of method '" + record.Method.Id
                        + "' spans [" + record.StartIndex + "," + record.EndIndex + ") outside a remaining plan of " + remainingTasks.Count + " tasks.");
                }
            }

            var openings = remainingDecompositions
                .GroupBy(d => d.StartIndex)
                .ToDictionary(g => g.Key, g => g.OrderBy(d => d.Depth).ToList());
            var simulated = state.Copy();
            for (var i = 0; i < remainingTasks.Count; i++)
            {
                var unjustified = CheckOpenings(openings, i, simulated);
                if (unjustified != null)
                {
                    return new PlanValidation(unjustified);
                }

                var task = remainingTasks[i];
                if (!task.ArePreconditionsSatisfied(simulated))
                {
                    return new PlanValidation(new PlanViolation(
                        PlanViolationKind.InfeasibleTask,
                        i,
                        simulated.Copy(),
                        InnermostContaining(remainingDecompositions, i),
                        null,
                        task,
                        ConstraintEvaluation.FindUnsatisfied(task.Preconditions, simulated),
                        ConstraintEvaluation.FindUnsatisfiedKeys(task.Preconditions, simulated)));
                }

                task.ApplyPlanningEffects(simulated);
            }

            var trailing = CheckOpenings(openings, remainingTasks.Count, simulated);
            return trailing == null ? PlanValidation.Valid : new PlanValidation(trailing);
        }

        /// <summary>Validates <see cref="ExecutablePlan.RemainingTasks"/> and <see cref="ExecutablePlan.RemainingDecompositions"/>.</summary>
        /// <param name="plan">The executable plan.</param>
        /// <param name="state">State the remaining plan starts from; never written.</param>
        /// <returns>The outcome with the first violation, if any.</returns>
        /// <exception cref="ArgumentNullException">plan or state is null.</exception>
        public PlanValidation Validate(ExecutablePlan plan, IReadOnlyWorldState state)
        {
            if (plan == null)
            {
                throw new ArgumentNullException(nameof(plan));
            }

            return Validate(plan.RemainingTasks, plan.RemainingDecompositions, state);
        }

        private static PlanViolation CheckOpenings(Dictionary<int, List<MethodDecomposition>> openings, int index, WorldState simulated)
        {
            if (!openings.TryGetValue(index, out var records))
            {
                return null;
            }

            foreach (var record in records)
            {
                var method = record.Method;
                var holds = record.Opened ? method.AreInvariantsSatisfied(simulated) : method.IsFeasible(simulated);
                if (holds)
                {
                    continue;
                }

                var checkedConstraints = record.Opened
                    ? method.Invariants.ToList()
                    : method.Preconditions.Concat(method.Invariants).ToList();
                return new PlanViolation(
                    PlanViolationKind.UnjustifiedMethod,
                    index,
                    simulated.Copy(),
                    record.CompoundTask,
                    method,
                    null,
                    ConstraintEvaluation.FindUnsatisfied(checkedConstraints, simulated),
                    ConstraintEvaluation.FindUnsatisfiedKeys(checkedConstraints, simulated));
            }

            return null;
        }

        private static CompoundTask InnermostContaining(IReadOnlyList<MethodDecomposition> records, int index)
        {
            MethodDecomposition innermost = null;
            foreach (var record in records)
            {
                if (record.StartIndex <= index && index < record.EndIndex && (innermost == null || record.Depth > innermost.Depth))
                {
                    innermost = record;
                }
            }

            return innermost?.CompoundTask;
        }
    }
}
