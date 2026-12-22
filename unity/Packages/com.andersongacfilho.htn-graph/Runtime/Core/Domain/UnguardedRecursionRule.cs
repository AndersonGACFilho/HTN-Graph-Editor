namespace HtnGraph.Domain
{
    using System;
    using System.Collections.Generic;
    using System.Linq;

    /// <summary>Reports each recursion with no condition on its path (Warning).</summary>
    internal sealed class UnguardedRecursionRule : IDomainValidationRule
    {
        public void Check(Domain domain, ICollection<ValidationIssue> issues)
        {
            var edges = domain.Compounds.ToDictionary(c => c, c => new List<CompoundTask>());
            foreach (var compound in domain.Compounds)
            {
                foreach (var method in compound.Methods)
                {
                    var guarded = method.Preconditions.Concat(method.Invariants).Any(c => c.Conditions.Count > 0 || c.IsOpaque);
                    for (var i = 0; i < method.Subtasks.Count && !guarded; i++)
                    {
                        if (method.Subtasks[i] is CompoundTask target)
                        {
                            if (!edges[compound].Contains(target))
                            {
                                edges[compound].Add(target);
                            }
                        }
                        else if (method.Subtasks[i] is PrimitiveTask primitive
                            && primitive.Preconditions.Any(c => c.Conditions.Count > 0 || c.IsOpaque))
                        {
                            guarded = true;
                        }
                    }
                }
            }

            var components = new Tarjan(domain.Compounds, edges).Run()
                .Where(component => component.Count > 1 || edges[component[0]].Contains(component[0]))
                .Select(component => component.Select(c => c.Id).OrderBy(id => id, StringComparer.Ordinal).ToList())
                .OrderBy(ids => ids[0], StringComparer.Ordinal);
            foreach (var ids in components)
            {
                issues.Add(new ValidationIssue(
                    ValidationSeverity.Warning,
                    ValidationCodes.UnguardedRecursion,
                    ValidationElementKind.Compound,
                    ids[0],
                    "Recursion through " + string.Join(" -> ", ids)
                        + " has no condition on its path; planning can only stop at the depth limit."));
            }
        }

        private sealed class Tarjan
        {
            private readonly IReadOnlyList<CompoundTask> _nodes;
            private readonly Dictionary<CompoundTask, List<CompoundTask>> _edges;
            private readonly Dictionary<CompoundTask, int> _index = new Dictionary<CompoundTask, int>();
            private readonly Dictionary<CompoundTask, int> _lowLink = new Dictionary<CompoundTask, int>();
            private readonly Stack<CompoundTask> _stack = new Stack<CompoundTask>();
            private readonly HashSet<CompoundTask> _onStack = new HashSet<CompoundTask>();
            private readonly List<List<CompoundTask>> _components = new List<List<CompoundTask>>();
            private int _nextIndex;

            public Tarjan(IReadOnlyList<CompoundTask> nodes, Dictionary<CompoundTask, List<CompoundTask>> edges)
            {
                _nodes = nodes;
                _edges = edges;
            }

            public List<List<CompoundTask>> Run()
            {
                foreach (var node in _nodes)
                {
                    if (!_index.ContainsKey(node))
                    {
                        Connect(node);
                    }
                }

                return _components;
            }

            private void Connect(CompoundTask node)
            {
                _index[node] = _nextIndex;
                _lowLink[node] = _nextIndex;
                _nextIndex++;
                _stack.Push(node);
                _onStack.Add(node);
                foreach (var target in _edges[node])
                {
                    if (!_index.ContainsKey(target))
                    {
                        Connect(target);
                        _lowLink[node] = Math.Min(_lowLink[node], _lowLink[target]);
                    }
                    else if (_onStack.Contains(target))
                    {
                        _lowLink[node] = Math.Min(_lowLink[node], _index[target]);
                    }
                }

                if (_lowLink[node] != _index[node])
                {
                    return;
                }

                var component = new List<CompoundTask>();
                CompoundTask member;
                do
                {
                    member = _stack.Pop();
                    _onStack.Remove(member);
                    component.Add(member);
                }
                while (member != node);
                _components.Add(component);
            }
        }
    }
}
