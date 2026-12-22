namespace HtnGraph.Hddl
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using HtnGraph.Conditions;
    using HtnGraph.Domain;
    using HtnGraph.Effects;
    using HtnGraph.World;

    /// <summary>Writes a Domain, and optionally a problem, as HDDL (STRIPS fragment of Höller et al.) with a loss report.</summary>
    public sealed class HddlExporter
    {
        private readonly HddlExportOptions _options;
        private readonly DomainValidator _validator;

        /// <summary>Creates an exporter.</summary>
        /// <param name="options">Settings, or null for the defaults.</param>
        public HddlExporter(HddlExportOptions options = null)
            : this(options, new DomainValidator())
        {
        }

        internal HddlExporter(HddlExportOptions options, DomainValidator validator)
        {
            _options = options ?? new HddlExportOptions();
            _validator = validator ?? new DomainValidator();
        }

        /// <summary>Exports the domain definition.</summary>
        /// <param name="domain">The domain.</param>
        /// <returns>The text, the losses, the validation report and the name map.</returns>
        /// <exception cref="ArgumentNullException">domain is null.</exception>
        public HddlExportResult ExportDomain(Domain domain)
        {
            if (domain == null)
            {
                throw new ArgumentNullException(nameof(domain));
            }

            var validation = _validator.Validate(domain);
            if (Blocks(validation))
            {
                return new HddlExportResult(false, string.Empty, new HddlLossReport(new HddlLoss[0]), validation, new Dictionary<string, string>());
            }

            var run = new Run(_options.WriteStructuredComments);
            run.WriteDomain(domain);
            return new HddlExportResult(true, run.Writer.ToString(), new HddlLossReport(run.Losses), validation, run.NameMap());
        }

        /// <summary>Exports a problem: the ordered roots as the initial task network and the boolean facts as the initial state.</summary>
        /// <param name="domain">The domain the problem belongs to.</param>
        /// <param name="problemName">The problem name.</param>
        /// <param name="roots">Root compounds, in order.</param>
        /// <param name="initialState">The initial state.</param>
        /// <returns>The text, the losses, the validation report and the name map.</returns>
        /// <exception cref="ArgumentNullException">An argument is null.</exception>
        /// <exception cref="ArgumentException">The name is blank or a root is not a Compound of the domain.</exception>
        public HddlExportResult ExportProblem(Domain domain, string problemName, IReadOnlyList<CompoundTask> roots, IReadOnlyWorldState initialState)
        {
            if (domain == null)
            {
                throw new ArgumentNullException(nameof(domain));
            }

            if (roots == null)
            {
                throw new ArgumentNullException(nameof(roots));
            }

            if (initialState == null)
            {
                throw new ArgumentNullException(nameof(initialState));
            }

            if (string.IsNullOrWhiteSpace(problemName))
            {
                throw new ArgumentException("A problem name is required.", nameof(problemName));
            }

            foreach (var root in roots)
            {
                if (root == null || !domain.TryGetCompound(root.Id, out var found) || found != root)
                {
                    throw new ArgumentException("Root '" + root?.Id + "' is not a Compound of domain '" + domain.Name + "'.", nameof(roots));
                }
            }

            var validation = _validator.Validate(domain);
            if (Blocks(validation))
            {
                return new HddlExportResult(false, string.Empty, new HddlLossReport(new HddlLoss[0]), validation, new Dictionary<string, string>());
            }

            var names = new Run(false);
            names.WriteDomain(domain);
            var run = new Run(_options.WriteStructuredComments, names);
            run.WriteProblem(domain, problemName, roots, initialState);
            return new HddlExportResult(true, run.Writer.ToString(), new HddlLossReport(run.Losses), validation, run.NameMap());
        }

        private static bool Blocks(ValidationReport validation)
        {
            return validation.Issues.Any(issue => issue.Severity == ValidationSeverity.Error && !IsActionBinding(issue.Code));
        }

        private static bool IsActionBinding(string code)
        {
            return code == ValidationCodes.PrimitiveWithoutAction || code == ValidationCodes.UnregisteredAction;
        }

        /// <summary>One export: the writer, the name mappers and the losses.</summary>
        private sealed class Run
        {
            private readonly bool _comments;
            private readonly HddlNameMapper _predicates;
            private readonly HddlNameMapper _tasks;
            private readonly HashSet<string> _groupings = new HashSet<string>(StringComparer.Ordinal);
            private readonly List<KeyValuePair<string, string>> _otherNames = new List<KeyValuePair<string, string>>();

            public Run(bool comments, Run names = null)
            {
                _comments = comments;
                _predicates = names?._predicates ?? new HddlNameMapper();
                _tasks = names?._tasks ?? new HddlNameMapper();
            }

            public HddlWriter Writer { get; } = new HddlWriter();

            public List<HddlLoss> Losses { get; } = new List<HddlLoss>();

            public IReadOnlyDictionary<string, string> NameMap()
            {
                var map = new Dictionary<string, string>(StringComparer.Ordinal);
                foreach (var pair in _otherNames.Concat(_predicates.Map).Concat(_tasks.Map))
                {
                    map[pair.Key] = pair.Value;
                }

                return map;
            }

            public void WriteDomain(Domain domain)
            {
                var domainName = Rename(domain.Name, domain.Name, HddlNameMapper.Normalize(domain.Name));
                _otherNames.Add(new KeyValuePair<string, string>(domain.Name, domainName));
                var tasks = domain.Compounds.Select(TaskElement).ToList();
                var methods = domain.Compounds.SelectMany(c => c.Methods.Select(m => MethodElement(c, m))).ToList();
                var actions = domain.Primitives.OrderBy(p => HddlNameMapper.Normalize(p.Id), StringComparer.Ordinal).Select(ActionElement).ToList();
                var requirements = ":htn" + (methods.Any(m => m.HasPrecondition) ? " :htn-method-prec" : string.Empty)
                    + (methods.Concat(actions).Any(e => e.HasNegative) ? " :negative-preconditions" : string.Empty);

                if (_comments)
                {
                    Writer.Line(0, "; @htn-graph format=1");
                }

                Writer.Line(0, "(define (domain " + domainName + ")");
                Writer.Line(1, "(:requirements " + requirements + ")");
                var predicates = _predicates.Map.OrderBy(p => p.Value, StringComparer.Ordinal).ToList();
                if (_comments)
                {
                    Writer.Line(1, "; @htn " + HddlCommentJson.Object(("element", HddlCommentJson.String("predicates")),
                        ("keys", "{" + string.Join(",", predicates.Select(p => HddlCommentJson.String(p.Value) + ":" + HddlCommentJson.String(p.Key))) + "}")));
                }

                if (predicates.Count == 0)
                {
                    Writer.Line(1, "(:predicates)");
                }
                else
                {
                    Writer.Line(1, "(:predicates");
                    foreach (var predicate in predicates)
                    {
                        Writer.Line(2, "(" + predicate.Value + ")");
                    }

                    Writer.CloseLast();
                }

                foreach (var element in tasks.Concat(methods).Concat(actions))
                {
                    if (_comments)
                    {
                        Writer.Line(1, "; @htn " + element.Comment(HddlElementDigest.Of(element.Expression())));
                    }

                    Writer.Element(1, element.Render());
                }

                Writer.CloseLast();
            }

            public void WriteProblem(Domain domain, string problemName, IReadOnlyList<CompoundTask> roots, IReadOnlyWorldState state)
            {
                var name = Rename(problemName, problemName, HddlNameMapper.Normalize(problemName));
                _otherNames.Add(new KeyValuePair<string, string>(problemName, name));
                if (_comments)
                {
                    Writer.Line(0, "; @htn-graph format=1");
                }

                Writer.Line(0, "(define (problem " + name + ")");
                Writer.Line(1, "(:domain " + HddlNameMapper.Normalize(domain.Name) + ")");
                Writer.Line(1, "(:htn");
                Writer.Line(2, ":parameters ()");
                Writer.Line(2, ":ordered-subtasks (and" + string.Concat(roots.Select(r => " (" + _tasks.Get(r.Id) + ")")) + "))");
                var facts = state.GetEntries();
                var nonBoolean = facts.Where(f => f.Value.Kind != WorldValueKind.Bool).ToList();
                foreach (var fact in nonBoolean)
                {
                    Losses.Add(new HddlLoss(HddlLossKind.NonBooleanFact, fact.Key, fact.Key + " = " + fact.Value, _comments));
                }

                if (_comments && nonBoolean.Count > 0)
                {
                    Writer.Line(1, "; @htn " + HddlCommentJson.Object(("element", HddlCommentJson.String("init")),
                        ("facts", HddlCommentJson.Array(nonBoolean.Select(f => HddlCommentJson.Object(("key", HddlCommentJson.String(f.Key)), ("value", HddlCommentJson.Value(f.Value))))))));
                }

                var literals = facts.Where(f => f.Value.Kind == WorldValueKind.Bool && f.Value.AsBool()).Select(f => _predicates.Get(f.Key)).OrderBy(n => n, StringComparer.Ordinal).ToList();
                if (literals.Count == 0)
                {
                    Writer.Line(1, "(:init)");
                }
                else
                {
                    Writer.Line(1, "(:init");
                    foreach (var literal in literals)
                    {
                        Writer.Line(2, "(" + literal + ")");
                    }

                    Writer.CloseLast();
                }

                Writer.CloseLast();
            }

            private string Rename(string elementId, string original, string mapped)
            {
                if (mapped != original)
                {
                    Losses.Add(new HddlLoss(HddlLossKind.Renamed, elementId, original + " -> " + mapped, _comments));
                }

                return mapped;
            }

            private void Named(string elementId, string id, string name)
            {
                if (name != id)
                {
                    Losses.Add(new HddlLoss(HddlLossKind.DisplayName, elementId, name, _comments));
                }
            }

            private Element TaskElement(CompoundTask task)
            {
                var name = MapTask(task.Id, task.Id);
                Named(task.Id, task.Id, task.Name);
                if (task.IsBehavior)
                {
                    Losses.Add(new HddlLoss(HddlLossKind.BehaviorTag, task.Id, "behavior", _comments));
                }

                return new Element(new[] { "(:task " + name + " :parameters ())" }, false, false, digest => HddlCommentJson.Object(
                    ("element", HddlCommentJson.String("task")), ("hddl", HddlCommentJson.String(name)), ("id", HddlCommentJson.String(task.Id)),
                    ("name", HddlCommentJson.String(task.Name)), ("digest", HddlCommentJson.String(digest)), ("behavior", HddlCommentJson.Bool(task.IsBehavior))));
            }

            private Element MethodElement(CompoundTask compound, Method method)
            {
                var name = MapTask(method.Id, method.Id.Replace('.', '-'));
                Named(method.Id, method.Id, method.Name);
                var literals = Literals(method.Id, method.Preconditions).ToList();
                foreach (var invariant in method.Invariants.Where(i => !i.IsOpaque))
                {
                    Losses.Add(new HddlLoss(HddlLossKind.InvariantAsPrecondition, method.Id, invariant.Name, _comments));
                }

                literals.AddRange(Literals(method.Id, method.Invariants));
                var lines = new List<string> { "(:method " + name, ":parameters ()", ":task (" + _tasks.Get(compound.Id) + ")" };
                if (literals.Count > 0)
                {
                    lines.Add(":precondition (and " + string.Join(" ", literals) + ")");
                }

                if (method.Subtasks.Count > 0)
                {
                    lines.Add(":ordered-subtasks (and " + string.Join(" ", method.Subtasks.Select(s => "(" + _tasks.Get(s.Id) + ")")) + ")");
                }

                lines[lines.Count - 1] += ")";
                return new Element(lines, literals.Count > 0, literals.Any(l => l.StartsWith("(not", StringComparison.Ordinal)), digest => HddlCommentJson.Object(
                    ("element", HddlCommentJson.String("method")), ("hddl", HddlCommentJson.String(name)), ("id", HddlCommentJson.String(method.Id)),
                    ("name", HddlCommentJson.String(method.Name)), ("digest", HddlCommentJson.String(digest)),
                    ("preconditions", HddlCommentJson.Array(method.Preconditions.Where(c => !c.IsOpaque).Select(HddlCommentJson.Constraint))),
                    ("invariants", HddlCommentJson.Array(method.Invariants.Where(c => !c.IsOpaque).Select(HddlCommentJson.Constraint)))));
            }

            private Element ActionElement(PrimitiveTask primitive)
            {
                var name = MapTask(primitive.Id, primitive.Id);
                Named(primitive.Id, primitive.Id, primitive.Name);
                var preconditions = Literals(primitive.Id, primitive.Preconditions).ToList();
                var effects = new List<string>();
                foreach (var set in primitive.Effects)
                {
                    if (set.IsOpaque)
                    {
                        Losses.Add(new HddlLoss(HddlLossKind.FreeLogic, primitive.Id, set.Name + " (" + set.Origin + ")", false));
                        continue;
                    }

                    Losses.Add(new HddlLoss(HddlLossKind.EffectType, primitive.Id, set.Name + " " + set.Type, _comments));
                    Group(primitive.Id, "effects:" + set.Name, set.Name);
                    effects.AddRange(set.Effects.Select(e => EffectLiteral(primitive.Id, e)).Where(l => l != null));
                }

                Losses.Add(new HddlLoss(HddlLossKind.ActionBinding, primitive.Id, primitive.ActionId ?? "none", _comments));
                var lines = new List<string> { "(:action " + name, ":parameters ()" };
                if (preconditions.Count > 0)
                {
                    lines.Add(":precondition (and " + string.Join(" ", preconditions) + ")");
                }

                if (effects.Count > 0)
                {
                    lines.Add(":effect (and " + string.Join(" ", effects) + ")");
                }

                lines[lines.Count - 1] += ")";
                return new Element(lines, false, preconditions.Any(l => l.StartsWith("(not", StringComparison.Ordinal)), digest => HddlCommentJson.Object(
                    ("element", HddlCommentJson.String("action")), ("hddl", HddlCommentJson.String(name)), ("id", HddlCommentJson.String(primitive.Id)),
                    ("name", HddlCommentJson.String(primitive.Name)), ("digest", HddlCommentJson.String(digest)),
                    ("actionId", HddlCommentJson.String(primitive.ActionId)),
                    ("preconditions", HddlCommentJson.Array(primitive.Preconditions.Where(c => !c.IsOpaque).Select(HddlCommentJson.Constraint))),
                    ("effectSets", HddlCommentJson.Array(primitive.Effects.Where(e => !e.IsOpaque).Select(HddlCommentJson.EffectSet)))));
            }

            private string MapTask(string id, string canonical)
            {
                var mapped = _tasks.Get(id);
                Rename(id, canonical, mapped);
                return mapped;
            }

            private IEnumerable<string> Literals(string elementId, IReadOnlyList<Constraint> constraints)
            {
                var literals = new List<string>();
                foreach (var constraint in constraints)
                {
                    if (constraint.IsOpaque)
                    {
                        Losses.Add(new HddlLoss(HddlLossKind.FreeLogic, elementId, constraint.Name + " (" + constraint.Origin + ")", false));
                        continue;
                    }

                    Group(elementId, "conditions:" + constraint.Name, constraint.Name);
                    foreach (var condition in constraint.Conditions)
                    {
                        var literal = ConditionLiteral(condition);
                        if (literal == null)
                        {
                            Losses.Add(new HddlLoss(HddlLossKind.NonBooleanCondition, elementId, condition.ToString(), _comments));
                        }
                        else
                        {
                            literals.Add(literal);
                        }
                    }
                }

                return literals;
            }

            private void Group(string elementId, string key, string name)
            {
                if (_groupings.Add(key))
                {
                    Losses.Add(new HddlLoss(HddlLossKind.Grouping, elementId, name, _comments));
                }
            }

            private string ConditionLiteral(Condition condition)
            {
                if (condition.Expected.Kind != WorldValueKind.Bool
                    || (condition.Operator != ConditionOperator.Equal && condition.Operator != ConditionOperator.NotEqual))
                {
                    return null;
                }

                var positive = condition.Expected.AsBool() == (condition.Operator == ConditionOperator.Equal);
                var atom = "(" + Predicate(condition.Key) + ")";
                return positive ? atom : "(not " + atom + ")";
            }

            private string EffectLiteral(string elementId, Effect effect)
            {
                switch (effect.Operator)
                {
                    case EffectOperator.Set when effect.Value.Kind == WorldValueKind.Bool:
                        var atom = "(" + Predicate(effect.Key) + ")";
                        return effect.Value.AsBool() ? atom : "(not " + atom + ")";
                    case EffectOperator.Set:
                        Losses.Add(new HddlLoss(HddlLossKind.NonBooleanEffect, elementId, effect.Key + " = " + effect.Value, _comments));
                        return null;
                    case EffectOperator.Not:
                        Losses.Add(new HddlLoss(HddlLossKind.NotEffect, elementId, effect.Key + " not", _comments));
                        return null;
                    default:
                        Losses.Add(new HddlLoss(HddlLossKind.ArithmeticEffect, elementId, effect.Key + " " + effect.Operator + " " + effect.Value, _comments));
                        return null;
                }
            }

            private string Predicate(string key)
            {
                var known = _predicates.Map.ContainsKey(key);
                var mapped = _predicates.Get(key);
                if (!known)
                {
                    Rename(key, key, mapped);
                }

                return mapped;
            }
        }

        /// <summary>A task, method or action: its lines and its comment builder.</summary>
        private sealed class Element
        {
            private readonly IReadOnlyList<string> _lines;
            private readonly Func<string, string> _comment;

            public Element(IReadOnlyList<string> lines, bool hasPrecondition, bool hasNegative, Func<string, string> comment)
            {
                _lines = lines;
                HasPrecondition = hasPrecondition;
                HasNegative = hasNegative;
                _comment = comment;
            }

            public bool HasPrecondition { get; }

            public bool HasNegative { get; }

            public IReadOnlyList<string> Render()
            {
                return _lines.Select((line, i) => i == 0 ? line : new string(' ', 4) + line).ToList();
            }

            /// <summary>The S-expression as written, from its opening parenthesis to its closing one.</summary>
            public string Expression()
            {
                return string.Join("\n", Render());
            }

            public string Comment(string digest)
            {
                return _comment(digest);
            }
        }
    }
}
