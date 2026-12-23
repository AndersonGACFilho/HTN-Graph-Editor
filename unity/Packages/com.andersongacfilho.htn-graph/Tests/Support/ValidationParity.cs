namespace HtnGraph.Tests.Support
{
    using System.Collections.Generic;
    using System.Linq;
    using HtnGraph.Domain;
    using HtnGraph.Execution;
    using HtnGraph.Native;
    using HtnGraph.Planning;
    using HtnGraph.World;

    /// <summary>
    /// Writes everything observable of a plan validation and of an executable plan's remaining part as text, so
    /// the C# core's <see cref="PlanValidator"/> and <see cref="ExecutablePlan"/> and the native core's
    /// <see cref="NativeCorePlanValidator"/> and <see cref="NativeExecutablePlan"/> compare by their texts (#66).
    /// </summary>
    public static class ValidationParity
    {
        /// <summary>
        /// The outcome, or the exception, of validating <paramref name="plan"/> from <paramref name="state"/> with the C#
        /// core (<paramref name="native"/> null) or with <paramref name="native"/>, followed by whether the input state
        /// stayed unchanged.
        /// </summary>
        /// <param name="native">The native validator, or null for the C# core's.</param>
        /// <param name="plan">The plan.</param>
        /// <param name="state">The state.</param>
        /// <returns>The text.</returns>
        public static string Validate(NativeCorePlanValidator native, ExecutablePlan plan, WorldState state)
        {
            var before = state.ToString();
            var outcome = PlannerParity.Outcome(() => Describe(native == null ? new PlanValidator().Validate(plan, state) : native.Validate(plan, state)));
            return outcome + " inputUnchanged=" + (state.ToString() == before);
        }

        /// <summary>As <see cref="Validate(NativeCorePlanValidator, ExecutablePlan, WorldState)"/> for remaining tasks and records.</summary>
        /// <param name="native">The native validator, or null for the C# core's.</param>
        /// <param name="tasks">The remaining tasks.</param>
        /// <param name="records">The remaining records.</param>
        /// <param name="state">The state.</param>
        /// <returns>The text.</returns>
        public static string Validate(NativeCorePlanValidator native, IReadOnlyList<PrimitiveTask> tasks, IReadOnlyList<MethodDecomposition> records, WorldState state)
        {
            var before = state.ToString();
            var outcome = PlannerParity.Outcome(() => Describe(native == null
                ? new PlanValidator().Validate(tasks, records, state)
                : native.Validate(tasks, records, state)));
            return outcome + " inputUnchanged=" + (state.ToString() == before);
        }

        /// <summary>"valid", or the violation's kind, index, target, method, task, failed conditions, keys and state.</summary>
        /// <param name="validation">The outcome.</param>
        /// <returns>The text.</returns>
        public static string Describe(PlanValidation validation)
        {
            var v = validation.Violation;
            if (validation.IsValid)
            {
                return "valid";
            }

            return v.Kind + " index=" + v.PlanIndex + " target=" + (v.ReplanTarget?.Id ?? "-") + " method=" + (v.Method?.Id ?? "-")
                + " task=" + (v.Task?.Id ?? "-") + " failed=[" + string.Join(" | ", v.FailedConditions.Select(c => c.ToString()))
                + "] keys=[" + string.Join(",", v.FailedConditionKeys) + "] state=" + v.StateBeforeViolation;
        }

        /// <summary>The cursor, current task and remaining tasks and records (spans, depths, opened flags, candidates) of a C# plan.</summary>
        /// <param name="plan">The plan.</param>
        /// <returns>The text.</returns>
        public static string Describe(ExecutablePlan plan)
        {
            return "cursor=" + plan.ExecutedCount + " started=" + plan.CurrentStarted + " complete=" + plan.IsComplete + " current=" + (plan.Current?.Id ?? "-")
                + " remaining=[" + string.Join(",", plan.RemainingTasks.Select(t => t.Id)) + "] records=" + PlannerParity.Describe(plan.RemainingDecompositions);
        }

        /// <summary>As <see cref="Describe(ExecutablePlan)"/> for a native plan, its indices named through <paramref name="domain"/>.</summary>
        /// <param name="plan">The native plan.</param>
        /// <param name="domain">The C# domain with the same IDs.</param>
        /// <returns>The text.</returns>
        public static string Describe(NativeExecutablePlan plan, HtnGraph.Domain.Domain domain)
        {
            var native = plan.Domain;
            var records = plan.RemainingDecompositions.Select(d => new MethodDecomposition(
                domain.GetMethod(native.MethodId(d.Method)),
                domain.GetCompound(native.CompoundId(d.Compound)),
                d.Start,
                d.End,
                d.Depth,
                d.Candidates.Select(m => domain.GetMethod(native.MethodId(m))).ToArray(),
                d.Failed.Select(m => domain.GetMethod(native.MethodId(m))).ToArray(),
                d.Opened)).ToList();
            return "cursor=" + plan.ExecutedCount + " started=" + plan.CurrentStarted + " complete=" + plan.IsComplete
                + " current=" + (plan.Current < 0 ? "-" : native.PrimitiveId(plan.Current))
                + " remaining=[" + string.Join(",", plan.RemainingTasks.Select(native.PrimitiveId)) + "] records=" + PlannerParity.Describe(records);
        }

        /// <summary>Every cursor state of a plan: not started and started at each cursor, then complete.</summary>
        /// <param name="plan">The plan at cursor 0.</param>
        /// <returns>The plans in execution order.</returns>
        public static IEnumerable<ExecutablePlan> CursorStates(ExecutablePlan plan)
        {
            while (!plan.IsComplete)
            {
                yield return plan;
                yield return plan.StartCurrent();
                plan = plan.StartCurrent().Advance();
            }

            yield return plan;
        }

        /// <summary>A C# plan with the same tasks and records as <paramref name="plan"/> at the cursor <paramref name="executed"/>, started or not.</summary>
        /// <param name="plan">The plan at cursor 0.</param>
        /// <param name="executed">Tasks to execute.</param>
        /// <param name="started">Whether the current task runs.</param>
        /// <returns>The plan.</returns>
        public static ExecutablePlan At(ExecutablePlan plan, int executed, bool started)
        {
            for (var i = 0; i < executed; i++)
            {
                plan = plan.Advance();
            }

            return started && !plan.IsComplete ? plan.StartCurrent() : plan;
        }
    }
}
