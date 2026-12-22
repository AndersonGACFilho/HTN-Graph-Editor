namespace HtnGraph.Domain
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using HtnGraph.Conditions;
    using HtnGraph.Effects;
    using HtnGraph.Execution;

    /// <summary>
    /// Turns the declarations recorded by a DomainBuilder into model objects: derives IDs, resolves
    /// references, clones included domains and reports every problem at once.
    /// </summary>
    internal sealed class DomainAssembler
    {
        private readonly DomainBuilder _builder;
        private readonly List<string> _problems = new List<string>();
        private readonly Dictionary<string, Constraint> _constraints = new Dictionary<string, Constraint>(StringComparer.Ordinal);
        private readonly List<Constraint> _constraintOrder = new List<Constraint>();
        private readonly Dictionary<string, EffectSet> _effectSets = new Dictionary<string, EffectSet>(StringComparer.Ordinal);
        private readonly List<EffectSet> _effectSetOrder = new List<EffectSet>();
        private readonly Dictionary<CompoundDeclaration, string> _compoundIds = new Dictionary<CompoundDeclaration, string>();
        private readonly Dictionary<PrimitiveDeclaration, string> _primitiveIds = new Dictionary<PrimitiveDeclaration, string>();
        private readonly Dictionary<MethodDeclaration, string> _methodIds = new Dictionary<MethodDeclaration, string>();

        private DomainAssembler(DomainBuilder builder)
        {
            _builder = builder;
        }

        /// <summary>Kind of one subtask declaration.</summary>
        internal enum SubtaskKind
        {
            Declared,
            UsePrimitive,
            Call,
            Task,
        }

        public static Domain Assemble(DomainBuilder builder)
        {
            return new DomainAssembler(builder).Run();
        }

        public static IncludedDomain Clone(Domain source)
        {
            var qualifier = source.Id;
            var constraints = source.Constraints.Constraints
                .ToDictionary(c => c.Name, c => new Constraint(source.Name + "/" + c.Name, c.Conditions), StringComparer.Ordinal);
            var effectSets = source.EffectSets.EffectSets
                .ToDictionary(e => e.Name, e => new EffectSet(source.Name + "/" + e.Name, e.Type, e.Effects), StringComparer.Ordinal);
            var compounds = new Dictionary<CompoundTask, CompoundTask>();
            foreach (var compound in source.Compounds)
            {
                compounds.Add(compound, new CompoundTask(
                    StableId.Qualify(qualifier, compound.Id), source.Name + "/" + compound.Name, compound.IsBehavior));
            }

            var primitives = new Dictionary<PrimitiveTask, PrimitiveTask>();
            foreach (var primitive in source.Primitives)
            {
                primitives.Add(primitive, new PrimitiveTask(
                    StableId.Qualify(qualifier, primitive.Id),
                    source.Name + "/" + primitive.Name,
                    primitive.ActionId,
                    primitive.Preconditions.Select(c => constraints[c.Name]),
                    primitive.Effects.Select(e => effectSets[e.Name])));
            }

            foreach (var compound in source.Compounds)
            {
                foreach (var method in compound.Methods)
                {
                    var subtasks = method.Subtasks.Select(task => task is CompoundTask c ? (ITask)compounds[c] : primitives[(PrimitiveTask)task]);
                    compounds[compound].AddMethod(new Method(
                        StableId.Qualify(qualifier, method.Id),
                        method.Name,
                        method.Preconditions.Select(c => constraints[c.Name]),
                        subtasks,
                        method.Invariants.Select(c => constraints[c.Name])));
                }
            }

            return new IncludedDomain(
                source,
                source.Compounds.Select(c => compounds[c]).ToList(),
                source.Primitives.Select(p => primitives[p]).ToList(),
                source.Constraints.Constraints.Select(c => constraints[c.Name]).ToList(),
                source.EffectSets.EffectSets.Select(e => effectSets[e.Name]).ToList());
        }

        private Domain Run()
        {
            _problems.AddRange(_builder.PendingProblems);
            var domainId = _builder.ExplicitId ?? Derive(_builder.Name, "domain");
            RegisterLibraries();
            DeriveIds();
            var calls = Resolve(_builder.Compounds.SelectMany(c => c.Methods), ResolveCompounds());
            if (_problems.Count > 0)
            {
                throw new DomainDefinitionException(_problems);
            }

            BindInlineActions();
            var compounds = _builder.Compounds.ToDictionary(c => c, c => new CompoundTask(_compoundIds[c], c.Name, c.IsBehavior));
            var primitives = _builder.Primitives.ToDictionary(p => p, p => new PrimitiveTask(
                _primitiveIds[p], p.Name, p.ActionId, p.Preconditions.Select(ResolveConstraint), p.Effects.Select(ResolveEffectSet)));
            foreach (var compound in _builder.Compounds)
            {
                foreach (var method in compound.Methods)
                {
                    var subtasks = method.Subtasks.Select(subtask => Subtask(subtask, compounds, primitives, calls));
                    compounds[compound].AddMethod(new Method(
                        _methodIds[method],
                        method.Name,
                        method.Preconditions.Select(ResolveConstraint),
                        subtasks.ToList(),
                        method.Invariants.Select(ResolveConstraint)));
                }
            }

            var allCompounds = _builder.Compounds.Select(c => compounds[c])
                .Concat(_builder.Includes.SelectMany(include => include.Compounds));
            return new Domain(
                domainId,
                _builder.Name,
                allCompounds,
                new ConstraintLibrary(_constraintOrder),
                new EffectLibrary(_effectSetOrder));
        }

        private void BindInlineActions()
        {
            foreach (var primitive in _builder.Primitives.Where(p => p.InlineTick != null))
            {
                primitive.ActionId = "inline." + _primitiveIds[primitive].Replace('/', '.');
                _builder.InlineActionList.Add(new InlineActionDefinition(
                    primitive.ActionId, primitive.InlineTick, primitive.SourceFile, primitive.SourceLine));
            }
        }

        private void RegisterLibraries()
        {
            foreach (var constraint in _builder.ConstraintRegistrations)
            {
                Register(constraint, constraint.Name, _constraints, _constraintOrder, "constraints");
            }

            foreach (var effectSet in _builder.EffectSetRegistrations)
            {
                Register(effectSet, effectSet.Name, _effectSets, _effectSetOrder, "effect sets");
            }
        }

        private void Register<T>(T item, string name, Dictionary<string, T> byName, List<T> order, string plural)
            where T : class
        {
            if (byName.TryGetValue(name, out var existing))
            {
                if (!ReferenceEquals(existing, item) && !existing.Equals(item))
                {
                    _problems.Add("Two different " + plural + " named '" + name + "'");
                }

                return;
            }

            byName.Add(name, item);
            order.Add(item);
        }

        private void DeriveIds()
        {
            var compoundIds = new HashSet<string>(StringComparer.Ordinal);
            foreach (var compound in _builder.Compounds)
            {
                var id = TaskId(compound.ExplicitId, compound.Name, "compound");
                if (id == null)
                {
                    continue;
                }

                _compoundIds.Add(compound, id);
                if (!compoundIds.Add(id))
                {
                    _problems.Add("Compound ID '" + id + "' is declared twice");
                }
            }

            var primitiveIds = new HashSet<string>(StringComparer.Ordinal);
            foreach (var primitive in _builder.Primitives)
            {
                var id = TaskId(primitive.ExplicitId, primitive.Name, "primitive");
                if (id == null)
                {
                    continue;
                }

                _primitiveIds.Add(primitive, id);
                if (!primitiveIds.Add(id))
                {
                    _problems.Add("Primitive '" + id + "' is declared twice; use UsePrimitive to reuse it");
                }
            }

            var methodIds = new HashSet<string>(StringComparer.Ordinal);
            foreach (var compound in _builder.Compounds)
            {
                foreach (var method in compound.Methods)
                {
                    var id = MethodId(method, compound);
                    if (id == null)
                    {
                        continue;
                    }

                    _methodIds.Add(method, id);
                    if (!methodIds.Add(id))
                    {
                        _problems.Add("Method ID '" + id + "' is declared twice");
                    }
                }
            }
        }

        private string TaskId(string explicitId, string name, string kind)
        {
            if (explicitId == null)
            {
                return Derive(name, kind);
            }

            if (!StableId.IsValidTaskId(explicitId))
            {
                _problems.Add("Invalid task ID '" + explicitId
                    + "': expected lowercase letters, digits and underscores, segments separated by '/'");
                return null;
            }

            return explicitId;
        }

        private string MethodId(MethodDeclaration method, CompoundDeclaration compound)
        {
            if (method.ExplicitId != null)
            {
                if (!StableId.IsValidMethodId(method.ExplicitId))
                {
                    _problems.Add("Invalid method ID '" + method.ExplicitId
                        + "': expected compound.method in lowercase letters, digits and underscores");
                    return null;
                }

                return method.ExplicitId;
            }

            var segment = Derive(method.Name, "method");
            return segment != null && _compoundIds.TryGetValue(compound, out var compoundId)
                ? compoundId + "." + segment
                : null;
        }

        private string Derive(string name, string kind)
        {
            try
            {
                return StableId.FromName(name);
            }
            catch (ArgumentException)
            {
                _problems.Add("Cannot derive an ID from " + kind + " name '" + name + "'; pass an explicit id");
                return null;
            }
        }

        private List<Candidate> ResolveCompounds()
        {
            var candidates = _builder.Compounds
                .Where(c => _compoundIds.ContainsKey(c))
                .Select(c => new Candidate(c.Name, _compoundIds[c], c, null))
                .ToList();
            candidates.AddRange(_builder.Includes.SelectMany(include => include.Compounds)
                .Select(c => new Candidate(c.Name, c.Id, null, c)));
            return candidates;
        }

        private Dictionary<SubtaskReference, Candidate> Resolve(
            IEnumerable<MethodDeclaration> methods, List<Candidate> compounds)
        {
            var primitives = _builder.Primitives
                .Where(p => _primitiveIds.ContainsKey(p))
                .Select(p => new Candidate(p.Name, _primitiveIds[p], p, null))
                .ToList();
            primitives.AddRange(_builder.Includes.SelectMany(include => include.Primitives)
                .Select(p => new Candidate(p.Name, p.Id, null, p)));

            var resolved = new Dictionary<SubtaskReference, Candidate>();
            foreach (var method in methods)
            {
                var methodLabel = _methodIds.TryGetValue(method, out var id) ? id : method.Name;
                foreach (var subtask in method.Subtasks)
                {
                    if (subtask.Kind == SubtaskKind.Call)
                    {
                        var match = Find(compounds, subtask.Name, "Call", methodLabel, "calls unknown compound");
                        if (match != null)
                        {
                            resolved.Add(subtask, match);
                        }
                    }
                    else if (subtask.Kind == SubtaskKind.UsePrimitive)
                    {
                        var match = Find(primitives, subtask.Name, "UsePrimitive", methodLabel, "uses unknown primitive");
                        if (match != null)
                        {
                            resolved.Add(subtask, match);
                        }
                    }
                }

                CheckNames(method.Preconditions.Concat(method.Invariants), "Method", methodLabel);
            }

            foreach (var primitive in _builder.Primitives)
            {
                var label = _primitiveIds.TryGetValue(primitive, out var id) ? id : primitive.Name;
                CheckNames(primitive.Preconditions, "Primitive", label);
                foreach (var effect in primitive.Effects.Where(e => e.Name != null))
                {
                    if (!_effectSets.ContainsKey(effect.Name))
                    {
                        _problems.Add("Primitive '" + label + "' references unknown effect set '" + effect.Name + "'");
                    }
                }
            }

            return resolved;
        }

        private void CheckNames(IEnumerable<Reference<Constraint>> references, string kind, string label)
        {
            foreach (var reference in references.Where(r => r.Name != null))
            {
                if (!_constraints.ContainsKey(reference.Name))
                {
                    _problems.Add(kind + " '" + label + "' references unknown constraint '" + reference.Name + "'");
                }
            }
        }

        private Candidate Find(List<Candidate> candidates, string text, string verb, string methodLabel, string unknown)
        {
            var byName = candidates.Where(c => string.Equals(c.Name, text, StringComparison.Ordinal)).ToList();
            if (byName.Count > 1)
            {
                _problems.Add(verb + " '" + text + "' in method '" + methodLabel + "' is ambiguous: "
                    + string.Join(", ", byName.Select(c => c.Id)));
                return null;
            }

            var match = byName.Count == 1
                ? byName[0]
                : candidates.FirstOrDefault(c => string.Equals(c.Id, text, StringComparison.Ordinal));
            if (match == null)
            {
                _problems.Add("Method '" + methodLabel + "' " + unknown + " '" + text + "'");
            }

            return match;
        }

        private ITask Subtask(
            SubtaskReference subtask,
            Dictionary<CompoundDeclaration, CompoundTask> compounds,
            Dictionary<PrimitiveDeclaration, PrimitiveTask> primitives,
            Dictionary<SubtaskReference, Candidate> resolved)
        {
            switch (subtask.Kind)
            {
                case SubtaskKind.Declared:
                    return primitives[subtask.Declared];
                case SubtaskKind.Task:
                    return subtask.Task;
                case SubtaskKind.Call:
                    var compound = resolved[subtask];
                    return compound.Built ?? compounds[(CompoundDeclaration)compound.Declaration];
                default:
                    var primitive = resolved[subtask];
                    return primitive.Built ?? primitives[(PrimitiveDeclaration)primitive.Declaration];
            }
        }

        private Constraint ResolveConstraint(Reference<Constraint> reference)
        {
            return reference.Item ?? _constraints[reference.Name];
        }

        private EffectSet ResolveEffectSet(Reference<EffectSet> reference)
        {
            return reference.Item ?? _effectSets[reference.Name];
        }

        /// <summary>A recorded compound declaration.</summary>
        internal sealed class CompoundDeclaration
        {
            public CompoundDeclaration(string name, string explicitId)
            {
                Name = name;
                ExplicitId = explicitId;
            }

            public string Name { get; }

            public string ExplicitId { get; }

            public bool IsBehavior { get; set; }

            public List<MethodDeclaration> Methods { get; } = new List<MethodDeclaration>();
        }

        /// <summary>A recorded method declaration.</summary>
        internal sealed class MethodDeclaration
        {
            public MethodDeclaration(string name, string explicitId)
            {
                Name = name;
                ExplicitId = explicitId;
            }

            public string Name { get; }

            public string ExplicitId { get; }

            public List<Reference<Constraint>> Preconditions { get; } = new List<Reference<Constraint>>();

            public List<Reference<Constraint>> Invariants { get; } = new List<Reference<Constraint>>();

            public List<SubtaskReference> Subtasks { get; } = new List<SubtaskReference>();
        }

        /// <summary>A recorded primitive declaration (from Action).</summary>
        internal sealed class PrimitiveDeclaration
        {
            public PrimitiveDeclaration(string name, string explicitId)
            {
                Name = name;
                ExplicitId = explicitId;
            }

            public string Name { get; }

            public string ExplicitId { get; }

            public string ActionId { get; set; }

            public Func<AgentContext, TaskStatus> InlineTick { get; set; }

            public string SourceFile { get; set; }

            public int SourceLine { get; set; }

            public List<Reference<Constraint>> Preconditions { get; } = new List<Reference<Constraint>>();

            public List<Reference<EffectSet>> Effects { get; } = new List<Reference<EffectSet>>();
        }

        /// <summary>A constraint or effect set given as an object or by name.</summary>
        internal readonly struct Reference<T>
            where T : class
        {
            private Reference(T item, string name)
            {
                Item = item;
                Name = name;
            }

            public T Item { get; }

            public string Name { get; }

            public static Reference<T> To(T item)
            {
                return new Reference<T>(item, null);
            }

            public static Reference<T> Named(string name)
            {
                return new Reference<T>(null, name);
            }
        }

        /// <summary>One recorded subtask of a method.</summary>
        internal sealed class SubtaskReference
        {
            public SubtaskReference(SubtaskKind kind, PrimitiveDeclaration declared, string name, ITask task)
            {
                Kind = kind;
                Declared = declared;
                Name = name;
                Task = task;
            }

            public SubtaskKind Kind { get; }

            public PrimitiveDeclaration Declared { get; }

            public string Name { get; }

            public ITask Task { get; }
        }

        /// <summary>The clone of an included domain.</summary>
        internal sealed class IncludedDomain
        {
            public IncludedDomain(
                Domain source,
                List<CompoundTask> compounds,
                List<PrimitiveTask> primitives,
                List<Constraint> constraints,
                List<EffectSet> effectSets)
            {
                Source = source;
                Compounds = compounds;
                Primitives = primitives;
                Constraints = constraints;
                EffectSets = effectSets;
            }

            public Domain Source { get; }

            public List<CompoundTask> Compounds { get; }

            public List<PrimitiveTask> Primitives { get; }

            public List<Constraint> Constraints { get; }

            public List<EffectSet> EffectSets { get; }
        }

        private sealed class Candidate
        {
            public Candidate(string name, string id, object declaration, ITask built)
            {
                Name = name;
                Id = id;
                Declaration = declaration;
                Built = built;
            }

            public string Name { get; }

            public string Id { get; }

            public object Declaration { get; }

            public ITask Built { get; }
        }
    }
}
