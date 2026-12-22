namespace HtnGraph.Cost
{
    using System;
    using System.Collections.Generic;
    using HtnGraph.Planning;

    /// <summary>Predicted cost of a plan: per task, per slice and in total.</summary>
    public sealed class PlanCost
    {
        private readonly CostVector[] _perTask;
        private readonly int _componentCount;

        internal PlanCost(CostVector[] perTask, int componentCount)
        {
            _perTask = perTask;
            _componentCount = componentCount;
            Total = ForSlice(0, perTask.Length);
        }

        /// <summary>Cost of each task, in plan positions.</summary>
        public IReadOnlyList<CostVector> PerTask => _perTask;

        /// <summary>Sum of every task cost.</summary>
        public CostVector Total { get; }

        /// <summary>Sum over the half-open slice [start, end), left to right.</summary>
        /// <param name="start">First position.</param>
        /// <param name="end">Position after the last.</param>
        /// <returns>The sum; the zero vector for an empty slice.</returns>
        /// <exception cref="ArgumentOutOfRangeException">The slice is outside the plan or start &gt; end.</exception>
        public CostVector ForSlice(int start, int end)
        {
            if (start < 0 || end > _perTask.Length || start > end)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(start), "Slice [" + start + "," + end + ") is outside a plan of " + _perTask.Length + " tasks.");
            }

            var sum = CostVector.Zero(_componentCount);
            for (var i = start; i < end; i++)
            {
                sum = sum.Add(_perTask[i]);
            }

            return sum;
        }

        /// <summary>Cost of the slice a decomposition produced (its nested methods included).</summary>
        /// <param name="decomposition">A record of the plan.</param>
        /// <returns>The cost of its span.</returns>
        /// <exception cref="ArgumentNullException">decomposition is null.</exception>
        public CostVector ForDecomposition(MethodDecomposition decomposition)
        {
            if (decomposition == null)
            {
                throw new ArgumentNullException(nameof(decomposition));
            }

            return ForSlice(decomposition.StartIndex, decomposition.EndIndex);
        }
    }
}
