namespace HtnGraph.Native
{
    /// <summary>Status codes of the native core's C ABI (<c>HTN_OK</c>, <c>HTN_ERR_*</c>).</summary>
    public enum HtnNativeStatus
    {
        /// <summary>Success; for a plan call, every root planned.</summary>
        Ok = 0,

        /// <summary>A root could not be planned; the result keeps the planned prefix.</summary>
        NoPlan = 1,

        /// <summary>A null handle, an id out of range, an invalid operator, value kind or String id, or a duplicate entry key.</summary>
        Argument = -1,

        /// <summary>The caller's buffer is too small; the count holds the needed size.</summary>
        Capacity = -2,

        /// <summary>Not returned since ABI 4 (an invalid ID is a build problem, <see cref="Definition"/>).</summary>
        InvalidId = -3,

        /// <summary>Not returned since ABI 4 (a duplicate ID is a build problem, <see cref="Definition"/>).</summary>
        DuplicateId = -4,

        /// <summary>An operator received a value kind it does not accept, or a power has no real result.</summary>
        Type = -5,

        /// <summary>Arithmetic on a missing key without a default.</summary>
        MissingKey = -6,

        /// <summary>An Int result does not fit in 64 bits, or a Float power overflows.</summary>
        Overflow = -7,

        /// <summary>A free-logic callback returned a negative value.</summary>
        Callback = -8,

        /// <summary>The native side could not allocate memory.</summary>
        OutOfMemory = -9,

        /// <summary>The builder has built its domain and accepts no further call.</summary>
        Frozen = -10,

        /// <summary>Reserved for features not in the native core; no current call returns it.</summary>
        Unsupported = -11,

        /// <summary>The planner was asked to plan from inside its own plan call.</summary>
        Reentrant = -12,

        /// <summary>Divide, modulo or floor-divide by zero, or zero raised to a negative power.</summary>
        DivideByZero = -13,

        /// <summary>
        /// Trial misuse (committing a closed trial, closing one while a later trial is open), or free
        /// logic that wrote a state it must only read or opened or closed a trial.
        /// </summary>
        InvalidOperation = -14,

        /// <summary>No constraint or effect set has the name looked up.</summary>
        NotFound = -15,

        /// <summary>A build found problems in the domain definition, listed by the builder.</summary>
        Definition = -16,

        /// <summary>A strategy's order is not a permutation of the feasible methods.</summary>
        MethodOrdering = -17,

        /// <summary>A root is neither a primitive nor a compound (index -1); the planner reached it.</summary>
        UnknownTaskType = -18,
    }
}
