namespace HtnGraph.Hddl
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using HtnGraph.Domain;
    using HtnGraph.World;

    /// <summary>Reads one HDDL problem file against an imported domain (rule 10 of #38).</summary>
    internal sealed class HddlProblemReader : HddlReader
    {
        private readonly HddlImportOptions _options;
        private readonly string _text;
        private readonly HddlImportResult _domain;
        private string _name = "problem";

        public HddlProblemReader(HddlImportOptions options, string text, HddlImportResult domain)
        {
            _options = options;
            _text = text;
            _domain = domain;
        }

        public HddlProblemImportResult Read()
        {
            if (_domain.Domain == null)
            {
                Error(HddlIssueCodes.DomainMismatch, ValidationElementKind.Domain, _name, "Cannot import a problem against a failed domain import.");
                return Fail();
            }

            var root = HddlParser.Parse(HddlTokenizer.Tokenize(_text), out var error);
            if (root == null)
            {
                Error(HddlIssueCodes.Syntax, ValidationElementKind.Domain, _name, error);
                return Fail();
            }

            var header = root.Children.Count > 1 ? root.Children[1] : null;
            if (root.Head != "define" || header == null || header.Head != "problem" || header.Children.Count != 2 || header.Children[1].IsList)
            {
                Error(HddlIssueCodes.Syntax, ValidationElementKind.Domain, _name, At(root) + ": expected (define (problem name) …)");
                return Fail();
            }

            _name = header.Children[1].Atom;
            var comments = _options.ReadStructuredComments && HddlCommentReader.ReadMarker(_text) > 0;
            var state = new WorldState();
            var roots = new List<CompoundTask>();
            var domainNamed = false;
            foreach (var section in root.Children.Skip(2))
            {
                switch (section.IsList ? section.Head : null)
                {
                    case ":domain":
                        domainNamed = true;
                        var named = section.Children.Count == 2 && !section.Children[1].IsList ? section.Children[1].Atom : null;
                        if (named != _domain.HddlName)
                        {
                            Error(HddlIssueCodes.DomainMismatch, ValidationElementKind.Domain, _name, At(section) + ": the problem names domain '" + named + "', not '" + _domain.HddlName + "'");
                        }

                        break;
                    case ":requirements":
                        break;
                    case ":objects":
                        if (section.Children.Count > 1)
                        {
                            Error(HddlIssueCodes.Parameters, ValidationElementKind.Domain, _name, At(section) + ": :objects is not empty: lifted HDDL is not supported; ground it first");
                        }

                        break;
                    case ":htn":
                        ReadNetwork(section, roots);
                        break;
                    case ":init":
                        ReadInit(section, state, comments);
                        break;
                    case ":goal":
                        Warning(HddlIssueCodes.GoalIgnored, ValidationElementKind.Domain, _name, At(section) + ": :goal is ignored; the plugin plans the task network");
                        break;
                    default:
                        Error(HddlIssueCodes.UnsupportedConstruct, ValidationElementKind.Domain, _name, At(section) + ": section '" + (section.Head ?? "(…)") + "' is not supported");
                        break;
                }
            }

            if (!domainNamed)
            {
                Error(HddlIssueCodes.DomainMismatch, ValidationElementKind.Domain, _name, "the problem names no domain");
            }

            foreach (var predicate in _domain.Predicates)
            {
                var key = _domain.Keys[predicate];
                if (!state.TryGetValue(key, out _))
                {
                    state.Set(key, false);
                }
            }

            return HasErrors ? Fail() : new HddlProblemImportResult(state, roots, new ValidationReport(Issues));
        }

        private void ReadNetwork(HddlNode section, List<CompoundTask> roots)
        {
            var clauses = Clauses(section, 1, ValidationElementKind.Domain, _name);
            if (clauses == null)
            {
                return;
            }

            string keyword = null;
            HddlNode network = null;
            HddlNode ordering = null;
            HddlNode constraints = null;
            foreach (var clause in clauses)
            {
                switch (clause.Key)
                {
                    case ":parameters":
                        EmptyList(clause.Value, ValidationElementKind.Domain, _name, ":parameters");
                        break;
                    case ":ordered-subtasks":
                    case ":ordered-tasks":
                    case ":subtasks":
                    case ":tasks":
                        keyword = clause.Key;
                        network = clause.Value;
                        break;
                    case ":ordering":
                        ordering = clause.Value;
                        break;
                    case ":constraints":
                        constraints = clause.Value;
                        break;
                    default:
                        Error(HddlIssueCodes.UnsupportedConstruct, ValidationElementKind.Domain, _name, At(clause.Value) + ": '" + clause.Key + "' is not supported in :htn");
                        break;
                }
            }

            var names = Network(keyword, network, ordering, constraints, ValidationElementKind.Domain, _name, "the initial task network");
            foreach (var name in names ?? new List<string>())
            {
                if (_domain.Tasks.TryGetValue(name, out var task))
                {
                    roots.Add(task);
                }
                else
                {
                    Error(HddlIssueCodes.UnknownTask, ValidationElementKind.Domain, _name, At(section) + ": '" + name + "' is not a task of domain '" + _domain.HddlName + "'");
                }
            }
        }

        private void ReadInit(HddlNode section, WorldState state, bool comments)
        {
            foreach (var literal in section.Children.Skip(1))
            {
                if (literal.IsList && literal.Head == "not")
                {
                    Error(HddlIssueCodes.UnsupportedConstruct, ValidationElementKind.Domain, _name, At(literal) + ": negative literals are not allowed in :init");
                    continue;
                }

                var predicate = Atom(literal, ValidationElementKind.Domain, _name);
                if (predicate == null)
                {
                    continue;
                }

                if (!_domain.Keys.TryGetValue(predicate, out var key))
                {
                    Warning(HddlIssueCodes.UndeclaredPredicate, ValidationElementKind.Domain, _name, At(literal) + ": predicate '" + predicate + "' is not declared by the domain");
                    key = predicate;
                }

                state.Set(key, true);
            }

            if (!comments || section.Comment == null)
            {
                return;
            }

            try
            {
                if (!HddlCommentReader.TryRead(section.Comment, out var data) || HddlCommentReader.String(data, "element") != "init")
                {
                    return;
                }

                foreach (var item in HddlCommentReader.List(data, "facts"))
                {
                    var fact = item as Dictionary<string, object> ?? throw new FormatException("A fact is not an object.");
                    var key = HddlCommentReader.String(fact, "key");
                    state.Set(string.IsNullOrEmpty(key) ? throw new FormatException("A fact has no key.") : key, HddlCommentReader.Value(fact.TryGetValue("value", out var value) ? value : null));
                }
            }
            catch (Exception exception) when (exception is FormatException || exception is OverflowException || exception is ArgumentException)
            {
                Warning(HddlIssueCodes.CommentIgnored, ValidationElementKind.Domain, _name, At(section) + ": structured comment ignored: " + exception.Message);
            }
        }

        private HddlProblemImportResult Fail()
        {
            return new HddlProblemImportResult(null, Array.Empty<CompoundTask>(), new ValidationReport(Issues));
        }
    }
}
