namespace HtnGraph.Hddl
{
    using System.Collections.Generic;
    using System.Linq;
    using HtnGraph.Domain;

    /// <summary>
    /// What the domain and problem readers share: the issue list, keyword clauses, parameter checks, goal
    /// descriptions, effects and task networks of the ground STRIPS fragment.
    /// </summary>
    internal abstract class HddlReader
    {
        protected List<ValidationIssue> Issues { get; } = new List<ValidationIssue>();

        protected bool HasErrors => Issues.Any(i => i.Severity == ValidationSeverity.Error);

        protected void Error(string code, ValidationElementKind kind, string id, string message)
        {
            Issues.Add(new ValidationIssue(ValidationSeverity.Error, code, kind, id, message));
        }

        protected void Warning(string code, ValidationElementKind kind, string id, string message)
        {
            Issues.Add(new ValidationIssue(ValidationSeverity.Warning, code, kind, id, message));
        }

        protected void Info(string code, ValidationElementKind kind, string id, string message)
        {
            Issues.Add(new ValidationIssue(ValidationSeverity.Info, code, kind, id, message));
        }

        protected static string At(HddlNode node)
        {
            return "line " + node.Line + ", column " + node.Column;
        }

        /// <summary>The keyword clauses of a definition after its first <paramref name="skip"/> children.</summary>
        protected List<KeyValuePair<string, HddlNode>> Clauses(HddlNode definition, int skip, ValidationElementKind kind, string id)
        {
            var clauses = new List<KeyValuePair<string, HddlNode>>();
            for (var i = skip; i < definition.Children.Count; i++)
            {
                var keyword = definition.Children[i];
                if (keyword.IsList || !keyword.Atom.StartsWith(":", System.StringComparison.Ordinal) || i + 1 >= definition.Children.Count)
                {
                    Error(HddlIssueCodes.Syntax, kind, id, At(keyword) + ": expected a keyword followed by its value");
                    return null;
                }

                clauses.Add(new KeyValuePair<string, HddlNode>(keyword.Atom, definition.Children[++i]));
            }

            return clauses;
        }

        /// <summary>Reports a non-empty parameter list; returns whether it is empty.</summary>
        protected bool EmptyList(HddlNode value, ValidationElementKind kind, string id, string what)
        {
            if (value.IsList && value.Children.Count == 0)
            {
                return true;
            }

            Error(HddlIssueCodes.Parameters, kind, id, At(value) + ": " + what + " " + (what == ":parameters" ? "is not empty: lifted elements are not supported; ground the domain first" : "is not empty: lifted HDDL is not supported; ground it first"));
            return false;
        }

        /// <summary>Reads a ground atom (p) into its predicate name.</summary>
        protected string Atom(HddlNode node, ValidationElementKind kind, string id)
        {
            if (!node.IsList || node.Children.Count == 0 || node.Children[0].IsList)
            {
                Error(HddlIssueCodes.Syntax, kind, id, At(node) + ": expected an atom (p)");
                return null;
            }

            if (node.Children.Count > 1)
            {
                Error(HddlIssueCodes.Parameters, kind, id, At(node) + ": predicate '" + node.Head + "' has arguments: lifted elements are not supported; ground the domain first");
                return null;
            }

            return node.Head;
        }

        /// <summary>Reads a goal description into literals; false after reporting an Error.</summary>
        protected bool Goal(HddlNode node, List<KeyValuePair<string, bool>> literals, ValidationElementKind kind, string id)
        {
            if (!node.IsList)
            {
                Error(HddlIssueCodes.Syntax, kind, id, At(node) + ": expected a goal description");
                return false;
            }

            if (node.Children.Count == 0)
            {
                return true;
            }

            switch (node.Head)
            {
                case "and":
                    return node.Children.Skip(1).All(child => Goal(child, literals, kind, id));
                case "not":
                    var inner = node.Children.Count == 2 ? node.Children[1] : null;
                    if (inner == null || !inner.IsList || inner.Head == null || IsOperator(inner.Head))
                    {
                        Error(HddlIssueCodes.UnsupportedConstruct, kind, id, At(node) + ": 'not' around anything but an atom is not supported");
                        return false;
                    }

                    var negated = Atom(inner, kind, id);
                    literals.Add(new KeyValuePair<string, bool>(negated, false));
                    return negated != null;
                default:
                    if (node.Head != null && IsOperator(node.Head))
                    {
                        Error(HddlIssueCodes.UnsupportedConstruct, kind, id, At(node) + ": '" + node.Head + "' is not supported");
                        return false;
                    }

                    var atom = Atom(node, kind, id);
                    literals.Add(new KeyValuePair<string, bool>(atom, true));
                    return atom != null;
            }
        }

        /// <summary>Reads an effect into literals; false after reporting an Error.</summary>
        protected bool Effect(HddlNode node, List<KeyValuePair<string, bool>> literals, ValidationElementKind kind, string id)
        {
            if (node.IsList && (node.Head == "when" || node.Head == "forall"))
            {
                Error(HddlIssueCodes.UnsupportedConstruct, kind, id, At(node) + ": '" + node.Head + "' effects are not supported");
                return false;
            }

            if (node.IsList && node.Head == "and")
            {
                return node.Children.Skip(1).All(child => Effect(child, literals, kind, id));
            }

            return Goal(node, literals, kind, id);
        }

        /// <summary>
        /// Reads a task network into task names in execution order: written order when totally ordered, else a
        /// topological order of :ordering with ties broken by written order. Null after reporting an Error.
        /// </summary>
        protected List<string> Network(
            string keyword, HddlNode network, HddlNode ordering, HddlNode constraints, ValidationElementKind kind, string id, string label)
        {
            if (constraints != null && !(constraints.IsList && constraints.Children.Count == 0))
            {
                Error(HddlIssueCodes.MethodConstraints, kind, id, At(constraints) + ": " + label + " has :constraints, which are not supported");
                return null;
            }

            var subtasks = new List<KeyValuePair<string, string>>();
            if (network != null && !Subtasks(network, subtasks, kind, id))
            {
                return null;
            }

            var ordered = keyword == ":ordered-subtasks" || keyword == ":ordered-tasks";
            if (ordered || subtasks.Count < 2)
            {
                return subtasks.Select(s => s.Value).ToList();
            }

            var edges = new List<KeyValuePair<int, int>>();
            if (ordering != null && !Orderings(ordering, subtasks, edges, kind, id))
            {
                return null;
            }

            var order = Linearize(subtasks.Count, edges);
            if (order == null)
            {
                Error(HddlIssueCodes.OrderingCycle, kind, id, At(ordering) + ": the ordering of " + label + " has a cycle");
                return null;
            }

            var names = order.Select(i => subtasks[i].Value).ToList();
            Warning(HddlIssueCodes.PartialOrder, kind, id, label + " is partially ordered; linearized as " + string.Join(", ", names));
            return names;
        }

        private static bool IsOperator(string head)
        {
            switch (head)
            {
                case "and":
                case "or":
                case "not":
                case "imply":
                case "exists":
                case "forall":
                case "=":
                case "when":
                    return true;
                default:
                    return false;
            }
        }

        /// <summary>Kahn's algorithm, always taking the earliest written subtask among those ready; null on a cycle.</summary>
        private static List<int> Linearize(int count, List<KeyValuePair<int, int>> edges)
        {
            var incoming = new int[count];
            foreach (var edge in edges)
            {
                incoming[edge.Value]++;
            }

            var done = new bool[count];
            var order = new List<int>();
            while (order.Count < count)
            {
                var next = -1;
                for (var i = 0; i < count; i++)
                {
                    if (!done[i] && incoming[i] == 0)
                    {
                        next = i;
                        break;
                    }
                }

                if (next < 0)
                {
                    return null;
                }

                done[next] = true;
                order.Add(next);
                foreach (var edge in edges)
                {
                    if (edge.Key == next)
                    {
                        incoming[edge.Value]--;
                    }
                }
            }

            return order;
        }

        private bool Subtasks(HddlNode network, List<KeyValuePair<string, string>> subtasks, ValidationElementKind kind, string id)
        {
            if (!network.IsList)
            {
                Error(HddlIssueCodes.Syntax, kind, id, At(network) + ": expected a task network");
                return false;
            }

            if (network.Children.Count == 0)
            {
                return true;
            }

            var items = network.Head == "and" ? network.Children.Skip(1) : new[] { network };
            foreach (var item in items)
            {
                var task = item;
                string subtaskId = null;
                if (item.IsList && item.Children.Count == 2 && !item.Children[0].IsList && item.Children[1].IsList)
                {
                    subtaskId = item.Children[0].Atom;
                    task = item.Children[1];
                }

                var name = Atom(task, kind, id);
                if (name == null)
                {
                    return false;
                }

                subtasks.Add(new KeyValuePair<string, string>(subtaskId, name));
            }

            return true;
        }

        private bool Orderings(HddlNode ordering, List<KeyValuePair<string, string>> subtasks, List<KeyValuePair<int, int>> edges, ValidationElementKind kind, string id)
        {
            if (!ordering.IsList)
            {
                Error(HddlIssueCodes.Syntax, kind, id, At(ordering) + ": expected an ordering");
                return false;
            }

            var items = ordering.Children.Count == 0 ? Enumerable.Empty<HddlNode>() : ordering.Head == "and" ? ordering.Children.Skip(1) : new[] { ordering };
            foreach (var item in items)
            {
                string before = null;
                string after = null;
                if (item.IsList && item.Children.Count == 3 && item.Children.All(c => !c.IsList))
                {
                    if (item.Children[1].Atom == "<")
                    {
                        before = item.Children[0].Atom;
                        after = item.Children[2].Atom;
                    }
                    else if (item.Children[0].Atom == "<")
                    {
                        before = item.Children[1].Atom;
                        after = item.Children[2].Atom;
                    }
                }

                var from = subtasks.FindIndex(s => s.Key == before);
                var to = subtasks.FindIndex(s => s.Key == after);
                if (before == null || from < 0 || to < 0)
                {
                    Error(HddlIssueCodes.Syntax, kind, id, At(item) + ": expected (id1 < id2) over subtask ids of the network");
                    return false;
                }

                edges.Add(new KeyValuePair<int, int>(from, to));
            }

            return true;
        }
    }
}
