namespace HtnGraph.Tests.Planning
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using HtnGraph.Domain;
    using HtnGraph.Planning;
    using HtnGraph.World;

    /// <summary>Returns the feasible methods in reverse order.</summary>
    internal sealed class ReverseStrategy : IMethodSelectionStrategy
    {
        public IReadOnlyList<Method> OrderMethods(CompoundTask task, IReadOnlyList<Method> feasibleMethods, int depth, IReadOnlyWorldState state)
        {
            return feasibleMethods.Reverse().ToList();
        }
    }

    /// <summary>Drops the first feasible method (an invalid order when there is one).</summary>
    internal sealed class DropFirstStrategy : IMethodSelectionStrategy
    {
        public IReadOnlyList<Method> OrderMethods(CompoundTask task, IReadOnlyList<Method> feasibleMethods, int depth, IReadOnlyWorldState state)
        {
            return feasibleMethods.Skip(1).ToList();
        }
    }

    /// <summary>Repeats the first feasible method in place of the second (an invalid order).</summary>
    internal sealed class DuplicateFirstStrategy : IMethodSelectionStrategy
    {
        public IReadOnlyList<Method> OrderMethods(CompoundTask task, IReadOnlyList<Method> feasibleMethods, int depth, IReadOnlyWorldState state)
        {
            var result = feasibleMethods.ToList();
            if (result.Count > 1)
            {
                result[1] = result[0];
            }

            return result;
        }
    }

    /// <summary>Records every call and keeps the declaration order; can run a callback on each call.</summary>
    internal sealed class RecordingStrategy : IMethodSelectionStrategy
    {
        public List<(string TaskId, string[] Feasible, int Depth)> Calls { get; } = new List<(string, string[], int)>();

        public Action OnCall { get; set; }

        public IReadOnlyList<Method> OrderMethods(CompoundTask task, IReadOnlyList<Method> feasibleMethods, int depth, IReadOnlyWorldState state)
        {
            Calls.Add((task.Id, feasibleMethods.Select(m => m.Id).ToArray(), depth));
            OnCall?.Invoke();
            return feasibleMethods;
        }
    }
}
