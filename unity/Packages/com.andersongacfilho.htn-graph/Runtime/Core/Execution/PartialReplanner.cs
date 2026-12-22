namespace HtnGraph.Execution
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using HtnGraph.Domain;
    using HtnGraph.Planning;
    using HtnGraph.World;

    /// <summary>Redecomposes the lowest violated ancestor, splices and revalidates, climbing on failure.</summary>
    public sealed class PartialReplanner
    {
        private readonly Planner _planner;
        private readonly PlanValidator _validator;

        /// <summary>Creates a replanner.</summary>
        /// <param name="planner">Planner whose Decompose redecomposes each target.</param>
        /// <param name="validator">Validates each spliced plan.</param>
        /// <exception cref="ArgumentNullException">An argument is null.</exception>
        public PartialReplanner(Planner planner, PlanValidator validator)
        {
            _planner = planner ?? throw new ArgumentNullException(nameof(planner));
            _validator = validator ?? throw new ArgumentNullException(nameof(validator));
        }

        /// <summary>Tries every level from the lowest violated ancestor up to the root; never runs a full replan.</summary>
        /// <param name="plan">The plan to repair.</param>
        /// <param name="request">What failed and where.</param>
        /// <param name="currentState">The agent's current state; never written.</param>
        /// <returns>The outcome; the input plan when every level failed.</returns>
        /// <exception cref="ArgumentNullException">plan or currentState is null.</exception>
        /// <exception cref="ArgumentException">The request position is outside the plan.</exception>
        public PartialReplanOutcome TryReplan(ExecutablePlan plan, PartialReplanRequest request, IReadOnlyWorldState currentState)
        {
            if (plan == null)
            {
                throw new ArgumentNullException(nameof(plan));
            }

            if (currentState == null)
            {
                throw new ArgumentNullException(nameof(currentState));
            }

            var position = request.AbsolutePosition;
            if (position < 0 || position > plan.Tasks.Count)
            {
                throw new ArgumentException("Replan position " + position + " is outside the plan of " + plan.Tasks.Count + " tasks.", nameof(request));
            }

            var excluded = new List<string>();
            var target = FirstTarget(plan, request);
            var levels = 0;
            while (target >= 0)
            {
                var record = plan.Decompositions[target];
                excluded.Add(record.Method.Id);
                var outcome = Attempt(plan, target, request, currentState, excluded, levels);
                if (outcome != null)
                {
                    return outcome;
                }

                if (record.Depth == 0)
                {
                    break;
                }

                target = Parent(plan.Decompositions, target);
                levels++;
            }

            return new PartialReplanOutcome(
                false, plan, false, new ReplanRecord(request.Trigger, ReplanScope.Partial, request.Violation, null, levels, excluded, 0, null, 0));
        }

        private static int FirstTarget(ExecutablePlan plan, PartialReplanRequest request)
        {
            var records = plan.Decompositions;
            var cursor = plan.ExecutedCount;
            var best = -1;
            if (request.Trigger == ReplanTrigger.UnjustifiedMethod && request.Violation != null)
            {
                for (var i = 0; i < records.Count; i++)
                {
                    var record = records[i];
                    if (record.Method == request.Violation.Method && record.CompoundTask == request.Violation.ReplanTarget
                        && Math.Max(record.StartIndex - cursor, 0) == request.Violation.PlanIndex
                        && (best < 0 || record.Depth < records[best].Depth))
                    {
                        best = i;
                    }
                }

                return best;
            }

            var position = request.AbsolutePosition;
            for (var i = 0; i < records.Count; i++)
            {
                var record = records[i];
                if (record.StartIndex <= position && position < record.EndIndex && (best < 0 || record.Depth > records[best].Depth))
                {
                    best = i;
                }
            }

            return best;
        }

        private static int Parent(IReadOnlyList<MethodDecomposition> records, int index)
        {
            var child = records[index];
            for (var i = index + 1; i < records.Count; i++)
            {
                var record = records[i];
                if (record.Depth == child.Depth - 1 && record.StartIndex <= child.StartIndex && record.EndIndex >= child.EndIndex)
                {
                    return i;
                }
            }

            return -1;
        }

        private PartialReplanOutcome Attempt(
            ExecutablePlan plan, int targetIndex, PartialReplanRequest request, IReadOnlyWorldState currentState, List<string> excluded, int levels)
        {
            var target = plan.Decompositions[targetIndex];
            var cursor = plan.ExecutedCount;
            var boundary = Math.Max(target.StartIndex, cursor);
            var boundaryState = currentState.Copy();
            for (var i = cursor; i < boundary; i++)
            {
                plan.Tasks[i].ApplyPlanningEffects(boundaryState);
            }

            var subPlan = _planner.Decompose(target.CompoundTask, boundaryState, new[] { target.Method.Id });
            if (subPlan.UnplannedRoots.Count > 0)
            {
                return null;
            }

            var (tasks, records, inserted) = PlanSplicer.Splice(plan, targetIndex, boundary, subPlan);
            var replacesRunning = boundary == cursor && plan.CurrentStarted;
            var spliced = ExecutablePlan.WithCursor(tasks, records, cursor, plan.CurrentStarted && !replacesRunning);
            if (!_validator.Validate(spliced, currentState).IsValid)
            {
                return null;
            }

            _planner.AnnounceDecision(inserted);
            var discarded = plan.Tasks.Skip(boundary).Take(target.EndIndex - boundary).ToList();
            return new PartialReplanOutcome(true, spliced, replacesRunning, new ReplanRecord(
                request.Trigger, ReplanScope.Partial, request.Violation, target.CompoundTask.Id, levels, excluded.ToList(), boundary, discarded, subPlan.Tasks.Count));
        }
    }
}
