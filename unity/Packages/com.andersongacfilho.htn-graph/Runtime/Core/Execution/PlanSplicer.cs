namespace HtnGraph.Execution
{
    using System.Collections.Generic;
    using HtnGraph.Domain;
    using HtnGraph.Planning;

    /// <summary>Replaces a record's slice with a sub-plan, keeping every other record consistent (replanning rule 4).</summary>
    internal static class PlanSplicer
    {
        public static (List<PrimitiveTask> Tasks, List<MethodDecomposition> Records, List<MethodDecomposition> Inserted) Splice(
            ExecutablePlan plan, int targetIndex, int boundary, PlanningResult subPlan)
        {
            var records = plan.Decompositions;
            var target = records[targetIndex];
            var tasks = new List<PrimitiveTask>();
            for (var i = 0; i < boundary; i++)
            {
                tasks.Add(plan.Tasks[i]);
            }

            tasks.AddRange(subPlan.Tasks);
            for (var i = target.EndIndex; i < plan.Tasks.Count; i++)
            {
                tasks.Add(plan.Tasks[i]);
            }

            var delta = subPlan.Tasks.Count - (target.EndIndex - boundary);
            var firstDescendant = targetIndex;
            while (firstDescendant > 0 && records[firstDescendant - 1].Depth > target.Depth)
            {
                firstDescendant--;
            }

            var inserted = new List<MethodDecomposition>();
            foreach (var record in subPlan.Decompositions)
            {
                inserted.Add(new MethodDecomposition(
                    record.Method, record.CompoundTask, record.StartIndex + boundary, record.EndIndex + boundary,
                    record.Depth + target.Depth, record.Candidates, record.Failed));
            }

            var result = new List<MethodDecomposition>();
            for (var i = 0; i < records.Count; i++)
            {
                if (i == firstDescendant)
                {
                    result.AddRange(inserted);
                }

                if (i >= firstDescendant && i <= targetIndex)
                {
                    continue;
                }

                var record = records[i];
                if (i > targetIndex && record.Depth < target.Depth && record.StartIndex <= target.StartIndex && record.EndIndex >= target.EndIndex)
                {
                    result.Add(Moved(record, record.StartIndex, record.EndIndex + delta));
                }
                else if (record.StartIndex >= target.EndIndex)
                {
                    result.Add(Moved(record, record.StartIndex + delta, record.EndIndex + delta));
                }
                else
                {
                    result.Add(record);
                }
            }

            return (tasks, result, inserted);
        }

        private static MethodDecomposition Moved(MethodDecomposition record, int start, int end)
        {
            return start == record.StartIndex && end == record.EndIndex
                ? record
                : new MethodDecomposition(record.Method, record.CompoundTask, start, end, record.Depth, record.Candidates, record.Failed);
        }
    }
}
