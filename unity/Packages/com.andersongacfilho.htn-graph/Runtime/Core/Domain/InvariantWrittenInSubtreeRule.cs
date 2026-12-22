namespace HtnGraph.Domain
{
    using System;
    using System.Collections.Generic;
    using System.Linq;

    /// <summary>Reports each invariant key written by an effect in the method's own subtree (Warning).</summary>
    internal sealed class InvariantWrittenInSubtreeRule : IDomainValidationRule
    {
        public void Check(Domain domain, ICollection<ValidationIssue> issues)
        {
            foreach (var method in domain.Methods)
            {
                if (method.Invariants.Count == 0)
                {
                    continue;
                }

                var subtree = Subtree(method);
                var reported = new HashSet<string>(StringComparer.Ordinal);
                foreach (var key in method.Invariants.SelectMany(c => c.Conditions).Select(c => c.Key))
                {
                    if (!reported.Add(key))
                    {
                        continue;
                    }

                    var writer = subtree.FirstOrDefault(primitive => Writes(primitive, key));
                    if (writer != null)
                    {
                        issues.Add(new ValidationIssue(
                            ValidationSeverity.Warning,
                            ValidationCodes.InvariantWrittenInSubtree,
                            ValidationElementKind.Method,
                            method.Id,
                            "Invariant key '" + key + "' of method '" + method.Id + "' is written by primitive '" + writer.Id
                                + "' in the method's own subtree; the method would invalidate itself."));
                    }
                }
            }
        }

        private static List<PrimitiveTask> Subtree(Method method)
        {
            var primitives = new List<PrimitiveTask>();
            var seenPrimitives = new HashSet<PrimitiveTask>();
            var visitedCompounds = new HashSet<CompoundTask>();
            Visit(method, primitives, seenPrimitives, visitedCompounds);
            return primitives;
        }

        private static void Visit(
            Method method, List<PrimitiveTask> primitives, HashSet<PrimitiveTask> seenPrimitives, HashSet<CompoundTask> visitedCompounds)
        {
            foreach (var subtask in method.Subtasks)
            {
                if (subtask is PrimitiveTask primitive)
                {
                    if (seenPrimitives.Add(primitive))
                    {
                        primitives.Add(primitive);
                    }
                }
                else if (subtask is CompoundTask compound && visitedCompounds.Add(compound))
                {
                    foreach (var inner in compound.Methods)
                    {
                        Visit(inner, primitives, seenPrimitives, visitedCompounds);
                    }
                }
            }
        }

        private static bool Writes(PrimitiveTask primitive, string key)
        {
            return primitive.Effects.SelectMany(set => set.Effects)
                .Any(effect => string.Equals(effect.Key, key, StringComparison.Ordinal));
        }
    }
}
