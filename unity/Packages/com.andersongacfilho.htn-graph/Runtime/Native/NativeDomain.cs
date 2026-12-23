namespace HtnGraph.Native
{
    using System;
    using System.Collections.Generic;
    using System.Runtime.CompilerServices;
    using System.Text;
    using HtnGraph.Conditions;
    using HtnGraph.Domain;
    using HtnGraph.Effects;
    using HtnGraph.World;

    /// <summary>
    /// A domain of the native core. It starts as a builder: keys, String literals, constraint and
    /// effect set libraries, and (through <see cref="NativeDomainBuilder"/>) compounds, methods and
    /// primitives. <see cref="Build"/> builds it once; reading its libraries or tasks, or creating a
    /// state or planner, builds it first. Built, it is immutable and may be shared by any number of
    /// states and planners. Owns native memory: dispose it after every state and planner made from it.
    /// </summary>
    public sealed class NativeDomain : IDisposable
    {
        private const string DefaultName = "Domain";
        private const int LogicLambda = 0;
        private const int LogicClass = 1;
        private const int TaskCompound = 1;

        private readonly List<string> _keys = new List<string>();
        private readonly Dictionary<string, int> _keyIds = new Dictionary<string, int>(StringComparer.Ordinal);
        private readonly List<string> _strings = new List<string>();
        private readonly FreeLogicHandles _freeLogic = new FreeLogicHandles();
        private readonly List<FreeLogicHandles> _includedLogic = new List<FreeLogicHandles>();
        private readonly Dictionary<object, IntPtr> _checks = new Dictionary<object, IntPtr>();
        private readonly Dictionary<object, IntPtr> _applies = new Dictionary<object, IntPtr>();
        private readonly Dictionary<Constraint, int> _constraintObjects = new Dictionary<Constraint, int>(ReferenceComparer<Constraint>.Instance);
        private readonly Dictionary<EffectSet, int> _effectSetObjects = new Dictionary<EffectSet, int>(ReferenceComparer<EffectSet>.Instance);
        private IntPtr _builder;
        private bool _buildCalled;
        private string[] _compoundIds;
        private string[] _primitiveIds;
        private string[] _methodIds;
        private int _dependents;
        private bool _disposed;

        /// <summary>Creates an empty domain named "Domain" (ID <c>domain</c>), to fill with keys, literals and libraries.</summary>
        /// <exception cref="OutOfMemoryException">The native side could not allocate it.</exception>
        public NativeDomain()
            : this(DefaultName, null)
        {
        }

        /// <summary>Starts a domain (the equivalent of <c>new DomainBuilder(name, id)</c>).</summary>
        /// <param name="name">Display name.</param>
        /// <param name="id">Stable domain ID, or null to derive it from the name.</param>
        /// <exception cref="ArgumentNullException">name is null.</exception>
        /// <exception cref="ArgumentException">name is blank.</exception>
        internal NativeDomain(string name, string id)
        {
            if (name == null)
            {
                throw new ArgumentNullException(nameof(name));
            }

            if (string.IsNullOrWhiteSpace(name))
            {
                throw new ArgumentException("Name must not be blank", nameof(name));
            }

            _builder = HtnNative.BuilderCreate(NativeValues.Utf8(name), id == null ? null : NativeValues.Utf8(id));
            if (_builder == IntPtr.Zero)
            {
                throw new OutOfMemoryException("The native HTN core is out of memory.");
            }
        }

        /// <summary>Number of interned keys.</summary>
        public int KeyCount => _keys.Count;

        /// <summary>Whether the domain is built (immutable, readable, shareable).</summary>
        public bool IsBuilt => Handle != IntPtr.Zero;

        /// <summary>Stable ID of the domain; builds it.</summary>
        public string Id => Text((IntPtr d, byte[] b, int c, out int l) => HtnNative.DomainIdUtf8(d, b, c, out l));

        /// <summary>Display name of the domain; builds it.</summary>
        public string Name => Text((IntPtr d, byte[] b, int c, out int l) => HtnNative.DomainNameUtf8(d, b, c, out l));

        /// <summary>Number of constraints in the domain's library; builds it.</summary>
        public int ConstraintCount => HtnNative.DomainConstraintCount(Built());

        /// <summary>Number of effect sets in the domain's library; builds it.</summary>
        public int EffectSetCount => HtnNative.DomainEffectSetCount(Built());

        /// <summary>Number of compounds: the declared ones, then the included ones; builds the domain.</summary>
        public int CompoundCount => HtnNative.DomainCompoundCount(Built());

        /// <summary>Number of primitives, in discovery order; builds the domain.</summary>
        public int PrimitiveCount => HtnNative.DomainPrimitiveCount(Built());

        /// <summary>Number of methods, compound by compound in port order; builds the domain.</summary>
        public int MethodCount => HtnNative.DomainMethodCount(Built());

        internal IntPtr Handle { get; private set; }

        /// <summary>The native builder, for raw ABI calls while the domain is not built.</summary>
        internal IntPtr BuilderHandle => Building();

        private delegate int DomainText(IntPtr domain, byte[] buffer, int capacity, out int length);

        private delegate int IndexedText(IntPtr domain, int index, byte[] buffer, int capacity, out int length);

        /// <summary>
        /// Interns a world state key and returns its id; the same name gives the same id, also after
        /// the domain was built (a new name then throws).
        /// </summary>
        /// <param name="name">Key name.</param>
        /// <returns>The key id.</returns>
        public int InternKey(string name)
        {
            if (name != null && _keyIds.TryGetValue(name, out var known))
            {
                Live();
                return known;
            }

            var status = HtnNative.BuilderInternKey(Building(), NativeValues.Utf8(name), out var key);
            ThrowIfFailed(status);
            if (key == _keys.Count)
            {
                _keys.Add(name);
                _keyIds.Add(name, key);
            }

            return key;
        }

        /// <summary>Looks a world state key up by name, without interning it.</summary>
        /// <param name="name">Key name.</param>
        /// <param name="key">The key id when found.</param>
        /// <returns>Whether the domain knows the key.</returns>
        public bool TryGetKey(string name, out int key)
        {
            if (name == null)
            {
                throw new ArgumentNullException(nameof(name));
            }

            return _keyIds.TryGetValue(name, out key);
        }

        /// <summary>
        /// Interns a String literal and returns its id (0 to N-1 in interning order); the same text
        /// gives the same id. String values passed to the Add methods are interned this way.
        /// </summary>
        /// <param name="text">The literal.</param>
        /// <returns>The string id.</returns>
        public int InternString(string text)
        {
            var status = HtnNative.BuilderInternString(Building(), NativeValues.Utf8(text), out var id);
            ThrowIfFailed(status);
            if (id == _strings.Count)
            {
                _strings.Add(text);
            }

            return id;
        }

        /// <summary>
        /// Adds a data constraint to the library (the equivalent of a <c>Constraint.Named</c> in a
        /// <c>ConstraintLibrary</c> given to <c>DomainBuilder.AddConstraints</c>): the native core checks
        /// the conditions in order (the first faulty call wins), then the name (trimmed, not blank), then
        /// that no registered constraint has it. Nothing is added on failure.
        /// </summary>
        /// <param name="name">Free-text name.</param>
        /// <param name="define">Called once with a new builder.</param>
        /// <returns>The constraint id, final in the built domain.</returns>
        /// <exception cref="ArgumentNullException">define is null.</exception>
        /// <exception cref="WorldValueException">An ordering operator gets a non-numeric expected value.</exception>
        /// <exception cref="ArgumentOutOfRangeException">An operator is not defined.</exception>
        /// <exception cref="ArgumentException">The name is blank or already in the library.</exception>
        public int AddConstraint(string name, Action<NativeConditionListBuilder> define)
        {
            var conditions = Conditions(define);
            ThrowIfFailed(HtnNative.BuilderAddConstraint(Building(), NameBytes(name), conditions, conditions.Length, out var id));
            return id;
        }

        /// <summary>
        /// Adds a free-logic constraint from a function (the equivalent of <c>Constraint.Custom</c>,
        /// form 5), capturing where it was written. An exception it throws during an evaluation or a
        /// plan call is rethrown, unchanged, when the native call returns.
        /// </summary>
        /// <param name="name">Free-text name.</param>
        /// <param name="check">Reads the state it receives and tells whether the constraint holds; must not write.</param>
        /// <param name="sourceFile">Filled by the compiler with the caller's file.</param>
        /// <param name="sourceLine">Filled by the compiler with the caller's line.</param>
        /// <returns>The constraint id.</returns>
        /// <exception cref="ArgumentNullException">check is null.</exception>
        public int AddCustomConstraint(
            string name, Func<NativeStateView, bool> check, [CallerFilePath] string sourceFile = "", [CallerLineNumber] int sourceLine = 0)
        {
            if (check == null)
            {
                throw new ArgumentNullException(nameof(check));
            }

            return AddCheck(check, check, name, LogicLambda, sourceFile ?? string.Empty, sourceLine, false);
        }

        /// <summary>
        /// Adds a free-logic constraint written as a class (the equivalent of <c>Constraint.FromClass</c>,
        /// form 6); its name is <c>logic.Name</c>, read once.
        /// </summary>
        /// <param name="logic">The instance.</param>
        /// <returns>The constraint id.</returns>
        /// <exception cref="ArgumentNullException">logic is null.</exception>
        public int AddConstraintClass(NativeConstraintBase logic)
        {
            if (logic == null)
            {
                throw new ArgumentNullException(nameof(logic));
            }

            return AddCheck(logic, logic.IsSatisfied, logic.Name, LogicClass, logic.GetType().FullName, 0, false);
        }

        /// <summary>
        /// Adds a data effect set to the library (the equivalent of <c>EffectSet.Named</c> in an
        /// <c>EffectLibrary</c>): the native core checks the effects in order (the first faulty call
        /// wins), then the name, then the type, then that no registered effect set has the name.
        /// </summary>
        /// <param name="name">Free-text name.</param>
        /// <param name="type">When the set applies.</param>
        /// <param name="define">Called once with a new builder.</param>
        /// <returns>The effect set id, final in the built domain.</returns>
        /// <exception cref="ArgumentNullException">define is null.</exception>
        public int AddEffectSet(string name, EffectType type, Action<NativeEffectListBuilder> define)
        {
            var effects = Effects(define);
            ThrowIfFailed(HtnNative.BuilderAddEffectSet(Building(), NameBytes(name), (int)type, effects, effects.Length, out var id));
            return id;
        }

        /// <summary>
        /// Adds a free-logic effect set from a function (the equivalent of <c>EffectSet.Custom</c>,
        /// form 5), capturing where it was written. Its writes go through the state's only write path,
        /// so a trial undoes them; an exception it throws is rethrown when the native call returns.
        /// </summary>
        /// <param name="name">Free-text name.</param>
        /// <param name="type">When the set applies.</param>
        /// <param name="apply">Changes the state through the writer; must not open or close trials.</param>
        /// <param name="sourceFile">Filled by the compiler with the caller's file.</param>
        /// <param name="sourceLine">Filled by the compiler with the caller's line.</param>
        /// <returns>The effect set id.</returns>
        /// <exception cref="ArgumentNullException">apply is null.</exception>
        public int AddCustomEffectSet(
            string name, EffectType type, Action<NativeStateWriter> apply, [CallerFilePath] string sourceFile = "", [CallerLineNumber] int sourceLine = 0)
        {
            if (apply == null)
            {
                throw new ArgumentNullException(nameof(apply));
            }

            return AddApply(apply, apply, name, type, LogicLambda, sourceFile ?? string.Empty, sourceLine, false);
        }

        /// <summary>
        /// Adds a free-logic effect set written as a class (the equivalent of <c>EffectSet.FromClass</c>,
        /// form 6); its name and type are read once.
        /// </summary>
        /// <param name="logic">The instance.</param>
        /// <returns>The effect set id.</returns>
        /// <exception cref="ArgumentNullException">logic is null.</exception>
        public int AddEffectSetClass(NativeEffectBase logic)
        {
            if (logic == null)
            {
                throw new ArgumentNullException(nameof(logic));
            }

            var name = logic.Name;
            var type = logic.Type;
            return AddApply(logic, logic.Apply, name, type, LogicClass, logic.GetType().FullName, 0, false);
        }

        /// <summary>
        /// Builds the domain once (the equivalent of <c>DomainBuilder.Build</c>): every problem of the
        /// builder, or of the domain, is reported at once.
        /// </summary>
        /// <exception cref="DomainDefinitionException">The definition has problems, all listed.</exception>
        /// <exception cref="InvalidOperationException">Build was already called.</exception>
        public void Build()
        {
            var builder = Building();
            _buildCalled = true;
            var status = HtnNative.BuilderBuild(builder, out var domain);
            if (status == (int)HtnNativeStatus.Definition)
            {
                var problems = new string[HtnNative.BuilderProblemCount(builder)];
                for (var i = 0; i < problems.Length; i++)
                {
                    var index = i;
                    problems[i] = NativeValues.ReadText((byte[] buffer, int capacity, out int length)
                        => HtnNative.BuilderProblemUtf8(builder, index, buffer, capacity, out length));
                }

                throw new DomainDefinitionException(problems);
            }

            ThrowIfFailed(status);
            Handle = domain;
            ReadSymbols();
        }

        /// <summary>Finds a constraint by name (ordinal).</summary>
        /// <param name="name">The name.</param>
        /// <param name="constraint">The constraint id, or -1.</param>
        /// <returns>Whether the library has it.</returns>
        public bool TryGetConstraint(string name, out int constraint)
        {
            if (HtnNative.DomainFindConstraint(Built(), NativeValues.Utf8(name), out constraint) == 1)
            {
                return true;
            }

            constraint = -1;
            return false;
        }

        /// <summary>Gets a constraint by name (ordinal).</summary>
        /// <param name="name">The name.</param>
        /// <returns>The constraint id.</returns>
        /// <exception cref="KeyNotFoundException">No constraint has this name.</exception>
        public int GetConstraint(string name)
        {
            var handle = Built();
            var bytes = NativeValues.Utf8(name);
            var id = -1;
            var message = NativeValues.ReadMessage((byte[] buffer, int capacity, out int length)
                => HtnNative.DomainGetConstraint(handle, bytes, out id, buffer, capacity, out length));
            return message == null ? id : throw new KeyNotFoundException(message);
        }

        /// <summary>Finds an effect set by name (ordinal).</summary>
        /// <param name="name">The name.</param>
        /// <param name="effectSet">The effect set id, or -1.</param>
        /// <returns>Whether the library has it.</returns>
        public bool TryGetEffectSet(string name, out int effectSet)
        {
            if (HtnNative.DomainFindEffectSet(Built(), NativeValues.Utf8(name), out effectSet) == 1)
            {
                return true;
            }

            effectSet = -1;
            return false;
        }

        /// <summary>Gets an effect set by name (ordinal).</summary>
        /// <param name="name">The name.</param>
        /// <returns>The effect set id.</returns>
        /// <exception cref="KeyNotFoundException">No effect set has this name.</exception>
        public int GetEffectSet(string name)
        {
            var handle = Built();
            var bytes = NativeValues.Utf8(name);
            var id = -1;
            var message = NativeValues.ReadMessage((byte[] buffer, int capacity, out int length)
                => HtnNative.DomainGetEffectSet(handle, bytes, out id, buffer, capacity, out length));
            return message == null ? id : throw new KeyNotFoundException(message);
        }

        /// <summary>Reads a constraint of the library: name, free logic and origin, conditions.</summary>
        /// <param name="constraint">Constraint id.</param>
        /// <returns>The constraint.</returns>
        public NativeConstraint ConstraintAt(int constraint)
        {
            var handle = Built();
            ThrowIfQueryFailed(HtnNative.ConstraintInfo(handle, constraint, out var info));
            var name = NativeValues.ReadText((byte[] buffer, int capacity, out int length)
                => HtnNative.ConstraintNameUtf8(handle, constraint, buffer, capacity, out length));
            var conditions = new Condition[info.Count];
            for (var i = 0; i < conditions.Length; i++)
            {
                ThrowIfQueryFailed(HtnNative.ConstraintCondition(handle, constraint, i, out var condition));
                conditions[i] = new Condition(_keys[condition.Key], (ConditionOperator)condition.Operator, FromLiteral(condition.Expected));
            }

            var origin = info.Opaque == 1
                ? NativeValues.ReadText((byte[] buffer, int capacity, out int length)
                    => HtnNative.ConstraintOriginUtf8(handle, constraint, buffer, capacity, out length))
                : null;
            return new NativeConstraint(this, constraint, name, info.Opaque == 1, origin, conditions);
        }

        /// <summary>Reads an effect set of the library: name, type, free logic and origin, effects.</summary>
        /// <param name="effectSet">Effect set id.</param>
        /// <returns>The effect set.</returns>
        public NativeEffectSet EffectSetAt(int effectSet)
        {
            var handle = Built();
            ThrowIfQueryFailed(HtnNative.EffectSetInfo(handle, effectSet, out var info));
            var name = NativeValues.ReadText((byte[] buffer, int capacity, out int length)
                => HtnNative.EffectSetNameUtf8(handle, effectSet, buffer, capacity, out length));
            var effects = new Effect[info.Count];
            for (var i = 0; i < effects.Length; i++)
            {
                ThrowIfQueryFailed(HtnNative.EffectSetEffect(handle, effectSet, i, out var effect));
                effects[i] = new Effect(
                    _keys[effect.Key],
                    (EffectOperator)effect.Operator,
                    FromLiteral(effect.Operand),
                    effect.HasDefault == 1 ? FromLiteral(effect.Default) : (WorldValue?)null);
            }

            var origin = info.Opaque == 1
                ? NativeValues.ReadText((byte[] buffer, int capacity, out int length)
                    => HtnNative.EffectSetOriginUtf8(handle, effectSet, buffer, capacity, out length))
                : null;
            return new NativeEffectSet(this, effectSet, name, (EffectType)info.Type, info.Opaque == 1, origin, effects);
        }

        /// <summary>Reads a compound: ID, name, Behavior tag and methods in port order.</summary>
        /// <param name="compound">Compound index.</param>
        /// <returns>The compound.</returns>
        public NativeCompound CompoundAt(int compound)
        {
            var handle = Built();
            ThrowIfQueryFailed(HtnNative.CompoundInfo(handle, compound, out var info));
            var methods = new int[info.MethodCount];
            for (var i = 0; i < methods.Length; i++)
            {
                ThrowIfQueryFailed(HtnNative.CompoundMethod(handle, compound, i, out methods[i]));
            }

            var name = NativeValues.ReadText((byte[] buffer, int capacity, out int length)
                => HtnNative.CompoundNameUtf8(handle, compound, buffer, capacity, out length));
            return new NativeCompound(compound, CompoundId(compound), name, info.IsBehavior == 1, methods);
        }

        /// <summary>Reads a method: ID, name, compound, preconditions, invariants and subtasks in port order.</summary>
        /// <param name="method">Method index.</param>
        /// <returns>The method.</returns>
        public NativeMethod MethodAt(int method)
        {
            var handle = Built();
            ThrowIfQueryFailed(HtnNative.MethodInfo(handle, method, out var info));
            var preconditions = new int[info.PreconditionCount];
            for (var i = 0; i < preconditions.Length; i++)
            {
                ThrowIfQueryFailed(HtnNative.MethodPrecondition(handle, method, i, out preconditions[i]));
            }

            var invariants = new int[info.InvariantCount];
            for (var i = 0; i < invariants.Length; i++)
            {
                ThrowIfQueryFailed(HtnNative.MethodInvariant(handle, method, i, out invariants[i]));
            }

            var subtasks = new NativeTaskRef[info.SubtaskCount];
            for (var i = 0; i < subtasks.Length; i++)
            {
                ThrowIfQueryFailed(HtnNative.MethodSubtask(handle, method, i, out var task));
                subtasks[i] = task.Kind == TaskCompound ? NativeTaskRef.Compound(task.Index) : NativeTaskRef.Primitive(task.Index);
            }

            var name = NativeValues.ReadText((byte[] buffer, int capacity, out int length)
                => HtnNative.MethodNameUtf8(handle, method, buffer, capacity, out length));
            return new NativeMethod(method, MethodId(method), name, info.Compound, preconditions, invariants, subtasks);
        }

        /// <summary>Reads a primitive: ID, name, action ID, preconditions and effect sets.</summary>
        /// <param name="primitive">Primitive index.</param>
        /// <returns>The primitive.</returns>
        public NativePrimitive PrimitiveAt(int primitive)
        {
            var handle = Built();
            ThrowIfQueryFailed(HtnNative.PrimitiveInfo(handle, primitive, out var info));
            var preconditions = new int[info.PreconditionCount];
            for (var i = 0; i < preconditions.Length; i++)
            {
                ThrowIfQueryFailed(HtnNative.PrimitivePrecondition(handle, primitive, i, out preconditions[i]));
            }

            var effectSets = new int[info.EffectSetCount];
            for (var i = 0; i < effectSets.Length; i++)
            {
                ThrowIfQueryFailed(HtnNative.PrimitiveEffectSet(handle, primitive, i, out effectSets[i]));
            }

            var name = NativeValues.ReadText((byte[] buffer, int capacity, out int length)
                => HtnNative.PrimitiveNameUtf8(handle, primitive, buffer, capacity, out length));
            var action = info.HasAction == 1
                ? NativeValues.ReadText((byte[] buffer, int capacity, out int length)
                    => HtnNative.PrimitiveActionIdUtf8(handle, primitive, buffer, capacity, out length))
                : null;
            return new NativePrimitive(primitive, PrimitiveId(primitive), name, action, preconditions, effectSets);
        }

        /// <summary>Finds a compound by ID (ordinal).</summary>
        /// <param name="id">The ID.</param>
        /// <param name="compound">The compound index, or -1.</param>
        /// <returns>Whether the domain has it.</returns>
        public bool TryGetCompound(string id, out int compound)
        {
            return Found(HtnNative.DomainFindCompound(Built(), NativeValues.Utf8(id), out compound), ref compound);
        }

        /// <summary>Finds a primitive by ID (ordinal).</summary>
        /// <param name="id">The ID.</param>
        /// <param name="primitive">The primitive index, or -1.</param>
        /// <returns>Whether the domain has it.</returns>
        public bool TryGetPrimitive(string id, out int primitive)
        {
            return Found(HtnNative.DomainFindPrimitive(Built(), NativeValues.Utf8(id), out primitive), ref primitive);
        }

        /// <summary>Finds a method by ID (ordinal).</summary>
        /// <param name="id">The ID.</param>
        /// <param name="method">The method index, or -1.</param>
        /// <returns>Whether the domain has it.</returns>
        public bool TryGetMethod(string id, out int method)
        {
            return Found(HtnNative.DomainFindMethod(Built(), NativeValues.Utf8(id), out method), ref method);
        }

        /// <summary>
        /// Validates the domain with the built-in rules of the C# core's <c>DomainValidator</c>, in the
        /// native core; the report is the C# core's.
        /// </summary>
        /// <param name="registeredActionIds">The registered action IDs (the action catalog), or null to skip the action-registration rule.</param>
        /// <returns>The report, ordered by severity.</returns>
        public ValidationReport Validate(IEnumerable<string> registeredActionIds = null)
        {
            var handle = Built();
            byte[] catalog = null;
            var count = 0;
            if (registeredActionIds != null)
            {
                var bytes = new List<byte>();
                foreach (var id in registeredActionIds)
                {
                    bytes.AddRange(Encoding.UTF8.GetBytes(id ?? throw new ArgumentNullException(nameof(registeredActionIds), "An action ID is null")));
                    bytes.Add(0);
                    count++;
                }

                catalog = bytes.ToArray();
            }

            ThrowIfQueryFailed(HtnNative.DomainValidate(handle, catalog, count, out var report));
            try
            {
                var issues = new List<ValidationIssue>();
                for (var i = 0; i < HtnNative.ReportCount(report); i++)
                {
                    var index = i;
                    HtnNative.ReportIssue(report, index, out var issue);
                    issues.Add(new ValidationIssue(
                        (ValidationSeverity)issue.Severity,
                        NativeValues.ReadText((byte[] b, int c, out int l) => HtnNative.ReportCodeUtf8(report, index, b, c, out l)),
                        (ValidationElementKind)issue.ElementKind,
                        NativeValues.ReadText((byte[] b, int c, out int l) => HtnNative.ReportElementIdUtf8(report, index, b, c, out l)),
                        NativeValues.ReadText((byte[] b, int c, out int l) => HtnNative.ReportMessageUtf8(report, index, b, c, out l))));
                }

                return new ValidationReport(issues);
            }
            finally
            {
                HtnNative.ReportDestroy(report);
            }
        }

        /// <summary>Name of a key id.</summary>
        /// <param name="key">Key id.</param>
        /// <returns>The interned name.</returns>
        public string KeyName(int key)
        {
            return _keys[key];
        }

        /// <summary>Stable ID of a compound; builds the domain.</summary>
        /// <param name="compound">Compound index.</param>
        /// <returns>The compound's ID.</returns>
        public string CompoundId(int compound)
        {
            return Ids(ref _compoundIds, HtnNative.DomainCompoundCount, HtnNative.CompoundIdUtf8)[compound];
        }

        /// <summary>Stable ID of a primitive (the ids a planner returns); builds the domain.</summary>
        /// <param name="primitive">Primitive index.</param>
        /// <returns>The primitive's ID.</returns>
        public string PrimitiveId(int primitive)
        {
            return Ids(ref _primitiveIds, HtnNative.DomainPrimitiveCount, HtnNative.PrimitiveIdUtf8)[primitive];
        }

        /// <summary>Stable ID of a method; builds the domain.</summary>
        /// <param name="method">Method index.</param>
        /// <returns>The method's ID.</returns>
        public string MethodId(int method)
        {
            return Ids(ref _methodIds, HtnNative.DomainMethodCount, HtnNative.MethodIdUtf8)[method];
        }

        /// <summary>Destroys the native domain (or builder) and releases its free-logic registrations.</summary>
        /// <exception cref="InvalidOperationException">A state or planner made from it is still alive.</exception>
        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            if (_dependents > 0)
            {
                throw new InvalidOperationException("Dispose every NativeWorldState and NativePlanner of the domain first.");
            }

            _disposed = true;
            if (Handle != IntPtr.Zero)
            {
                HtnNative.DomainDestroy(Handle);
                Handle = IntPtr.Zero;
            }

            HtnNative.BuilderDestroy(_builder);
            _builder = IntPtr.Zero;
            _freeLogic.Release();
            foreach (var included in _includedLogic)
            {
                included.Release();
            }

            _includedLogic.Clear();
        }

        internal IntPtr Retain()
        {
            var handle = Built();
            _dependents++;
            return handle;
        }

        internal void Release()
        {
            _dependents--;
        }

        internal string ConditionText(int constraint, int index)
        {
            var handle = Built();
            return NativeValues.ReadText((byte[] buffer, int capacity, out int length)
                => HtnNative.ConstraintConditionTextUtf8(handle, constraint, index, buffer, capacity, out length));
        }

        internal string EffectText(int effectSet, int index)
        {
            var handle = Built();
            return NativeValues.ReadText((byte[] buffer, int capacity, out int length)
                => HtnNative.EffectSetEffectTextUtf8(handle, effectSet, index, buffer, capacity, out length));
        }

        /// <summary>A value for a condition or effect: a String becomes a literal of the domain.</summary>
        internal HtnNativeValue ToNativeLiteral(WorldValue value)
        {
            return NativeValues.ToNative(value, value.Kind == WorldValueKind.String ? InternString(value.AsString()) : -1);
        }

        internal Exception LastError(int status)
        {
            var builder = _builder;
            HtnNative.BuilderLastError(builder, out var error);
            var message = NativeValues.ReadText((byte[] buffer, int capacity, out int length)
                => HtnNative.BuilderLastErrorMessage(builder, buffer, capacity, out length));
            return NativeErrors.ForStatus(status, error, message, IsBuilt ? this : null, null);
        }

        /// <summary>Fails as the C# builder does once built (EnsureNotBuilt).</summary>
        internal void EnsureNotBuilt()
        {
            Live();
            if (_buildCalled)
            {
                throw new InvalidOperationException(NativeErrors.FrozenMessage);
            }
        }

        /// <summary>The native object of a C# core data constraint, created once per object.</summary>
        internal int ConstraintObject(Constraint constraint)
        {
            if (constraint == null)
            {
                throw new ArgumentNullException(nameof(constraint));
            }

            EnsureNotBuilt();
            if (_constraintObjects.TryGetValue(constraint, out var known))
            {
                return known;
            }

            if (constraint.IsOpaque)
            {
                throw new NotSupportedException("Constraint '" + constraint.Name
                    + "' is C# free logic; use NativeConstraintBase or AddCustomConstraint for the native core.");
            }

            var conditions = Conditions(c =>
            {
                foreach (var condition in constraint.Conditions)
                {
                    c.AddCondition(condition);
                }
            });
            ThrowIfFailed(HtnNative.BuilderNewConstraint(_builder, NameBytes(constraint.Name), conditions, conditions.Length, out var created));
            _constraintObjects.Add(constraint, created);
            return created;
        }

        /// <summary>The native object of a C# core data effect set, created once per object.</summary>
        internal int EffectSetObject(EffectSet effectSet)
        {
            if (effectSet == null)
            {
                throw new ArgumentNullException(nameof(effectSet));
            }

            EnsureNotBuilt();
            if (_effectSetObjects.TryGetValue(effectSet, out var known))
            {
                return known;
            }

            if (effectSet.IsOpaque)
            {
                throw new NotSupportedException("Effect set '" + effectSet.Name
                    + "' is C# free logic; use NativeEffectBase or AddCustomEffectSet for the native core.");
            }

            var effects = Effects(e =>
            {
                foreach (var effect in effectSet.Effects)
                {
                    e.AddEffect(effect);
                }
            });
            ThrowIfFailed(HtnNative.BuilderNewEffectSet(_builder, NameBytes(effectSet.Name), (int)effectSet.Type, effects, effects.Length, out var created));
            _effectSetObjects.Add(effectSet, created);
            return created;
        }

        /// <summary>A new data constraint object (the equivalent of <c>Constraint.Named</c>).</summary>
        internal int NewConstraint(string name, Action<NativeConditionListBuilder> define)
        {
            var conditions = Conditions(define);
            ThrowIfFailed(HtnNative.BuilderNewConstraint(Building(), NameBytes(name), conditions, conditions.Length, out var created));
            return created;
        }

        /// <summary>A new data effect set object (the equivalent of <c>EffectSet.Named</c>).</summary>
        internal int NewEffectSet(string name, EffectType type, Action<NativeEffectListBuilder> define)
        {
            var effects = Effects(define);
            ThrowIfFailed(HtnNative.BuilderNewEffectSet(Building(), NameBytes(name), (int)type, effects, effects.Length, out var created));
            return created;
        }

        /// <summary>A new free-logic constraint object of a class (the equivalent of <c>Constraint.FromClass</c>).</summary>
        internal int NewConstraintClass(NativeConstraintBase logic)
        {
            if (logic == null)
            {
                throw new ArgumentNullException(nameof(logic));
            }

            return AddCheck(logic, logic.IsSatisfied, logic.Name, LogicClass, logic.GetType().FullName, 0, true);
        }

        /// <summary>A new free-logic constraint object of a function (the equivalent of <c>Constraint.Custom</c>).</summary>
        internal int NewCustomConstraint(string name, Func<NativeStateView, bool> check, string sourceFile, int sourceLine)
        {
            if (check == null)
            {
                throw new ArgumentNullException(nameof(check));
            }

            return AddCheck(check, check, name, LogicLambda, sourceFile ?? string.Empty, sourceLine, true);
        }

        /// <summary>A new free-logic effect set object of a class (the equivalent of <c>EffectSet.FromClass</c>).</summary>
        internal int NewEffectSetClass(NativeEffectBase logic)
        {
            if (logic == null)
            {
                throw new ArgumentNullException(nameof(logic));
            }

            var name = logic.Name;
            var type = logic.Type;
            return AddApply(logic, logic.Apply, name, type, LogicClass, logic.GetType().FullName, 0, true);
        }

        /// <summary>A new free-logic effect set object of a function (the equivalent of <c>EffectSet.Custom</c>).</summary>
        internal int NewCustomEffectSet(string name, EffectType type, Action<NativeStateWriter> apply, string sourceFile, int sourceLine)
        {
            if (apply == null)
            {
                throw new ArgumentNullException(nameof(apply));
            }

            return AddApply(apply, apply, name, type, LogicLambda, sourceFile ?? string.Empty, sourceLine, true);
        }

        /// <summary>Registers a constraint object for references by name (the equivalent of <c>AddConstraint</c>).</summary>
        internal int RegisterConstraint(int constraintObject)
        {
            ThrowIfFailed(HtnNative.BuilderRegisterConstraint(Building(), constraintObject, out var id));
            return id;
        }

        /// <summary>Registers an effect set object (the equivalent of <c>AddEffectSet</c>).</summary>
        internal int RegisterEffectSet(int effectSetObject)
        {
            ThrowIfFailed(HtnNative.BuilderRegisterEffectSet(Building(), effectSetObject, out var id));
            return id;
        }

        /// <summary>Includes a built domain under qualified IDs and names; its free logic is shared.</summary>
        internal void Include(NativeDomain other)
        {
            if (other == null)
            {
                throw new ArgumentNullException(nameof(other));
            }

            EnsureNotBuilt();
            var handle = other.Built();
            ThrowIfFailed(HtnNative.BuilderInclude(_builder, handle));
            _includedLogic.Add(other._freeLogic.Retain());
            foreach (var included in other._includedLogic)
            {
                _includedLogic.Add(included.Retain());
            }
        }

        internal int DeclareCompound(string name, string id)
        {
            ThrowIfFailed(HtnNative.BuilderCompound(Building(), Required(name, nameof(name)), Optional(id), out var compound));
            return compound;
        }

        internal void SetBehavior(int compound)
        {
            ThrowIfFailed(HtnNative.BuilderBehavior(Building(), compound));
        }

        internal int DeclareMethod(int compound, string name, string id)
        {
            ThrowIfFailed(HtnNative.BuilderMethod(Building(), compound, Required(name, nameof(name)), Optional(id), out var method));
            return method;
        }

        internal void MethodCondition(int method, int constraintObject, bool invariant)
        {
            ThrowIfFailed(invariant
                ? HtnNative.BuilderInvariant(Building(), method, constraintObject)
                : HtnNative.BuilderCondition(Building(), method, constraintObject));
        }

        internal void MethodConditionNamed(int method, string constraintName, bool invariant)
        {
            var handle = Building();
            var name = Required(constraintName, nameof(constraintName));
            ThrowIfFailed(invariant
                ? HtnNative.BuilderInvariantNamed(handle, method, name)
                : HtnNative.BuilderConditionNamed(handle, method, name));
        }

        internal int DeclareAction(int method, string name, string id)
        {
            ThrowIfFailed(HtnNative.BuilderAction(Building(), method, Required(name, nameof(name)), Optional(id), out var primitive));
            return primitive;
        }

        internal void UsePrimitive(int method, string nameOrId)
        {
            ThrowIfFailed(HtnNative.BuilderUsePrimitive(Building(), method, Required(nameOrId, nameof(nameOrId))));
        }

        internal void Call(int method, string compoundNameOrId)
        {
            ThrowIfFailed(HtnNative.BuilderCall(Building(), method, Required(compoundNameOrId, nameof(compoundNameOrId))));
        }

        internal void Do(int primitive, string actionId)
        {
            ThrowIfFailed(HtnNative.BuilderDo(Building(), primitive, Required(actionId, nameof(actionId))));
        }

        internal void PrimitiveCondition(int primitive, int constraintObject)
        {
            ThrowIfFailed(HtnNative.BuilderPrimitiveCondition(Building(), primitive, constraintObject));
        }

        internal void PrimitiveConditionNamed(int primitive, string constraintName)
        {
            ThrowIfFailed(HtnNative.BuilderPrimitiveConditionNamed(Building(), primitive, Required(constraintName, nameof(constraintName))));
        }

        internal void PrimitiveEffect(int primitive, int effectSetObject)
        {
            ThrowIfFailed(HtnNative.BuilderEffect(Building(), primitive, effectSetObject));
        }

        internal void PrimitiveEffectNamed(int primitive, string effectSetName)
        {
            ThrowIfFailed(HtnNative.BuilderEffectNamed(Building(), primitive, Required(effectSetName, nameof(effectSetName))));
        }

        private static byte[] NameBytes(string name)
        {
            // A null name is blank, as string.IsNullOrWhiteSpace sees it in the C# core.
            return NativeValues.Utf8(name ?? string.Empty);
        }

        private static byte[] Required(string text, string parameterName)
        {
            return NativeValues.Utf8(text ?? throw new ArgumentNullException(parameterName));
        }

        private static byte[] Optional(string id)
        {
            return id == null ? null : NativeValues.Utf8(id);
        }

        private static bool Found(int status, ref int index)
        {
            if (status == 1)
            {
                return true;
            }

            index = -1;
            return false;
        }

        private HtnNativeCondition[] Conditions(Action<NativeConditionListBuilder> define)
        {
            if (define == null)
            {
                throw new ArgumentNullException(nameof(define));
            }

            Building();
            var builder = new NativeConditionListBuilder(this);
            define(builder);
            return builder.ToArray();
        }

        private HtnNativeEffect[] Effects(Action<NativeEffectListBuilder> define)
        {
            if (define == null)
            {
                throw new ArgumentNullException(nameof(define));
            }

            Building();
            var builder = new NativeEffectListBuilder(this);
            define(builder);
            return builder.ToArray();
        }

        private WorldValue FromLiteral(HtnNativeValue value)
        {
            return value.Kind == (int)WorldValueKind.String
                ? WorldValue.FromString(_strings[(int)value.Int])
                : NativeValues.FromNative(value, IntPtr.Zero);
        }

        // Registers free logic: equal logic (the same delegate, or equal class instances) shares one
        // registration, so the native core sees equal logic, as the C# core's equality does.
        private int AddCheck(object logic, Func<NativeStateView, bool> check, string name, int originKind, string origin, int sourceLine, bool asObject)
        {
            var builder = Building();
            var created = !_checks.TryGetValue(logic, out var user);
            if (created)
            {
                user = _freeLogic.Add(new FreeLogicRegistration(check));
            }

            var status = asObject
                ? HtnNative.BuilderNewConstraintCallback(builder, NameBytes(name), originKind, NativeValues.Utf8(origin), sourceLine, FreeLogicCallbacks.Pointer, user, out var id)
                : HtnNative.BuilderAddConstraintCallback(builder, NameBytes(name), originKind, NativeValues.Utf8(origin), sourceLine, FreeLogicCallbacks.Pointer, user, out id);
            return Registered(created, status, id, _checks, logic, user);
        }

        private int AddApply(object logic, Action<NativeStateWriter> apply, string name, EffectType type, int originKind, string origin, int sourceLine, bool asObject)
        {
            var builder = Building();
            var created = !_applies.TryGetValue(logic, out var user);
            if (created)
            {
                user = _freeLogic.Add(new EffectLogicRegistration(apply));
            }

            var status = asObject
                ? HtnNative.BuilderNewEffectSetCallback(builder, NameBytes(name), (int)type, originKind, NativeValues.Utf8(origin), sourceLine, FreeLogicCallbacks.ApplyPointer, user, out var id)
                : HtnNative.BuilderAddEffectSetCallback(builder, NameBytes(name), (int)type, originKind, NativeValues.Utf8(origin), sourceLine, FreeLogicCallbacks.ApplyPointer, user, out id);
            return Registered(created, status, id, _applies, logic, user);
        }

        // Keeps a new registration alive with the domain, or frees it when the native call failed.
        private int Registered(bool created, int status, int id, Dictionary<object, IntPtr> users, object logic, IntPtr user)
        {
            if (status < 0)
            {
                if (created)
                {
                    _freeLogic.RemoveLast();
                }

                ThrowIfFailed(status);
            }

            if (created)
            {
                users.Add(logic, user);
            }

            return id;
        }

        // Reads every key and literal back: an included domain adds its own to the builder's.
        private void ReadSymbols()
        {
            var handle = Handle;
            _keys.Clear();
            _keyIds.Clear();
            _strings.Clear();
            for (var key = 0; key < HtnNative.DomainKeyCount(handle); key++)
            {
                var index = key;
                var name = NativeValues.ReadText((byte[] b, int c, out int l) => HtnNative.DomainKeyUtf8(handle, index, b, c, out l));
                _keys.Add(name);
                _keyIds.Add(name, key);
            }

            for (var id = 0; id < HtnNative.DomainStringCount(handle); id++)
            {
                var index = id;
                _strings.Add(NativeValues.ReadText((byte[] b, int c, out int l) => HtnNative.DomainStringUtf8(handle, index, b, c, out l)));
            }
        }

        private string[] Ids(ref string[] cache, Func<IntPtr, int> count, IndexedText text)
        {
            if (cache != null)
            {
                return cache;
            }

            var handle = Built();
            var ids = new string[count(handle)];
            for (var i = 0; i < ids.Length; i++)
            {
                var index = i;
                ids[i] = NativeValues.ReadText((byte[] b, int c, out int l) => text(handle, index, b, c, out l));
            }

            cache = ids;
            return ids;
        }

        private string Text(DomainText text)
        {
            var handle = Built();
            return NativeValues.ReadText((byte[] b, int c, out int l) => text(handle, b, c, out l));
        }

        private void ThrowIfFailed(int status)
        {
            if (status < 0)
            {
                throw LastError(status);
            }
        }

        // A failed read of the built domain (an index out of range): the domain keeps no last error.
        private void ThrowIfQueryFailed(int status)
        {
            if (status < 0)
            {
                throw NativeErrors.ForStatus(status, default, string.Empty, this, null);
            }
        }

        // The builder, while the domain is not built yet; a call after building fails in the native core.
        private IntPtr Building()
        {
            Live();
            return _builder;
        }

        /// <summary>The built domain, building it first when needed.</summary>
        internal IntPtr Built()
        {
            Live();
            if (Handle == IntPtr.Zero)
            {
                Build();
            }

            return Handle;
        }

        private void Live()
        {
            if (_disposed)
            {
                throw new ObjectDisposedException(nameof(NativeDomain));
            }
        }
    }
}
