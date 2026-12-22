namespace HtnGraph.Native
{
    using System;
    using System.Collections.Generic;
    using System.Runtime.InteropServices;
    using HtnGraph.Conditions;
    using HtnGraph.Effects;
    using HtnGraph.World;

    /// <summary>
    /// A domain in the native core: build it with the Add methods, then create states and planners,
    /// which freeze it. Owns native memory: dispose it after every state and planner made from it.
    /// Single owner while building; read-only and shareable once frozen.
    /// </summary>
    public sealed class NativeDomain : IDisposable
    {
        private const string Primitive = "primitive";
        private const string Compound = "compound";
        private const string MethodKind = "method";

        private readonly List<string> _keys = new List<string>();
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

        /// <summary>Interns a world state key and returns its id; the same name gives the same id.</summary>
        /// <param name="name">Key name.</param>
        /// <returns>The key id.</returns>
        public int InternKey(string name)
        {
            var status = HtnNative.DomainInternKey(Live(), NativeValues.Utf8(name), out var key);
            ThrowIfFailed(status);
            if (key == _keys.Count)
            {
                _keys.Add(name);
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

        /// <summary>Appends a precondition to a primitive.</summary>
        /// <param name="primitive">Primitive task id.</param>
        /// <param name="key">Key id.</param>
        /// <param name="op">Condition operator.</param>
        /// <param name="value">Expected value.</param>
        public void AddPrimitiveCondition(int primitive, int key, ConditionOperator op, WorldValue value)
        {
            var native = ToNative(value);
            ThrowIfFailed(HtnNative.PrimitiveAddCondition(Live(), primitive, key, (int)op, ref native));
        }

        /// <summary>Appends an effect to a primitive; arithmetic on a missing key fails when planning.</summary>
        /// <param name="primitive">Primitive task id.</param>
        /// <param name="key">Key id.</param>
        /// <param name="op">Effect operator.</param>
        /// <param name="operand">Operand.</param>
        public void AddPrimitiveEffect(int primitive, int key, EffectOperator op, WorldValue operand)
        {
            var native = ToNative(operand);
            ThrowIfFailed(HtnNative.PrimitiveAddEffect(Live(), primitive, key, (int)op, ref native, IntPtr.Zero));
        }

        /// <summary>Appends an effect whose arithmetic on a missing key starts from <paramref name="defaultValue"/>.</summary>
        /// <param name="primitive">Primitive task id.</param>
        /// <param name="key">Key id.</param>
        /// <param name="op">Effect operator.</param>
        /// <param name="operand">Operand.</param>
        /// <param name="defaultValue">Starting value for a missing key.</param>
        public void AddPrimitiveEffect(int primitive, int key, EffectOperator op, WorldValue operand, WorldValue defaultValue)
        {
            var native = ToNative(operand);
            var nativeDefault = ToNative(defaultValue);
            ThrowIfFailed(HtnNative.PrimitiveAddEffectWithDefault(
                Live(), primitive, key, (int)op, ref native, ref nativeDefault));
        }

        /// <summary>Appends a data precondition to a method.</summary>
        /// <param name="method">Method id.</param>
        /// <param name="key">Key id.</param>
        /// <param name="op">Condition operator.</param>
        /// <param name="value">Expected value.</param>
        public void AddMethodCondition(int method, int key, ConditionOperator op, WorldValue value)
        {
            var native = ToNative(value);
            ThrowIfFailed(HtnNative.MethodAddCondition(Live(), method, key, (int)op, ref native));
        }

        /// <summary>
        /// Appends a free-logic precondition to a method, evaluated in declaration order with the
        /// data preconditions. An exception it throws aborts the plan call and is rethrown from
        /// <see cref="NativePlanner.Plan"/>.
        /// </summary>
        /// <param name="method">Method id.</param>
        /// <param name="check">Reads the simulated state; returns true when satisfied.</param>
        public void AddMethodFreeLogic(int method, Func<NativeStateView, bool> check)
        {
            if (check == null)
            {
                throw new ArgumentNullException(nameof(check));
            }

            var handle = GCHandle.Alloc(new FreeLogicRegistration(check));
            var status = HtnNative.MethodAddCallback(Live(), method, FreeLogicCallbacks.Pointer, GCHandle.ToIntPtr(handle));
            if (status < 0)
            {
                handle.Free();
                ThrowIfFailed(status);
            }

            _freeLogic.Add(handle);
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

        internal Exception LastError(int status)
        {
            var handle = Handle;
            HtnNative.DomainLastError(handle, out var error);
            var message = NativeValues.ReadText((byte[] buffer, int capacity, out int length)
                => HtnNative.DomainLastErrorMessage(handle, buffer, capacity, out length));
            return NativeErrors.ForStatus(status, error, message, this, null);
        }

        private HtnNativeValue ToNative(WorldValue value)
        {
            return NativeValues.ToNative(value, value.Kind == WorldValueKind.String ? InternString(value.AsString()) : -1);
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
