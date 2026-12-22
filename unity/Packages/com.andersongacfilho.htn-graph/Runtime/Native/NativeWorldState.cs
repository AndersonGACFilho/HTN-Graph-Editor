namespace HtnGraph.Native
{
    using System;
    using HtnGraph.Conditions;
    using HtnGraph.Effects;
    using HtnGraph.World;

    /// <summary>
    /// A world state in the native core, one slot per key of its domain, every key missing at first.
    /// Strings the domain did not intern go to the state's own pool. Creating it freezes the domain.
    /// Single owner; dispose it before its domain.
    /// </summary>
    public sealed class NativeWorldState : IDisposable
    {
        private const int LastConditionOperator = (int)ConditionOperator.LessOrEqual;
        private const int LastEffectOperator = (int)EffectOperator.Not;

        private readonly NativeDomain _domain;
        private IntPtr _handle;

        /// <summary>Creates an empty state for <paramref name="domain"/>.</summary>
        /// <param name="domain">The domain whose keys the state holds.</param>
        public NativeWorldState(NativeDomain domain)
            : this(domain, HtnNative.StateCreate(domain?.Retain() ?? throw new ArgumentNullException(nameof(domain))))
        {
        }

        private NativeWorldState(NativeDomain domain, IntPtr handle)
        {
            _domain = domain;
            _handle = handle;
            if (_handle == IntPtr.Zero)
            {
                domain.Release();
                throw new OutOfMemoryException("The native HTN core is out of memory.");
            }
        }

        /// <summary>Number of keys present.</summary>
        public int Count => HtnNative.StateCount(Handle);

        /// <summary>Counter incremented by every write and by every rollback that undid a write.</summary>
        public long Version
        {
            get
            {
                HtnNative.StateVersion(Handle, out var version);
                return version;
            }
        }

        /// <summary>Number of trials currently open.</summary>
        public int TrialDepth => HtnNative.StateTrialDepth(Handle);

        internal IntPtr Handle => _handle != IntPtr.Zero ? _handle : throw new ObjectDisposedException(nameof(NativeWorldState));

        /// <summary>Writes a value; the only way to change the state. Logged while a trial is open.</summary>
        /// <param name="key">Key id.</param>
        /// <param name="value">The value.</param>
        /// <exception cref="ArgumentOutOfRangeException">The key id is not a key of the domain.</exception>
        public void Set(int key, WorldValue value)
        {
            var status = value.Kind == WorldValueKind.String
                ? HtnNative.StateSetString(Handle, key, NativeValues.Utf8(value.AsString()))
                : SetValue(key, value);
            if (status == (int)HtnNativeStatus.Argument)
            {
                throw new ArgumentOutOfRangeException(nameof(key), key, "Unknown key id for this domain.");
            }

            ThrowIfFailed(status);
        }

        /// <summary>Reads a value; false when the key is missing.</summary>
        /// <param name="key">Key id.</param>
        /// <param name="value">The value, or default when missing.</param>
        /// <returns>True when the key has a value.</returns>
        public bool TryGet(int key, out WorldValue value)
        {
            return new NativeStateView(Handle).TryGet(key, out value);
        }

        /// <summary>Opens a nested trial; dispose it to roll back unless committed.</summary>
        /// <returns>The trial handle.</returns>
        public NativeTrialScope BeginTrial()
        {
            ThrowIfFailed(HtnNative.StateBeginTrial(Handle, out var trial));
            return new NativeTrialScope(this, trial);
        }

        /// <summary>Returns an independent copy with the same values and strings, no open trial and version 0.</summary>
        /// <returns>The copy; dispose it before the domain.</returns>
        public NativeWorldState Copy()
        {
            var handle = Handle;
            _domain.Retain();
            return new NativeWorldState(_domain, HtnNative.StateCopy(handle));
        }

        /// <summary>Evaluates <c>current op expected</c> in the native core, as <see cref="WorldValue.Compare"/> does.</summary>
        /// <param name="current">The value in the world state.</param>
        /// <param name="op">The comparison operator.</param>
        /// <param name="expected">The value the condition expects.</param>
        /// <returns>Whether the condition holds.</returns>
        /// <exception cref="WorldValueException">An ordering operator gets a non-number.</exception>
        /// <exception cref="ArgumentOutOfRangeException">op is outside the enum.</exception>
        public bool Compare(WorldValue current, ConditionOperator op, WorldValue expected)
        {
            if ((int)op < 0 || (int)op > LastConditionOperator)
            {
                throw new ArgumentOutOfRangeException(nameof(op), op, "Invalid condition operator");
            }

            var a = ToNative(current);
            var b = ToNative(expected);
            ThrowIfFailed(HtnNative.StateCompare(Handle, ref a, (int)op, ref b, out var result));
            return result != 0;
        }

        /// <summary>Applies <paramref name="op"/> in the native core, as <see cref="WorldValue.Apply"/> does.</summary>
        /// <param name="current">The value in the world state.</param>
        /// <param name="op">The effect operator.</param>
        /// <param name="operand">The operand; ignored by Not.</param>
        /// <returns>The new value.</returns>
        /// <exception cref="WorldValueException">The operator does not accept the kinds involved.</exception>
        /// <exception cref="DivideByZeroException">Division, modulo or floor division by zero, or zero to a negative power.</exception>
        /// <exception cref="OverflowException">An Int result does not fit in 64 bits, or a Float power overflows.</exception>
        /// <exception cref="ArgumentOutOfRangeException">op is outside the enum.</exception>
        public WorldValue Apply(WorldValue current, EffectOperator op, WorldValue operand)
        {
            if ((int)op < 0 || (int)op > LastEffectOperator)
            {
                throw new ArgumentOutOfRangeException(nameof(op), op, "Invalid effect operator");
            }

            var a = ToNative(current);
            var b = ToNative(operand);
            ThrowIfFailed(HtnNative.StateApply(Handle, ref a, (int)op, ref b, out var result));
            return NativeValues.FromNative(result, Handle);
        }

        /// <summary>Returns the text the native core gives a value, as <see cref="WorldValue.ToString"/> does.</summary>
        /// <param name="value">The value.</param>
        /// <returns>The text.</returns>
        public string FormatValue(WorldValue value)
        {
            var handle = Handle;
            var native = ToNative(value);
            return NativeValues.ReadText((byte[] buffer, int capacity, out int length)
                => HtnNative.StateValueTextUtf8(handle, ref native, buffer, capacity, out length));
        }

        /// <summary>Text <c>WorldState(key: value, ...)</c> with keys in ordinal order, from the native core.</summary>
        /// <returns>The text.</returns>
        public override string ToString()
        {
            var handle = Handle;
            return NativeValues.ReadText((byte[] buffer, int capacity, out int length)
                => HtnNative.StateTextUtf8(handle, buffer, capacity, out length));
        }

        /// <summary>Destroys the native state.</summary>
        public void Dispose()
        {
            if (_handle == IntPtr.Zero)
            {
                return;
            }

            HtnNative.StateDestroy(_handle);
            _handle = IntPtr.Zero;
            _domain.Release();
        }

        internal void ThrowIfFailed(int status)
        {
            if (status >= 0)
            {
                return;
            }

            var handle = Handle;
            HtnNative.StateLastError(handle, out var error);
            var message = NativeValues.ReadText((byte[] buffer, int capacity, out int length)
                => HtnNative.StateLastErrorMessage(handle, buffer, capacity, out length));
            throw NativeErrors.ForStatus(status, error, message, _domain, null);
        }

        private int SetValue(int key, WorldValue value)
        {
            var native = NativeValues.ToNative(value, -1);
            return HtnNative.StateSet(Handle, key, ref native);
        }

        private HtnNativeValue ToNative(WorldValue value)
        {
            if (value.Kind != WorldValueKind.String)
            {
                return NativeValues.ToNative(value, -1);
            }

            ThrowIfFailed(HtnNative.StateInternString(Handle, NativeValues.Utf8(value.AsString()), out var id));
            return NativeValues.ToNative(value, id);
        }
    }
}
