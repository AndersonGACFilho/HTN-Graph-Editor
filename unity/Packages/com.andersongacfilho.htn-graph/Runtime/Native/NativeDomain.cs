namespace HtnGraph.Native
{
    using System;
    using System.Collections.Generic;
    using System.Runtime.CompilerServices;
    using System.Runtime.InteropServices;
    using HtnGraph.Conditions;
    using HtnGraph.Effects;
    using HtnGraph.World;

    /// <summary>
    /// A domain in the native core: build it with the Add methods (keys, String literals, its
    /// constraint and effect set libraries, tasks and methods, which reference constraints and effect
    /// sets by id), then create states and planners, which freeze it. Owns native memory: dispose it
    /// after every state and planner made from it. Single owner while building; read-only and
    /// shareable once frozen.
    /// </summary>
    public sealed class NativeDomain : IDisposable
    {
        private const string Primitive = "primitive";
        private const string Compound = "compound";
        private const string MethodKind = "method";
        private const int LogicLambda = 0;
        private const int LogicClass = 1;

        private readonly List<string> _keys = new List<string>();
        private readonly Dictionary<string, int> _keyIds = new Dictionary<string, int>(StringComparer.Ordinal);
        private readonly List<string> _strings = new List<string>();
        private readonly List<string> _taskIds = new List<string>();
        private readonly List<string> _methodIds = new List<string>();
        private readonly List<GCHandle> _freeLogic = new List<GCHandle>();
        private int _dependents;

        /// <summary>Creates an empty domain.</summary>
        /// <exception cref="OutOfMemoryException">The native side could not allocate it.</exception>
        public NativeDomain()
        {
            Handle = HtnNative.DomainCreate();
            if (Handle == IntPtr.Zero)
            {
                throw new OutOfMemoryException("The native HTN core is out of memory.");
            }
        }

        /// <summary>Number of interned keys.</summary>
        public int KeyCount => _keys.Count;

        internal IntPtr Handle { get; private set; }

        /// <summary>Number of constraints in the domain's library.</summary>
        public int ConstraintCount => HtnNative.DomainConstraintCount(Live());

        /// <summary>Number of effect sets in the domain's library.</summary>
        public int EffectSetCount => HtnNative.DomainEffectSetCount(Live());

        /// <summary>
        /// Interns a world state key and returns its id; the same name gives the same id, also after
        /// the domain froze (a new name then throws).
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

            var status = HtnNative.DomainInternKey(Live(), NativeValues.Utf8(name), out var key);
            ThrowIfFailed(status);
            if (key == _keys.Count)
            {
                _keys.Add(name);
                _keyIds.Add(name, key);
            }

            return key;
        }

        /// <summary>
        /// Interns a String literal and returns its id (0 to N-1 in interning order); the same text
        /// gives the same id. String values passed to the Add methods are interned this way.
        /// </summary>
        /// <param name="text">The literal.</param>
        /// <returns>The string id.</returns>
        public int InternString(string text)
        {
            var status = HtnNative.DomainInternString(Live(), NativeValues.Utf8(text), out var id);
            ThrowIfFailed(status);
            if (id == _strings.Count)
            {
                _strings.Add(text);
            }

            return id;
        }

        /// <summary>Adds a primitive task and returns its task id.</summary>
        /// <param name="id">Stable task ID.</param>
        /// <returns>The task id.</returns>
        /// <exception cref="DomainDefinitionException">The ID is invalid or already declared.</exception>
        public int AddPrimitive(string id)
        {
            return AddTask(id, Primitive);
        }

        /// <summary>Adds a compound task and returns its task id.</summary>
        /// <param name="id">Stable task ID.</param>
        /// <returns>The task id.</returns>
        /// <exception cref="DomainDefinitionException">The ID is invalid or already declared.</exception>
        public int AddCompound(string id)
        {
            return AddTask(id, Compound);
        }

        /// <summary>Adds a method to a compound and returns its method id; methods keep port order.</summary>
        /// <param name="compound">Compound task id.</param>
        /// <param name="id">Method ID, <c>compound.method</c>.</param>
        /// <returns>The method id.</returns>
        /// <exception cref="DomainDefinitionException">The ID is invalid or already declared.</exception>
        public int AddMethod(int compound, string id)
        {
            var status = HtnNative.DomainAddMethod(Live(), compound, NativeValues.Utf8(id), out var method);
            if (status < 0)
            {
                NativeErrors.ThrowForDefinition(status, this, MethodKind, id);
            }

            _methodIds.Add(id);
            return method;
        }

        /// <summary>
        /// Adds a data constraint to the library (the equivalent of <c>Constraint.Named</c>): the
        /// native core checks the conditions in order (the first faulty call wins, later calls are
        /// ignored), then the name (trimmed, not blank), then that no constraint has it. Nothing is
        /// added on failure.
        /// </summary>
        /// <param name="name">Free-text name.</param>
        /// <param name="define">Called once with a new builder.</param>
        /// <returns>The constraint id.</returns>
        /// <exception cref="ArgumentNullException">define is null.</exception>
        /// <exception cref="WorldValueException">An ordering operator gets a non-numeric expected value.</exception>
        /// <exception cref="ArgumentOutOfRangeException">An operator is not defined.</exception>
        /// <exception cref="ArgumentException">The name is blank or already in the library.</exception>
        public int AddConstraint(string name, Action<NativeConditionListBuilder> define)
        {
            if (define == null)
            {
                throw new ArgumentNullException(nameof(define));
            }

            var handle = Live();
            var builder = new NativeConditionListBuilder(this);
            define(builder);
            var conditions = builder.ToArray();
            ThrowIfFailed(HtnNative.DomainAddConstraint(handle, Name(name), conditions, conditions.Length, out var id));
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

            return AddConstraintCallback(name, check, LogicLambda, sourceFile ?? string.Empty, sourceLine);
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

            return AddConstraintCallback(logic.Name, logic.IsSatisfied, LogicClass, logic.GetType().FullName, 0);
        }

        /// <summary>
        /// Adds a data effect set to the library (the equivalent of <c>EffectSet.Named</c>): the native
        /// core checks the effects in order (the first faulty call wins), then the name, then the type,
        /// then that no effect set has the name. Nothing is added on failure.
        /// </summary>
        /// <param name="name">Free-text name.</param>
        /// <param name="type">When the set applies.</param>
        /// <param name="define">Called once with a new builder.</param>
        /// <returns>The effect set id.</returns>
        /// <exception cref="ArgumentNullException">define is null.</exception>
        public int AddEffectSet(string name, EffectType type, Action<NativeEffectListBuilder> define)
        {
            if (define == null)
            {
                throw new ArgumentNullException(nameof(define));
            }

            var handle = Live();
            var builder = new NativeEffectListBuilder(this);
            define(builder);
            var effects = builder.ToArray();
            ThrowIfFailed(HtnNative.DomainAddEffectSet(handle, Name(name), (int)type, effects, effects.Length, out var id));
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

            return AddEffectSetCallback(name, type, apply, LogicLambda, sourceFile ?? string.Empty, sourceLine);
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
            return AddEffectSetCallback(name, type, logic.Apply, LogicClass, logic.GetType().FullName, 0);
        }

        /// <summary>Appends a precondition constraint, by reference, to a primitive.</summary>
        /// <param name="primitive">Primitive task id.</param>
        /// <param name="constraint">Constraint id.</param>
        public void AddPrimitiveConstraint(int primitive, int constraint)
        {
            ThrowIfFailed(HtnNative.PrimitiveAddConstraint(Live(), primitive, constraint));
        }

        /// <summary>Appends an effect set, by reference, to a primitive; planning applies every set in order.</summary>
        /// <param name="primitive">Primitive task id.</param>
        /// <param name="effectSet">Effect set id.</param>
        public void AddPrimitiveEffectSet(int primitive, int effectSet)
        {
            ThrowIfFailed(HtnNative.PrimitiveAddEffectSet(Live(), primitive, effectSet));
        }

        /// <summary>Appends a precondition constraint, by reference, to a method.</summary>
        /// <param name="method">Method id.</param>
        /// <param name="constraint">Constraint id.</param>
        public void AddMethodConstraint(int method, int constraint)
        {
            ThrowIfFailed(HtnNative.MethodAddConstraint(Live(), method, constraint));
        }

        /// <summary>Finds a constraint by name (ordinal).</summary>
        /// <param name="name">The name.</param>
        /// <param name="constraint">The constraint id, or -1.</param>
        /// <returns>Whether the library has it.</returns>
        public bool TryGetConstraint(string name, out int constraint)
        {
            if (HtnNative.DomainFindConstraint(Live(), NativeValues.Utf8(name), out constraint) == 1)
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
            var handle = Live();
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
            if (HtnNative.DomainFindEffectSet(Live(), NativeValues.Utf8(name), out effectSet) == 1)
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
            var handle = Live();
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
            var handle = Live();
            ThrowIfFailed(HtnNative.ConstraintInfo(handle, constraint, out var info));
            var name = NativeValues.ReadText((byte[] buffer, int capacity, out int length)
                => HtnNative.ConstraintNameUtf8(handle, constraint, buffer, capacity, out length));
            var conditions = new Condition[info.Count];
            for (var i = 0; i < conditions.Length; i++)
            {
                ThrowIfFailed(HtnNative.ConstraintCondition(handle, constraint, i, out var condition));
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
            var handle = Live();
            ThrowIfFailed(HtnNative.EffectSetInfo(handle, effectSet, out var info));
            var name = NativeValues.ReadText((byte[] buffer, int capacity, out int length)
                => HtnNative.EffectSetNameUtf8(handle, effectSet, buffer, capacity, out length));
            var effects = new Effect[info.Count];
            for (var i = 0; i < effects.Length; i++)
            {
                ThrowIfFailed(HtnNative.EffectSetEffect(handle, effectSet, i, out var effect));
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

        /// <summary>Appends a subtask (a primitive or compound task id) to a method.</summary>
        /// <param name="method">Method id.</param>
        /// <param name="task">Task id.</param>
        public void AddSubtask(int method, int task)
        {
            ThrowIfFailed(HtnNative.MethodAddSubtask(Live(), method, task));
        }

        /// <summary>Name of a key id.</summary>
        /// <param name="key">Key id.</param>
        /// <returns>The interned name.</returns>
        public string KeyName(int key)
        {
            return _keys[key];
        }

        /// <summary>Stable ID of a task id.</summary>
        /// <param name="task">Task id.</param>
        /// <returns>The task's stable ID.</returns>
        public string TaskId(int task)
        {
            return _taskIds[task];
        }

        /// <summary>Stable ID of a method id.</summary>
        /// <param name="method">Method id.</param>
        /// <returns>The method's stable ID.</returns>
        public string MethodId(int method)
        {
            return _methodIds[method];
        }

        /// <summary>Destroys the native domain and releases its free-logic registrations.</summary>
        /// <exception cref="InvalidOperationException">A state or planner made from it is still alive.</exception>
        public void Dispose()
        {
            if (Handle == IntPtr.Zero)
            {
                return;
            }

            if (_dependents > 0)
            {
                throw new InvalidOperationException("Dispose every NativeWorldState and NativePlanner of the domain first.");
            }

            HtnNative.DomainDestroy(Handle);
            Handle = IntPtr.Zero;
            foreach (var handle in _freeLogic)
            {
                handle.Free();
            }

            _freeLogic.Clear();
        }

        internal IntPtr Retain()
        {
            var handle = Live();
            _dependents++;
            return handle;
        }

        internal void Release()
        {
            _dependents--;
        }

        internal string ConditionText(int constraint, int index)
        {
            var handle = Live();
            return NativeValues.ReadText((byte[] buffer, int capacity, out int length)
                => HtnNative.ConstraintConditionTextUtf8(handle, constraint, index, buffer, capacity, out length));
        }

        internal string EffectText(int effectSet, int index)
        {
            var handle = Live();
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
            var handle = Handle;
            HtnNative.DomainLastError(handle, out var error);
            var message = NativeValues.ReadText((byte[] buffer, int capacity, out int length)
                => HtnNative.DomainLastErrorMessage(handle, buffer, capacity, out length));
            return NativeErrors.ForStatus(status, error, message, this, null);
        }

        private static byte[] Name(string name)
        {
            // A null name is blank, as string.IsNullOrWhiteSpace sees it in the C# core.
            return NativeValues.Utf8(name ?? string.Empty);
        }

        private WorldValue FromLiteral(HtnNativeValue value)
        {
            return value.Kind == (int)WorldValueKind.String
                ? WorldValue.FromString(_strings[(int)value.Int])
                : NativeValues.FromNative(value, IntPtr.Zero);
        }

        private int AddConstraintCallback(string name, Func<NativeStateView, bool> check, int originKind, string origin, int sourceLine)
        {
            var handle = GCHandle.Alloc(new FreeLogicRegistration(check));
            var status = HtnNative.DomainAddConstraintCallback(
                Live(), Name(name), originKind, NativeValues.Utf8(origin), sourceLine, FreeLogicCallbacks.Pointer, GCHandle.ToIntPtr(handle), out var id);
            return Registered(handle, status, id);
        }

        private int AddEffectSetCallback(string name, EffectType type, Action<NativeStateWriter> apply, int originKind, string origin, int sourceLine)
        {
            var handle = GCHandle.Alloc(new EffectLogicRegistration(apply));
            var status = HtnNative.DomainAddEffectSetCallback(
                Live(), Name(name), (int)type, originKind, NativeValues.Utf8(origin), sourceLine, FreeLogicCallbacks.ApplyPointer, GCHandle.ToIntPtr(handle), out var id);
            return Registered(handle, status, id);
        }

        // Keeps the registration alive with the domain, or frees it when the native call failed.
        private int Registered(GCHandle handle, int status, int id)
        {
            if (status < 0)
            {
                handle.Free();
                ThrowIfFailed(status);
            }

            _freeLogic.Add(handle);
            return id;
        }

        private int AddTask(string id, string kind)
        {
            var bytes = NativeValues.Utf8(id);
            var status = kind == Primitive
                ? HtnNative.DomainAddPrimitive(Live(), bytes, out var task)
                : HtnNative.DomainAddCompound(Live(), bytes, out task);
            if (status < 0)
            {
                NativeErrors.ThrowForDefinition(status, this, kind, id);
            }

            _taskIds.Add(id);
            return task;
        }

        private void ThrowIfFailed(int status)
        {
            if (status < 0)
            {
                throw LastError(status);
            }
        }

        private IntPtr Live()
        {
            if (Handle == IntPtr.Zero)
            {
                throw new ObjectDisposedException(nameof(NativeDomain));
            }

            return Handle;
        }
    }
}
