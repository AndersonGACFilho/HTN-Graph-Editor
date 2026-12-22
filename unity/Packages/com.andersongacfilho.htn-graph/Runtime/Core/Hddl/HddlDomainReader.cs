namespace HtnGraph.Hddl
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using HtnGraph.Conditions;
    using HtnGraph.Domain;
    using HtnGraph.Effects;

    /// <summary>Reads one HDDL domain file into a Domain (rules 1 to 9 and 11 to 13 of #38).</summary>
    internal sealed class HddlDomainReader : HddlReader
    {
        private readonly HddlImportOptions _options;
        private readonly string _text;
        private readonly List<string> _predicates = new List<string>();
        private readonly Dictionary<string, string> _keys = new Dictionary<string, string>(StringComparer.Ordinal);
        private readonly List<TaskDef> _tasks = new List<TaskDef>();
        private readonly List<ActionDef> _actions = new List<ActionDef>();
        private readonly List<MethodDef> _methods = new List<MethodDef>();
        private string _domainName = "domain";
        private bool _comments;
        private bool _methodPrec;

        public HddlDomainReader(HddlImportOptions options, string text)
        {
            _options = options;
            _text = text;
        }

        public HddlImportResult Read()
        {
            var root = HddlParser.Parse(HddlTokenizer.Tokenize(_text), out var error);
            if (root == null)
            {
                Error(HddlIssueCodes.Syntax, ValidationElementKind.Domain, _domainName, error);
                return Fail();
            }

            var header = root.Children.Count > 1 ? root.Children[1] : null;
            if (root.Head != "define" || header == null || header.Head != "domain" || header.Children.Count != 2 || header.Children[1].IsList)
            {
                Error(HddlIssueCodes.Syntax, ValidationElementKind.Domain, _domainName, At(root) + ": expected (define (domain name) …)");
                return Fail();
            }

            _domainName = header.Children[1].Atom;
            var marker = _options.ReadStructuredComments ? HddlCommentReader.ReadMarker(_text) : 0;
            if (marker < 0)
            {
                Warning(HddlIssueCodes.CommentIgnored, ValidationElementKind.Domain, _domainName, "unsupported structured comment format; every comment is ignored");
            }

            _comments = marker > 0;
            var sections = root.Children.Skip(2).ToList();
            foreach (var section in sections)
            {
                ReadHeaderSection(section);
            }

            foreach (var section in sections)
            {
                if (section.Head == ":task")
                {
                    ReadTask(section);
                }
                else if (section.Head == ":action")
                {
                    ReadAction(section);
                }
            }

            foreach (var section in sections.Where(s => s.Head == ":method"))
            {
                ReadMethod(section);
            }

            return HasErrors ? Fail() : Build();
        }

        private void ReadHeaderSection(HddlNode section)
        {
            switch (section.IsList ? section.Head : null)
            {
                case ":requirements":
                    foreach (var flag in section.Children.Skip(1))
                    {
                        ReadRequirement(flag);
                    }

                    break;
                case ":predicates":
                    ReadPredicates(section);
                    break;
                case ":constants":
                    if (section.Children.Count > 1)
                    {
                        Error(HddlIssueCodes.Parameters, ValidationElementKind.Domain, _domainName, At(section) + ": :constants is not empty: lifted HDDL is not supported; ground it first");
                    }

                    break;
                case ":types":
                case ":task":
                case ":action":
                case ":method":
                    break;
                case null:
                    Error(HddlIssueCodes.Syntax, ValidationElementKind.Domain, _domainName, At(section) + ": expected a section such as (:predicates …)");
                    break;
                default:
                    Error(HddlIssueCodes.UnsupportedConstruct, ValidationElementKind.Domain, _domainName, At(section) + ": section '" + section.Head + "' is not supported");
                    break;
            }
        }

        private void ReadRequirement(HddlNode flag)
        {
            switch (flag.IsList ? null : flag.Atom)
            {
                case ":htn-method-prec":
                case ":method-preconditions":
                    _methodPrec = true;
                    break;
                case ":htn":
                case ":hierarchy":
                case ":negative-preconditions":
                case ":typing":
                case ":strips":
                    break;
                default:
                    Warning(HddlIssueCodes.UnsupportedRequirement, ValidationElementKind.Domain, _domainName, At(flag) + ": requirement '" + (flag.Atom ?? "(…)") + "' is not supported and is ignored");
                    break;
            }
        }

        private void ReadPredicates(HddlNode section)
        {
            foreach (var predicate in section.Children.Skip(1))
            {
                var name = Atom(predicate, ValidationElementKind.Domain, _domainName);
                if (name != null && !_predicates.Contains(name))
                {
                    _predicates.Add(name);
                }
            }

            if (!TryComment(section, "predicates", null, ValidationElementKind.Domain, _domainName, out var data))
            {
                return;
            }

            if (!(data.TryGetValue("keys", out var keys) && keys is Dictionary<string, object> map && map.Values.All(v => v is string text && text.Length > 0)))
            {
                Warning(HddlIssueCodes.CommentIgnored, ValidationElementKind.Domain, _domainName, At(section) + ": the predicates comment has no valid key map; ignored");
                return;
            }

            foreach (var pair in map)
            {
                _keys[pair.Key] = (string)pair.Value;
            }
        }

        private void ReadTask(HddlNode section)
        {
            var name = DefinitionName(section, ValidationElementKind.Compound);
            var clauses = name == null ? null : Clauses(section, 2, ValidationElementKind.Compound, name);
            if (clauses == null || !OnlyParameters(clauses, ValidationElementKind.Compound, name))
            {
                return;
            }

            if (_tasks.Any(t => t.Hddl == name))
            {
                Error(HddlIssueCodes.Duplicate, ValidationElementKind.Compound, name, At(section) + ": task '" + name + "' is defined twice");
                return;
            }

            var task = new TaskDef { Hddl = name, Id = PlainId(name, ValidationElementKind.Compound, null), Name = name };
            if (TryComment(section, "task", name, ValidationElementKind.Compound, name, out var data))
            {
                Restore(section, ValidationElementKind.Compound, name, () =>
                {
                    task.Id = TaskId(HddlCommentReader.String(data, "id"));
                    task.Name = DisplayName(data);
                    task.Behavior = HddlCommentReader.Bool(data, "behavior");
                });
            }

            if (_tasks.Any(t => t.Id == task.Id))
            {
                Error(HddlIssueCodes.Duplicate, ValidationElementKind.Compound, task.Id, At(section) + ": another task maps to id '" + task.Id + "'");
                return;
            }

            _tasks.Add(task);
        }

        private void ReadAction(HddlNode section)
        {
            var name = DefinitionName(section, ValidationElementKind.Primitive);
            var clauses = name == null ? null : Clauses(section, 2, ValidationElementKind.Primitive, name);
            if (clauses == null)
            {
                return;
            }

            var preconditions = new List<KeyValuePair<string, bool>>();
            var effects = new List<KeyValuePair<string, bool>>();
            foreach (var clause in clauses)
            {
                switch (clause.Key)
                {
                    case ":parameters":
                        EmptyList(clause.Value, ValidationElementKind.Primitive, name, ":parameters");
                        break;
                    case ":precondition":
                        Goal(clause.Value, preconditions, ValidationElementKind.Primitive, name);
                        break;
                    case ":effects":
                        Info(HddlIssueCodes.EffectsKeyword, ValidationElementKind.Primitive, name, At(clause.Value) + ": ':effects' read as ':effect'");
                        Effect(clause.Value, effects, ValidationElementKind.Primitive, name);
                        break;
                    case ":effect":
                        Effect(clause.Value, effects, ValidationElementKind.Primitive, name);
                        break;
                    default:
                        Error(HddlIssueCodes.UnsupportedConstruct, ValidationElementKind.Primitive, name, At(clause.Value) + ": '" + clause.Key + "' is not supported in an action");
                        break;
                }
            }

            if (_actions.Any(a => a.Hddl == name))
            {
                Error(HddlIssueCodes.Duplicate, ValidationElementKind.Primitive, name, At(section) + ": action '" + name + "' is defined twice");
                return;
            }

            var action = new ActionDef
            {
                Hddl = name,
                Id = PlainId(name, ValidationElementKind.Primitive, null),
                Name = name,
                Preconditions = Constraints(name, preconditions),
                Effects = effects.Count == 0
                    ? new List<EffectSet>()
                    : new List<EffectSet> { new EffectSet(name, _options.DefaultEffectType, effects.Select(e => new Effect(Key(e.Key, name), EffectOperator.Set, e.Value))) },
            };
            if (TryComment(section, "action", name, ValidationElementKind.Primitive, name, out var data))
            {
                Restore(section, ValidationElementKind.Primitive, name, () =>
                {
                    var id = TaskId(HddlCommentReader.String(data, "id"));
                    var displayName = DisplayName(data);
                    var actionId = data.TryGetValue("actionId", out var raw) && raw != null
                        ? (raw is string text && text.Trim().Length > 0 ? text : throw new FormatException("A blank action id."))
                        : null;
                    var restoredPreconditions = HddlCommentReader.List(data, "preconditions").Select(HddlCommentReader.Constraint).ToList();
                    var restoredEffects = HddlCommentReader.List(data, "effectSets").Select(HddlCommentReader.EffectSet).ToList();
                    action.Id = id;
                    action.Name = displayName;
                    action.ActionId = actionId;
                    action.Preconditions = restoredPreconditions;
                    action.Effects = restoredEffects;
                });
            }

            if (_actions.Any(a => a.Id == action.Id))
            {
                Error(HddlIssueCodes.Duplicate, ValidationElementKind.Primitive, action.Id, At(section) + ": another action maps to id '" + action.Id + "'");
                return;
            }

            _actions.Add(action);
        }

        private void ReadMethod(HddlNode section)
        {
            var name = DefinitionName(section, ValidationElementKind.Method);
            var clauses = name == null ? null : Clauses(section, 2, ValidationElementKind.Method, name);
            if (clauses == null)
            {
                return;
            }

            string taskName = null;
            HddlNode network = null;
            string networkKeyword = null;
            HddlNode ordering = null;
            HddlNode constraints = null;
            var preconditions = new List<KeyValuePair<string, bool>>();
            foreach (var clause in clauses)
            {
                switch (clause.Key)
                {
                    case ":parameters":
                        EmptyList(clause.Value, ValidationElementKind.Method, name, ":parameters");
                        break;
                    case ":task":
                        taskName = Atom(clause.Value, ValidationElementKind.Method, name);
                        break;
                    case ":precondition":
                        Goal(clause.Value, preconditions, ValidationElementKind.Method, name);
                        break;
                    case ":ordered-subtasks":
                    case ":ordered-tasks":
                    case ":subtasks":
                    case ":tasks":
                        networkKeyword = clause.Key;
                        network = clause.Value;
                        break;
                    case ":ordering":
                        ordering = clause.Value;
                        break;
                    case ":constraints":
                        constraints = clause.Value;
                        break;
                    default:
                        Error(HddlIssueCodes.UnsupportedConstruct, ValidationElementKind.Method, name, At(clause.Value) + ": '" + clause.Key + "' is not supported in a method");
                        break;
                }
            }

            var subtasks = Network(networkKeyword, network, ordering, constraints, ValidationElementKind.Method, name, "method '" + name + "'");
            var task = _tasks.FirstOrDefault(t => t.Hddl == taskName);
            if (taskName == null || task == null)
            {
                Error(HddlIssueCodes.UnknownTask, ValidationElementKind.Method, name, At(section) + ": method '" + name + "' decomposes " + (taskName == null ? "no task" : "unknown task '" + taskName + "'"));
                return;
            }

            if (subtasks == null)
            {
                return;
            }

            if (preconditions.Count > 0 && !_methodPrec)
            {
                Info(HddlIssueCodes.MethodPrecUndeclared, ValidationElementKind.Method, name, "method '" + name + "' has a precondition without the :htn-method-prec requirement");
            }

            if (_methods.Any(m => m.Hddl == name))
            {
                Error(HddlIssueCodes.Duplicate, ValidationElementKind.Method, name, At(section) + ": method '" + name + "' is defined twice");
                return;
            }

            var method = new MethodDef
            {
                Hddl = name,
                Task = task,
                Id = PlainId(name, ValidationElementKind.Method, task.Id),
                Name = name,
                Preconditions = Constraints(name, preconditions),
                Invariants = new List<Constraint>(),
                Subtasks = subtasks,
                Node = section,
            };
            if (TryComment(section, "method", name, ValidationElementKind.Method, name, out var data))
            {
                Restore(section, ValidationElementKind.Method, name, () =>
                {
                    var id = HddlCommentReader.String(data, "id");
                    if (!StableId.IsValidMethodId(id))
                    {
                        throw new FormatException("Invalid method id '" + id + "'.");
                    }

                    var displayName = DisplayName(data);
                    var restoredPreconditions = HddlCommentReader.List(data, "preconditions").Select(HddlCommentReader.Constraint).ToList();
                    var restoredInvariants = HddlCommentReader.List(data, "invariants").Select(HddlCommentReader.Constraint).ToList();
                    method.Id = id;
                    method.Name = displayName;
                    method.Preconditions = restoredPreconditions;
                    method.Invariants = restoredInvariants;
                });
            }

            if (_methods.Any(m => m.Id == method.Id))
            {
                Error(HddlIssueCodes.Duplicate, ValidationElementKind.Method, method.Id, At(section) + ": another method maps to id '" + method.Id + "'");
                return;
            }

            _methods.Add(method);
        }

        private HddlImportResult Build()
        {
            var compounds = new Dictionary<string, CompoundTask>(StringComparer.Ordinal);
            var primitives = new Dictionary<string, PrimitiveTask>(StringComparer.Ordinal);
            Domain domain;
            try
            {
                foreach (var task in _tasks)
                {
                    compounds[task.Hddl] = new CompoundTask(task.Id, task.Name, task.Behavior);
                }

                foreach (var action in _actions)
                {
                    primitives[action.Hddl] = new PrimitiveTask(action.Id, action.Name, action.ActionId, action.Preconditions, action.Effects);
                }

                foreach (var method in _methods)
                {
                    var subtasks = new List<ITask>();
                    foreach (var name in method.Subtasks)
                    {
                        if (compounds.TryGetValue(name, out var compound))
                        {
                            subtasks.Add(compound);
                        }
                        else if (primitives.TryGetValue(name, out var primitive))
                        {
                            subtasks.Add(primitive);
                        }
                        else
                        {
                            Error(HddlIssueCodes.UnknownTask, ValidationElementKind.Method, method.Id, At(method.Node) + ": method '" + method.Hddl + "' uses unknown task '" + name + "'");
                        }
                    }

                    compounds[method.Task.Hddl].AddMethod(new Method(method.Id, method.Name, method.Preconditions, subtasks, method.Invariants));
                }

                if (HasErrors)
                {
                    return Fail();
                }

                domain = new Domain(HddlNameMapper.ToId(_domainName), _domainName, _tasks.Select(t => compounds[t.Hddl]));
            }
            catch (DomainDefinitionException exception)
            {
                Error(HddlIssueCodes.Duplicate, ValidationElementKind.Domain, _domainName, exception.Message);
                return Fail();
            }

            var issues = new List<ValidationIssue>(Issues);
            issues.AddRange(new DomainValidator().Validate(domain).Issues);
            var reachable = new HashSet<PrimitiveTask>(domain.Primitives);
            var unbound = _actions.Select(a => primitives[a.Hddl]).Where(p => reachable.Contains(p) && p.ActionId == null).Select(p => p.Id).ToList();
            var names = new Dictionary<string, string>(StringComparer.Ordinal) { [_domainName] = domain.Id };
            foreach (var predicate in _predicates)
            {
                names[predicate] = Key(predicate, null);
            }

            foreach (var pair in _tasks.Select(t => (t.Hddl, t.Id)).Concat(_methods.Select(m => (m.Hddl, m.Id))).Concat(_actions.Select(a => (a.Hddl, a.Id))))
            {
                names[pair.Hddl] = pair.Id;
            }

            return new HddlImportResult(domain, new ValidationReport(issues), unbound, names, _domainName, _predicates.ToList(), Keys(), compounds);
        }

        private HddlImportResult Fail()
        {
            return new HddlImportResult(
                null,
                new ValidationReport(Issues),
                Array.Empty<string>(),
                new Dictionary<string, string>(StringComparer.Ordinal),
                _domainName,
                _predicates.ToList(),
                Keys(),
                new Dictionary<string, CompoundTask>(StringComparer.Ordinal));
        }

        private Dictionary<string, string> Keys()
        {
            return _predicates.ToDictionary(p => p, p => _keys.TryGetValue(p, out var key) ? key : p, StringComparer.Ordinal);
        }

        private string DefinitionName(HddlNode section, ValidationElementKind kind)
        {
            if (section.Children.Count < 2 || section.Children[1].IsList)
            {
                Error(HddlIssueCodes.Syntax, kind, _domainName, At(section) + ": expected a name after '" + section.Head + "'");
                return null;
            }

            return section.Children[1].Atom;
        }

        private bool OnlyParameters(List<KeyValuePair<string, HddlNode>> clauses, ValidationElementKind kind, string name)
        {
            var ok = true;
            foreach (var clause in clauses)
            {
                if (clause.Key == ":parameters")
                {
                    ok &= EmptyList(clause.Value, kind, name, ":parameters");
                }
                else
                {
                    Error(HddlIssueCodes.UnsupportedConstruct, kind, name, At(clause.Value) + ": '" + clause.Key + "' is not supported in a task");
                    ok = false;
                }
            }

            return ok;
        }

        private string PlainId(string name, ValidationElementKind kind, string compoundId)
        {
            var id = HddlNameMapper.ToId(name);
            if (id != name)
            {
                Info(HddlIssueCodes.IdSanitized, kind, name, "'" + name + "' becomes id '" + id + "'");
            }

            return compoundId == null ? id : compoundId + "." + id;
        }

        private List<Constraint> Constraints(string name, List<KeyValuePair<string, bool>> literals)
        {
            return literals.Count == 0
                ? new List<Constraint>()
                : new List<Constraint> { new Constraint(name, literals.Select(l => new Condition(Key(l.Key, name), ConditionOperator.Equal, l.Value))) };
        }

        /// <summary>The world-state key of a predicate; declares an unknown predicate with a Warning.</summary>
        private string Key(string predicate, string elementId)
        {
            if (!_predicates.Contains(predicate))
            {
                _predicates.Add(predicate);
                Warning(HddlIssueCodes.UndeclaredPredicate, ValidationElementKind.Domain, elementId ?? _domainName, "predicate '" + predicate + "' is used without declaration; declared implicitly");
            }

            return _keys.TryGetValue(predicate, out var key) ? key : predicate;
        }

        private bool TryComment(HddlNode node, string element, string hddl, ValidationElementKind kind, string id, out Dictionary<string, object> data)
        {
            data = null;
            if (!_comments || node.Comment == null)
            {
                return false;
            }

            try
            {
                if (!HddlCommentReader.TryRead(node.Comment, out data))
                {
                    return false;
                }
            }
            catch (FormatException exception)
            {
                Warning(HddlIssueCodes.CommentIgnored, kind, id, At(node) + ": malformed structured comment (" + exception.Message + "); ignored");
                return false;
            }

            string problem = null;
            if (HddlCommentReader.String(data, "element") != element)
            {
                problem = "it describes another kind of element";
            }
            else if (hddl != null && HddlCommentReader.String(data, "hddl")?.ToLowerInvariant() != hddl)
            {
                problem = "it describes another element";
            }
            else if (hddl != null && HddlCommentReader.String(data, "digest") != HddlElementDigest.Of(_text.Substring(node.Start, node.End - node.Start + 1)))
            {
                problem = "the element was edited after export";
            }

            if (problem == null)
            {
                return true;
            }

            Warning(HddlIssueCodes.CommentIgnored, kind, id, At(node) + ": structured comment ignored: " + problem);
            data = null;
            return false;
        }

        private void Restore(HddlNode node, ValidationElementKind kind, string id, Action restore)
        {
            try
            {
                restore();
            }
            catch (Exception exception) when (exception is FormatException || exception is ArgumentException || exception is OverflowException
                || exception is WorldValueException || exception is DomainDefinitionException)
            {
                Warning(HddlIssueCodes.CommentIgnored, kind, id, At(node) + ": structured comment ignored: " + exception.Message);
            }
        }

        private static string TaskId(string id)
        {
            return StableId.IsValidTaskId(id) ? id : throw new FormatException("Invalid id '" + id + "'.");
        }

        private static string DisplayName(Dictionary<string, object> data)
        {
            var name = HddlCommentReader.String(data, "name");
            return string.IsNullOrWhiteSpace(name) ? throw new FormatException("A display name is missing.") : name;
        }

        private sealed class TaskDef
        {
            public string Hddl { get; set; }

            public string Id { get; set; }

            public string Name { get; set; }

            public bool Behavior { get; set; }
        }

        private sealed class ActionDef
        {
            public string Hddl { get; set; }

            public string Id { get; set; }

            public string Name { get; set; }

            public string ActionId { get; set; }

            public List<Constraint> Preconditions { get; set; }

            public List<EffectSet> Effects { get; set; }
        }

        private sealed class MethodDef
        {
            public string Hddl { get; set; }

            public TaskDef Task { get; set; }

            public string Id { get; set; }

            public string Name { get; set; }

            public List<Constraint> Preconditions { get; set; }

            public List<Constraint> Invariants { get; set; }

            public List<string> Subtasks { get; set; }

            public HddlNode Node { get; set; }
        }
    }
}
