namespace HtnGraph.Domain
{
    using System;
    using System.Collections.Generic;
    using System.Collections.ObjectModel;
    using HtnGraph.Conditions;
    using HtnGraph.Effects;

    /// <summary>
    /// Immutable set of compound tasks, their methods, primitives and named constraints and effects.
    /// </summary>
    public sealed class Domain
    {
        private readonly Dictionary<string, CompoundTask> _compoundsById =
            new Dictionary<string, CompoundTask>(StringComparer.Ordinal);

        private readonly Dictionary<string, PrimitiveTask> _primitivesById =
            new Dictionary<string, PrimitiveTask>(StringComparer.Ordinal);

        private readonly Dictionary<string, Method> _methodsById = new Dictionary<string, Method>(StringComparer.Ordinal);
        private readonly Dictionary<Method, CompoundTask> _owners = new Dictionary<Method, CompoundTask>();

        /// <summary>Builds the domain from its compounds, collects everything reachable and freezes it.</summary>
        /// <param name="id">Stable domain ID (one segment); trimmed.</param>
        /// <param name="name">Display name; trimmed.</param>
        /// <param name="compounds">Declared compounds, in order.</param>
        /// <param name="constraints">Named constraints to include, or null.</param>
        /// <param name="effects">Named effect sets to include, or null.</param>
        /// <exception cref="DomainDefinitionException">Invalid ID or name, duplicate IDs or conflicting names, all listed.</exception>
        /// <exception cref="ArgumentNullException">compounds or an element is null.</exception>
        public Domain(
            string id,
            string name,
            IEnumerable<CompoundTask> compounds,
            ConstraintLibrary constraints = null,
            EffectLibrary effects = null)
        {
            Id = StableId.RequireDomainId(id);
            Name = StableId.RequireName(name, "domain", Id);
            var declared = Elements.ToArray(compounds ?? throw new ArgumentNullException(nameof(compounds)), nameof(compounds));

            var compoundList = new List<CompoundTask>();
            var primitiveList = new List<PrimitiveTask>();
            Discover(declared, compoundList, primitiveList);
            var methodList = new List<Method>();
            foreach (var compound in compoundList)
            {
                foreach (var method in compound.Methods)
                {
                    methodList.Add(method);
                    if (!_owners.ContainsKey(method))
                    {
                        _owners.Add(method, compound);
                    }
                }
            }

            var problems = new List<string>();
            Index(compoundList, _compoundsById, "compound", problems);
            Index(primitiveList, _primitivesById, "primitive", problems);
            foreach (var method in methodList)
            {
                if (_methodsById.ContainsKey(method.Id))
                {
                    problems.Add("Duplicate method ID '" + method.Id + "'");
                }
                else
                {
                    _methodsById.Add(method.Id, method);
                }
            }

            var constraintList = CollectConstraints(constraints, methodList, primitiveList, problems);
            var effectSetList = CollectEffectSets(effects, primitiveList, problems);
            if (problems.Count > 0)
            {
                throw new DomainDefinitionException(problems);
            }

            foreach (var compound in compoundList)
            {
                compound.Freeze();
            }

            Compounds = new ReadOnlyCollection<CompoundTask>(compoundList.ToArray());
            Primitives = new ReadOnlyCollection<PrimitiveTask>(primitiveList.ToArray());
            Methods = new ReadOnlyCollection<Method>(methodList.ToArray());
            Constraints = new ConstraintLibrary(constraintList);
            EffectSets = new EffectLibrary(effectSetList);
        }

        /// <summary>Stable ID of the domain (one segment).</summary>
        public string Id { get; }

        /// <summary>Display name.</summary>
        public string Name { get; }

        /// <summary>Every compound: declared ones first, then the ones reached through methods.</summary>
        public IReadOnlyList<CompoundTask> Compounds { get; }

        /// <summary>Every primitive reachable through methods, in discovery order.</summary>
        public IReadOnlyList<PrimitiveTask> Primitives { get; }

        /// <summary>Every method, compound by compound in Compounds order, in port order.</summary>
        public IReadOnlyList<Method> Methods { get; }

        /// <summary>Named constraints: the given library plus every constraint used.</summary>
        public ConstraintLibrary Constraints { get; }

        /// <summary>Named effect sets: the given library plus every set used.</summary>
        public EffectLibrary EffectSets { get; }

        /// <summary>Finds a compound by ID.</summary>
        /// <param name="id">The compound ID.</param>
        /// <param name="compound">The compound, or null.</param>
        /// <returns>Whether the domain has it.</returns>
        public bool TryGetCompound(string id, out CompoundTask compound)
        {
            return _compoundsById.TryGetValue(id ?? throw new ArgumentNullException(nameof(id)), out compound);
        }

        /// <summary>Gets a compound by ID.</summary>
        /// <param name="id">The compound ID.</param>
        /// <returns>The compound.</returns>
        /// <exception cref="KeyNotFoundException">Unknown ID.</exception>
        public CompoundTask GetCompound(string id)
        {
            return TryGetCompound(id, out var compound) ? compound : throw Missing("compound", id);
        }

        /// <summary>Finds a primitive by ID.</summary>
        /// <param name="id">The primitive ID.</param>
        /// <param name="primitive">The primitive, or null.</param>
        /// <returns>Whether the domain has it.</returns>
        public bool TryGetPrimitive(string id, out PrimitiveTask primitive)
        {
            return _primitivesById.TryGetValue(id ?? throw new ArgumentNullException(nameof(id)), out primitive);
        }

        /// <summary>Gets a primitive by ID.</summary>
        /// <param name="id">The primitive ID.</param>
        /// <returns>The primitive.</returns>
        /// <exception cref="KeyNotFoundException">Unknown ID.</exception>
        public PrimitiveTask GetPrimitive(string id)
        {
            return TryGetPrimitive(id, out var primitive) ? primitive : throw Missing("primitive", id);
        }

        /// <summary>Finds a method by ID.</summary>
        /// <param name="id">The method ID.</param>
        /// <param name="method">The method, or null.</param>
        /// <returns>Whether the domain has it.</returns>
        public bool TryGetMethod(string id, out Method method)
        {
            return _methodsById.TryGetValue(id ?? throw new ArgumentNullException(nameof(id)), out method);
        }

        /// <summary>Gets a method by ID.</summary>
        /// <param name="id">The method ID.</param>
        /// <returns>The method.</returns>
        /// <exception cref="KeyNotFoundException">Unknown ID.</exception>
        public Method GetMethod(string id)
        {
            return TryGetMethod(id, out var method) ? method : throw Missing("method", id);
        }

        /// <summary>Returns the compound whose methods include the given method.</summary>
        /// <param name="method">A method of this domain.</param>
        /// <returns>Its compound.</returns>
        /// <exception cref="ArgumentNullException">method is null.</exception>
        /// <exception cref="ArgumentException">The method is not part of this domain.</exception>
        public CompoundTask GetOwner(Method method)
        {
            if (method == null)
            {
                throw new ArgumentNullException(nameof(method));
            }

            if (!_owners.TryGetValue(method, out var owner))
            {
                throw new ArgumentException("Method '" + method.Id + "' is not part of domain '" + Id + "'", nameof(method));
            }

            return owner;
        }

        /// <summary>"Domain(id)".</summary>
        /// <returns>The text.</returns>
        public override string ToString()
        {
            return "Domain(" + Id + ")";
        }

        private static void Discover(
            IEnumerable<CompoundTask> declared, List<CompoundTask> compounds, List<PrimitiveTask> primitives)
        {
            var seenCompounds = new HashSet<CompoundTask>();
            var seenPrimitives = new HashSet<PrimitiveTask>();
            foreach (var compound in declared)
            {
                if (seenCompounds.Add(compound))
                {
                    compounds.Add(compound);
                }
            }

            for (var i = 0; i < compounds.Count; i++)
            {
                foreach (var method in compounds[i].Methods)
                {
                    foreach (var subtask in method.Subtasks)
                    {
                        if (subtask is CompoundTask compound && seenCompounds.Add(compound))
                        {
                            compounds.Add(compound);
                        }
                        else if (subtask is PrimitiveTask primitive && seenPrimitives.Add(primitive))
                        {
                            primitives.Add(primitive);
                        }
                    }
                }
            }
        }

        private static void Index<T>(List<T> tasks, Dictionary<string, T> byId, string kind, List<string> problems)
            where T : class, ITask
        {
            foreach (var task in tasks)
            {
                if (byId.ContainsKey(task.Id))
                {
                    problems.Add("Duplicate " + kind + " ID '" + task.Id + "'");
                }
                else
                {
                    byId.Add(task.Id, task);
                }
            }
        }

        private static List<Constraint> CollectConstraints(
            ConstraintLibrary library, List<Method> methods, List<PrimitiveTask> primitives, List<string> problems)
        {
            var collector = new NamedCollector<Constraint>(constraint => constraint.Name, "constraints");
            foreach (var constraint in (library ?? ConstraintLibrary.Empty).Constraints)
            {
                collector.Add(constraint, problems);
            }

            foreach (var method in methods)
            {
                collector.AddAll(method.Preconditions, problems);
                collector.AddAll(method.Invariants, problems);
            }

            foreach (var primitive in primitives)
            {
                collector.AddAll(primitive.Preconditions, problems);
            }

            return collector.Items;
        }

        private static List<EffectSet> CollectEffectSets(
            EffectLibrary library, List<PrimitiveTask> primitives, List<string> problems)
        {
            var collector = new NamedCollector<EffectSet>(effectSet => effectSet.Name, "effect sets");
            foreach (var effectSet in (library ?? EffectLibrary.Empty).EffectSets)
            {
                collector.Add(effectSet, problems);
            }

            foreach (var primitive in primitives)
            {
                collector.AddAll(primitive.Effects, problems);
            }

            return collector.Items;
        }

        private KeyNotFoundException Missing(string kind, string id)
        {
            return new KeyNotFoundException("Domain '" + Id + "' has no " + kind + " '" + id + "'");
        }

        private sealed class NamedCollector<T>
            where T : class
        {
            private readonly Func<T, string> _nameOf;
            private readonly string _plural;
            private readonly Dictionary<string, T> _byName = new Dictionary<string, T>(StringComparer.Ordinal);

            public NamedCollector(Func<T, string> nameOf, string plural)
            {
                _nameOf = nameOf;
                _plural = plural;
            }

            public List<T> Items { get; } = new List<T>();

            public void AddAll(IEnumerable<T> items, List<string> problems)
            {
                foreach (var item in items)
                {
                    Add(item, problems);
                }
            }

            public void Add(T item, List<string> problems)
            {
                var name = _nameOf(item);
                if (_byName.TryGetValue(name, out var existing))
                {
                    if (!ReferenceEquals(existing, item) && !existing.Equals(item))
                    {
                        problems.Add("Two different " + _plural + " named '" + name + "'");
                    }

                    return;
                }

                _byName.Add(name, item);
                Items.Add(item);
            }
        }
    }
}
