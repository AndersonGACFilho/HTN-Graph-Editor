namespace HtnGraph.Native
{
    using System;
    using System.Runtime.InteropServices;

    /// <summary>
    /// P/Invoke bindings of the native core's C ABI (<c>native/capi/include/htn/htn.h</c>). Every
    /// parameter is blittable; strings in are null-terminated UTF-8 byte arrays, text out is copied
    /// into a caller buffer (<see cref="HtnNativeStatus.Capacity"/> with the needed length when it is
    /// too small).
    /// </summary>
    public static class HtnNative
    {
        /// <summary>The ABI version these bindings were written for (<c>HTN_ABI_VERSION</c>).</summary>
        public const int AbiVersion = 8;

        /// <summary>Default planner depth limit, as in the C# core.</summary>
        public const int DefaultMaxDepth = 64;

#if (UNITY_WEBGL || UNITY_IOS) && !UNITY_EDITOR
        private const string Library = "__Internal";
#else
        private const string Library = "htncore";
#endif

        /// <summary>
        /// Free logic of a constraint, called by the native core: 1 holds, 0 does not, a negative value
        /// to abort the call. It must only read the state and never let an exception escape.
        /// </summary>
        /// <param name="state">The evaluated state, readable with <see cref="StateGet"/> during the call only.</param>
        /// <param name="user">The pointer registered with <see cref="DomainAddConstraintCallback"/>.</param>
        /// <param name="context">The pointer passed to the plan or evaluation call.</param>
        /// <returns>1, 0, or a negative failure code.</returns>
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        public delegate int CheckFunction(IntPtr state, IntPtr user, IntPtr context);

        /// <summary>
        /// Free logic of an effect set, called by the native core: writes the state with
        /// <see cref="StateSet"/> or <see cref="StateSetString"/>, opens or closes no trial, returns 0, or a
        /// negative value to abort the call. It must never let an exception escape.
        /// </summary>
        /// <param name="state">The state to change, valid during the call only.</param>
        /// <param name="user">The pointer registered with <see cref="DomainAddEffectSetCallback"/>.</param>
        /// <param name="context">The pointer passed to the plan or application call.</param>
        /// <returns>0, or a negative failure code.</returns>
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        public delegate int ApplyFunction(IntPtr state, IntPtr user, IntPtr context);

        /// <summary>
        /// Free logic of a method score, called by the native core: writes the score and returns 0, or a
        /// negative value to abort the call. It must only read the state and never let an exception escape.
        /// </summary>
        /// <param name="state">The simulated state, readable during the call only.</param>
        /// <param name="user">The pointer registered with <see cref="HeuristicAddCallback"/>.</param>
        /// <param name="context">The pointer passed to the ordering call.</param>
        /// <param name="score">The score.</param>
        /// <returns>0, or a negative failure code.</returns>
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        public delegate int ScoreFunction(IntPtr state, IntPtr user, IntPtr context, out double score);

        /// <summary>
        /// A method selection strategy called by the native core: writes its order of the feasible methods
        /// (room for <paramref name="count"/> entries) and returns the length of its order, or a negative
        /// value to abort the call. The core checks that the order is a permutation of the input. It must
        /// only read the state and never let an exception escape.
        /// </summary>
        /// <param name="domain">The domain the methods belong to.</param>
        /// <param name="state">The simulated state, readable during the call only.</param>
        /// <param name="compound">The compound being decomposed.</param>
        /// <param name="feasible">The feasible method indices, in port order.</param>
        /// <param name="count">Number of feasible methods.</param>
        /// <param name="depth">Decomposition depth of the compound.</param>
        /// <param name="order">Where the order goes.</param>
        /// <param name="user">The pointer registered with <see cref="StrategyCreateCallback"/>.</param>
        /// <param name="context">The pointer passed to the ordering call.</param>
        /// <returns>The length of the order, or a negative failure code.</returns>
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        public delegate int OrderFunction(
            IntPtr domain, IntPtr state, int compound, IntPtr feasible, int count, int depth, IntPtr order, IntPtr user, IntPtr context);

        /// <summary>
        /// A planner event handler, called by the native core during a plan call with the payload of
        /// <paramref name="kind"/> (<see cref="HtnNativePlanningStats"/>, <see cref="HtnNativePlanDecision"/> or
        /// <see cref="HtnNativeTraceEntry"/>), valid during the call only. Returns 0, or a negative value to
        /// abort the plan call. It must never let an exception escape.
        /// </summary>
        /// <param name="kind">The event kind (0 plan built, 1 plan decided, 2 trace recorded).</param>
        /// <param name="payload">The payload view.</param>
        /// <param name="user">The pointer registered with <see cref="PlannerSubscribe"/>.</param>
        /// <param name="context">The pointer passed to the plan call.</param>
        /// <returns>0, or a negative failure code.</returns>
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        public delegate int EventFunction(int kind, IntPtr payload, IntPtr user, IntPtr context);

        /// <summary>
        /// An engine action called by an agent (ABI 8): runs the phase of <paramref name="call"/> and, for a tick,
        /// writes the status. Returns 0, or a negative value to fail the agent call. It must never let an
        /// exception escape.
        /// </summary>
        /// <param name="call">The call (<see cref="HtnNativeActionCall"/>), valid during the call only.</param>
        /// <param name="user">The pointer registered with <see cref="ActionsAdd"/>.</param>
        /// <param name="context">The agent's call context.</param>
        /// <param name="status">The status of a tick phase.</param>
        /// <returns>0, or a negative failure code.</returns>
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        public delegate int ActionFunction(ref HtnNativeActionCall call, IntPtr user, IntPtr context, out int status);

        /// <summary>An agent's authority (ABI 8): 1 with authority, 0 without, a negative value to fail the call.</summary>
        /// <param name="user">The pointer given in <see cref="HtnNativeAgentOptions.AuthorityUser"/>.</param>
        /// <param name="context">The agent's call context.</param>
        /// <returns>1, 0, or a negative failure code.</returns>
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        public delegate int AuthorityFunction(IntPtr user, IntPtr context);

        /// <summary>A planning queue's monotonic clock in 100 ns ticks (ABI 8).</summary>
        /// <param name="user">The pointer given to <see cref="QueueCreate"/>.</param>
        /// <returns>The time in 100 ns ticks.</returns>
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        public delegate long ClockFunction(IntPtr user);

        /// <summary>Returns the ABI version of the loaded library.</summary>
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "htn_abi_version")]
        public static extern int GetAbiVersion();

        /// <summary>Derives a segment from a display name; on Argument the buffer receives the core message.</summary>
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "htn_stable_id_from_name")]
        public static extern int StableIdFromName(byte[] name, [Out] byte[] buffer, int capacity, out int length);

        /// <summary>Qualifies a task or method ID; on Argument the buffer receives the core message and <paramref name="argument"/> names the parameter.</summary>
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "htn_stable_id_qualify")]
        public static extern int StableIdQualify(byte[] prefix, byte[] id, [Out] byte[] buffer, int capacity, out int length, out int argument);

        /// <summary>Starts a domain builder; IntPtr.Zero when the name is null or blank, or out of memory.</summary>
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "htn_builder_create")]
        public static extern IntPtr BuilderCreate(byte[] name, byte[] id);

        /// <summary>Destroys a builder.</summary>
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "htn_builder_destroy")]
        public static extern void BuilderDestroy(IntPtr builder);

        /// <summary>Interns a world state key name.</summary>
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "htn_builder_intern_key")]
        public static extern int BuilderInternKey(IntPtr builder, byte[] name, out int key);

        /// <summary>Interns a String literal; ids are 0 to N-1 in interning order.</summary>
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "htn_builder_intern_string")]
        public static extern int BuilderInternString(IntPtr builder, byte[] text, out int id);

        /// <summary>Adds a data constraint as a constraint library adds it (a taken name is Argument), registered; returns its library id.</summary>
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "htn_builder_add_constraint")]
        public static extern int BuilderAddConstraint(IntPtr builder, byte[] name, [In] HtnNativeCondition[] conditions, int count, out int constraint);

        /// <summary>Adds a free-logic constraint the same way, evaluated by <paramref name="check"/>.</summary>
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "htn_builder_add_constraint_callback")]
        public static extern int BuilderAddConstraintCallback(IntPtr builder, byte[] name, int originKind, byte[] origin, int sourceLine, IntPtr check, IntPtr user, out int constraint);

        /// <summary>Adds a data effect set the same way.</summary>
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "htn_builder_add_effect_set")]
        public static extern int BuilderAddEffectSet(IntPtr builder, byte[] name, int type, [In] HtnNativeEffect[] effects, int count, out int effectSet);

        /// <summary>Adds a free-logic effect set the same way, applied by <paramref name="apply"/>.</summary>
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "htn_builder_add_effect_set_callback")]
        public static extern int BuilderAddEffectSetCallback(IntPtr builder, byte[] name, int type, int originKind, byte[] origin, int sourceLine, IntPtr apply, IntPtr user, out int effectSet);

        /// <summary>Creates a data constraint object (<c>Constraint.Named</c>), not registered.</summary>
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "htn_builder_new_constraint")]
        public static extern int BuilderNewConstraint(IntPtr builder, byte[] name, [In] HtnNativeCondition[] conditions, int count, out int constraintObject);

        /// <summary>Creates a free-logic constraint object (<c>Constraint.Custom</c> or <c>FromClass</c>).</summary>
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "htn_builder_new_constraint_callback")]
        public static extern int BuilderNewConstraintCallback(IntPtr builder, byte[] name, int originKind, byte[] origin, int sourceLine, IntPtr check, IntPtr user, out int constraintObject);

        /// <summary>Creates a data effect set object (<c>EffectSet.Named</c>).</summary>
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "htn_builder_new_effect_set")]
        public static extern int BuilderNewEffectSet(IntPtr builder, byte[] name, int type, [In] HtnNativeEffect[] effects, int count, out int effectSetObject);

        /// <summary>Creates a free-logic effect set object (<c>EffectSet.Custom</c> or <c>FromClass</c>).</summary>
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "htn_builder_new_effect_set_callback")]
        public static extern int BuilderNewEffectSetCallback(IntPtr builder, byte[] name, int type, int originKind, byte[] origin, int sourceLine, IntPtr apply, IntPtr user, out int effectSetObject);

        /// <summary>Registers a constraint object (<c>AddConstraint</c>); its library id.</summary>
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "htn_builder_register_constraint")]
        public static extern int BuilderRegisterConstraint(IntPtr builder, int constraintObject, out int constraint);

        /// <summary>Registers an effect set object (<c>AddEffectSet</c>); its library id.</summary>
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "htn_builder_register_effect_set")]
        public static extern int BuilderRegisterEffectSet(IntPtr builder, int effectSetObject, out int effectSet);

        /// <summary>Includes a built domain under qualified IDs and names.</summary>
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "htn_builder_include")]
        public static extern int BuilderInclude(IntPtr builder, IntPtr other);

        /// <summary>Declares a compound; a null id derives it from the name.</summary>
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "htn_builder_compound")]
        public static extern int BuilderCompound(IntPtr builder, byte[] name, byte[] id, out int compound);

        /// <summary>Tags a compound as a Behavior.</summary>
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "htn_builder_behavior")]
        public static extern int BuilderBehavior(IntPtr builder, int compound);

        /// <summary>Declares the next method of a compound.</summary>
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "htn_builder_method")]
        public static extern int BuilderMethod(IntPtr builder, int compound, byte[] name, byte[] id, out int method);

        /// <summary>Adds a method precondition by object.</summary>
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "htn_builder_condition")]
        public static extern int BuilderCondition(IntPtr builder, int method, int constraintObject);

        /// <summary>Adds a method precondition by constraint name.</summary>
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "htn_builder_condition_named")]
        public static extern int BuilderConditionNamed(IntPtr builder, int method, byte[] constraintName);

        /// <summary>Adds a method invariant by object.</summary>
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "htn_builder_invariant")]
        public static extern int BuilderInvariant(IntPtr builder, int method, int constraintObject);

        /// <summary>Adds a method invariant by constraint name.</summary>
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "htn_builder_invariant_named")]
        public static extern int BuilderInvariantNamed(IntPtr builder, int method, byte[] constraintName);

        /// <summary>Declares a new primitive as the method's next subtask.</summary>
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "htn_builder_action")]
        public static extern int BuilderAction(IntPtr builder, int method, byte[] name, byte[] id, out int primitive);

        /// <summary>Adds a declared or included primitive by name or ID.</summary>
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "htn_builder_use_primitive")]
        public static extern int BuilderUsePrimitive(IntPtr builder, int method, byte[] nameOrId);

        /// <summary>Adds a call to a declared or included compound by name or ID.</summary>
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "htn_builder_call")]
        public static extern int BuilderCall(IntPtr builder, int method, byte[] compoundNameOrId);

        /// <summary>Binds a primitive's action ID.</summary>
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "htn_builder_do")]
        public static extern int BuilderDo(IntPtr builder, int primitive, byte[] actionId);

        /// <summary>Adds a primitive precondition by object.</summary>
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "htn_builder_primitive_condition")]
        public static extern int BuilderPrimitiveCondition(IntPtr builder, int primitive, int constraintObject);

        /// <summary>Adds a primitive precondition by constraint name.</summary>
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "htn_builder_primitive_condition_named")]
        public static extern int BuilderPrimitiveConditionNamed(IntPtr builder, int primitive, byte[] constraintName);

        /// <summary>Adds a primitive effect set by object.</summary>
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "htn_builder_effect")]
        public static extern int BuilderEffect(IntPtr builder, int primitive, int effectSetObject);

        /// <summary>Adds a primitive effect set by name.</summary>
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "htn_builder_effect_named")]
        public static extern int BuilderEffectNamed(IntPtr builder, int primitive, byte[] effectSetName);

        /// <summary>Builds the domain once; Definition with the problems on failure.</summary>
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "htn_builder_build")]
        public static extern int BuilderBuild(IntPtr builder, out IntPtr domain);

        /// <summary>Returns the number of problems of the last build, or a negative status.</summary>
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "htn_builder_problem_count")]
        public static extern int BuilderProblemCount(IntPtr builder);

        /// <summary>Copies one problem of the last build.</summary>
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "htn_builder_problem_utf8")]
        public static extern int BuilderProblemUtf8(IntPtr builder, int index, [Out] byte[] buffer, int capacity, out int length);

        /// <summary>Copies the details of the builder's last failure.</summary>
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "htn_builder_last_error")]
        public static extern int BuilderLastError(IntPtr builder, out HtnNativeError error);

        /// <summary>Copies the message of the builder's last failure.</summary>
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "htn_builder_last_error_message")]
        public static extern int BuilderLastErrorMessage(IntPtr builder, [Out] byte[] buffer, int capacity, out int length);

        /// <summary>Destroys a built domain; states, planners and reports made from it must be destroyed first.</summary>
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "htn_domain_destroy")]
        public static extern void DomainDestroy(IntPtr domain);

        /// <summary>Copies the domain ID.</summary>
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "htn_domain_id_utf8")]
        public static extern int DomainIdUtf8(IntPtr domain, [Out] byte[] buffer, int capacity, out int length);

        /// <summary>Copies the domain name.</summary>
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "htn_domain_name_utf8")]
        public static extern int DomainNameUtf8(IntPtr domain, [Out] byte[] buffer, int capacity, out int length);

        /// <summary>Returns the number of keys, or a negative status.</summary>
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "htn_domain_key_count")]
        public static extern int DomainKeyCount(IntPtr domain);

        /// <summary>Copies the name of a key.</summary>
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "htn_domain_key_utf8")]
        public static extern int DomainKeyUtf8(IntPtr domain, int key, [Out] byte[] buffer, int capacity, out int length);

        /// <summary>Returns the number of String literals, or a negative status.</summary>
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "htn_domain_string_count")]
        public static extern int DomainStringCount(IntPtr domain);

        /// <summary>Copies the text of a String literal.</summary>
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "htn_domain_string_utf8")]
        public static extern int DomainStringUtf8(IntPtr domain, int id, [Out] byte[] buffer, int capacity, out int length);

        /// <summary>Returns the number of constraints, or a negative status.</summary>
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "htn_domain_constraint_count")]
        public static extern int DomainConstraintCount(IntPtr domain);

        /// <summary>Returns 1 and the id of the constraint named <paramref name="name"/>, 0 when there is none.</summary>
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "htn_domain_find_constraint")]
        public static extern int DomainFindConstraint(IntPtr domain, byte[] name, out int constraint);

        /// <summary>Returns the id of the constraint named <paramref name="name"/>, or NotFound with the core message.</summary>
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "htn_domain_get_constraint")]
        public static extern int DomainGetConstraint(
            IntPtr domain, byte[] name, out int constraint, [Out] byte[] message, int capacity, out int length);

        /// <summary>Copies the shape of a constraint.</summary>
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "htn_constraint_info")]
        public static extern int ConstraintInfo(IntPtr domain, int constraint, out HtnNativeGroupInfo info);

        /// <summary>Copies the name of a constraint.</summary>
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "htn_constraint_name_utf8")]
        public static extern int ConstraintNameUtf8(IntPtr domain, int constraint, [Out] byte[] buffer, int capacity, out int length);

        /// <summary>Copies the origin text of a free-logic constraint (empty for data).</summary>
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "htn_constraint_origin_utf8")]
        public static extern int ConstraintOriginUtf8(IntPtr domain, int constraint, [Out] byte[] buffer, int capacity, out int length);

        /// <summary>Copies one condition of a data constraint.</summary>
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "htn_constraint_condition")]
        public static extern int ConstraintCondition(IntPtr domain, int constraint, int index, out HtnNativeCondition condition);

        /// <summary>Copies the text of one condition of a data constraint.</summary>
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "htn_constraint_condition_text_utf8")]
        public static extern int ConstraintConditionTextUtf8(
            IntPtr domain, int constraint, int index, [Out] byte[] buffer, int capacity, out int length);

        /// <summary>Returns the number of effect sets, or a negative status.</summary>
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "htn_domain_effect_set_count")]
        public static extern int DomainEffectSetCount(IntPtr domain);

        /// <summary>Returns 1 and the id of the effect set named <paramref name="name"/>, 0 when there is none.</summary>
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "htn_domain_find_effect_set")]
        public static extern int DomainFindEffectSet(IntPtr domain, byte[] name, out int effectSet);

        /// <summary>Returns the id of the effect set named <paramref name="name"/>, or NotFound with the core message.</summary>
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "htn_domain_get_effect_set")]
        public static extern int DomainGetEffectSet(
            IntPtr domain, byte[] name, out int effectSet, [Out] byte[] message, int capacity, out int length);

        /// <summary>Copies the shape of an effect set.</summary>
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "htn_effect_set_info")]
        public static extern int EffectSetInfo(IntPtr domain, int effectSet, out HtnNativeGroupInfo info);

        /// <summary>Copies the name of an effect set.</summary>
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "htn_effect_set_name_utf8")]
        public static extern int EffectSetNameUtf8(IntPtr domain, int effectSet, [Out] byte[] buffer, int capacity, out int length);

        /// <summary>Copies the origin text of a free-logic effect set (empty for data).</summary>
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "htn_effect_set_origin_utf8")]
        public static extern int EffectSetOriginUtf8(IntPtr domain, int effectSet, [Out] byte[] buffer, int capacity, out int length);

        /// <summary>Copies one effect of a data effect set.</summary>
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "htn_effect_set_effect")]
        public static extern int EffectSetEffect(IntPtr domain, int effectSet, int index, out HtnNativeEffect effect);

        /// <summary>Copies the text of one effect of a data effect set.</summary>
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "htn_effect_set_effect_text_utf8")]
        public static extern int EffectSetEffectTextUtf8(
            IntPtr domain, int effectSet, int index, [Out] byte[] buffer, int capacity, out int length);

        /// <summary>Returns the number of compounds, or a negative status.</summary>
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "htn_domain_compound_count")]
        public static extern int DomainCompoundCount(IntPtr domain);

        /// <summary>Returns the number of primitives, or a negative status.</summary>
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "htn_domain_primitive_count")]
        public static extern int DomainPrimitiveCount(IntPtr domain);

        /// <summary>Returns the number of methods, or a negative status.</summary>
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "htn_domain_method_count")]
        public static extern int DomainMethodCount(IntPtr domain);

        /// <summary>Returns 1 and the index of the compound with this ID, 0 when there is none.</summary>
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "htn_domain_find_compound")]
        public static extern int DomainFindCompound(IntPtr domain, byte[] id, out int compound);

        /// <summary>Returns 1 and the index of the primitive with this ID, 0 when there is none.</summary>
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "htn_domain_find_primitive")]
        public static extern int DomainFindPrimitive(IntPtr domain, byte[] id, out int primitive);

        /// <summary>Returns 1 and the index of the method with this ID, 0 when there is none.</summary>
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "htn_domain_find_method")]
        public static extern int DomainFindMethod(IntPtr domain, byte[] id, out int method);

        /// <summary>Reads the shape of a compound.</summary>
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "htn_compound_info")]
        public static extern int CompoundInfo(IntPtr domain, int compound, out HtnNativeCompoundSummary summary);

        /// <summary>Copies a compound's ID.</summary>
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "htn_compound_id_utf8")]
        public static extern int CompoundIdUtf8(IntPtr domain, int compound, [Out] byte[] buffer, int capacity, out int length);

        /// <summary>Copies a compound's name.</summary>
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "htn_compound_name_utf8")]
        public static extern int CompoundNameUtf8(IntPtr domain, int compound, [Out] byte[] buffer, int capacity, out int length);

        /// <summary>Reads the index of a compound's method at a port.</summary>
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "htn_compound_method")]
        public static extern int CompoundMethod(IntPtr domain, int compound, int index, out int method);

        /// <summary>Reads the shape of a method.</summary>
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "htn_method_info")]
        public static extern int MethodInfo(IntPtr domain, int method, out HtnNativeMethodSummary summary);

        /// <summary>Copies a method's ID.</summary>
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "htn_method_id_utf8")]
        public static extern int MethodIdUtf8(IntPtr domain, int method, [Out] byte[] buffer, int capacity, out int length);

        /// <summary>Copies a method's name.</summary>
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "htn_method_name_utf8")]
        public static extern int MethodNameUtf8(IntPtr domain, int method, [Out] byte[] buffer, int capacity, out int length);

        /// <summary>Reads the constraint id of a method precondition.</summary>
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "htn_method_precondition")]
        public static extern int MethodPrecondition(IntPtr domain, int method, int index, out int constraint);

        /// <summary>Reads the constraint id of a method invariant.</summary>
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "htn_method_invariant")]
        public static extern int MethodInvariant(IntPtr domain, int method, int index, out int constraint);

        /// <summary>Reads a method's subtask at a port.</summary>
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "htn_method_subtask")]
        public static extern int MethodSubtask(IntPtr domain, int method, int index, out HtnNativeTaskRef task);

        /// <summary>Reads the shape of a primitive.</summary>
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "htn_primitive_info")]
        public static extern int PrimitiveInfo(IntPtr domain, int primitive, out HtnNativePrimitiveSummary summary);

        /// <summary>Copies a primitive's ID.</summary>
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "htn_primitive_id_utf8")]
        public static extern int PrimitiveIdUtf8(IntPtr domain, int primitive, [Out] byte[] buffer, int capacity, out int length);

        /// <summary>Copies a primitive's name.</summary>
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "htn_primitive_name_utf8")]
        public static extern int PrimitiveNameUtf8(IntPtr domain, int primitive, [Out] byte[] buffer, int capacity, out int length);

        /// <summary>Copies a primitive's action ID (empty when none).</summary>
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "htn_primitive_action_id_utf8")]
        public static extern int PrimitiveActionIdUtf8(IntPtr domain, int primitive, [Out] byte[] buffer, int capacity, out int length);

        /// <summary>Reads the constraint id of a primitive precondition.</summary>
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "htn_primitive_precondition")]
        public static extern int PrimitivePrecondition(IntPtr domain, int primitive, int index, out int constraint);

        /// <summary>Reads the id of a primitive effect set.</summary>
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "htn_primitive_effect_set")]
        public static extern int PrimitiveEffectSet(IntPtr domain, int primitive, int index, out int effectSet);

        /// <summary>Validates the domain; <paramref name="actionIds"/> holds <paramref name="count"/> NUL-terminated action IDs, or is null for no catalog.</summary>
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "htn_domain_validate")]
        public static extern int DomainValidate(IntPtr domain, byte[] actionIds, int count, out IntPtr report);

        /// <summary>Destroys a report.</summary>
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "htn_report_destroy")]
        public static extern void ReportDestroy(IntPtr report);

        /// <summary>Returns the number of issues, or a negative status.</summary>
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "htn_report_count")]
        public static extern int ReportCount(IntPtr report);

        /// <summary>Reads an issue's severity and element kind.</summary>
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "htn_report_issue")]
        public static extern int ReportIssue(IntPtr report, int index, out HtnNativeIssue issue);

        /// <summary>Copies an issue's code.</summary>
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "htn_report_code_utf8")]
        public static extern int ReportCodeUtf8(IntPtr report, int index, [Out] byte[] buffer, int capacity, out int length);

        /// <summary>Copies an issue's element ID.</summary>
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "htn_report_element_id_utf8")]
        public static extern int ReportElementIdUtf8(IntPtr report, int index, [Out] byte[] buffer, int capacity, out int length);

        /// <summary>Copies an issue's message.</summary>
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "htn_report_message_utf8")]
        public static extern int ReportMessageUtf8(IntPtr report, int index, [Out] byte[] buffer, int capacity, out int length);

        /// <summary>Creates a state of a built domain with every key missing.</summary>
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "htn_state_create")]
        public static extern IntPtr StateCreate(IntPtr domain);

        /// <summary>Returns 1 and the id of the key named <paramref name="name"/> in the state's domain, 0 when there is none.</summary>
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "htn_state_find_key")]
        public static extern int StateFindKey(IntPtr state, byte[] name, out int key);

        /// <summary>Destroys a state.</summary>
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "htn_state_destroy")]
        public static extern void StateDestroy(IntPtr state);

        /// <summary>Returns an independent copy of a state (no open trial, version 0); IntPtr.Zero when out of memory.</summary>
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "htn_state_copy")]
        public static extern IntPtr StateCopy(IntPtr state);

        /// <summary>Writes a value; a String needs an id valid for the state.</summary>
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "htn_state_set")]
        public static extern int StateSet(IntPtr state, int key, ref HtnNativeValue value);

        /// <summary>Writes a String, interning its text as <see cref="StateInternString"/> does.</summary>
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "htn_state_set_string")]
        public static extern int StateSetString(IntPtr state, int key, byte[] text);

        /// <summary>Reads a value: 1 present, 0 missing, or a negative status.</summary>
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "htn_state_get")]
        public static extern int StateGet(IntPtr state, int key, out HtnNativeValue value);

        /// <summary>Returns the number of keys present, or a negative status.</summary>
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "htn_state_count")]
        public static extern int StateCount(IntPtr state);

        /// <summary>Reads the version counter.</summary>
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "htn_state_version")]
        public static extern int StateVersion(IntPtr state, out long version);

        /// <summary>Returns the id of a text: the domain's literal when there is one, else from the state's pool.</summary>
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "htn_state_intern_string")]
        public static extern int StateInternString(IntPtr state, byte[] text, out int id);

        /// <summary>Copies the UTF-8 text of a String id of the state.</summary>
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "htn_state_string_utf8")]
        public static extern int StateStringUtf8(IntPtr state, int id, [Out] byte[] buffer, int capacity, out int length);

        /// <summary>Opens a nested trial and returns its id (never 0).</summary>
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "htn_state_begin_trial")]
        public static extern int StateBeginTrial(IntPtr state, out long trial);

        /// <summary>Keeps an open trial's writes when it closes.</summary>
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "htn_state_commit_trial")]
        public static extern int StateCommitTrial(IntPtr state, long trial);

        /// <summary>Closes a trial, rolling it back unless committed; no-op when closed.</summary>
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "htn_state_close_trial")]
        public static extern int StateCloseTrial(IntPtr state, long trial);

        /// <summary>Returns 1 when the trial is open, 0 when not, or a negative status.</summary>
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "htn_state_trial_open")]
        public static extern int StateTrialOpen(IntPtr state, long trial);

        /// <summary>Returns the number of open trials, or a negative status.</summary>
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "htn_state_trial_depth")]
        public static extern int StateTrialDepth(IntPtr state);

        /// <summary>Evaluates <c>current op expected</c>; <paramref name="result"/> is 1 or 0.</summary>
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "htn_state_compare")]
        public static extern int StateCompare(
            IntPtr state, ref HtnNativeValue current, int op, ref HtnNativeValue expected, out int result);

        /// <summary>Applies an effect operator to a value.</summary>
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "htn_state_apply")]
        public static extern int StateApply(
            IntPtr state, ref HtnNativeValue current, int op, ref HtnNativeValue operand, out HtnNativeValue result);

        /// <summary>Copies the text of a value as the C# core prints it.</summary>
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "htn_state_value_text_utf8")]
        public static extern int StateValueTextUtf8(
            IntPtr state, ref HtnNativeValue value, [Out] byte[] buffer, int capacity, out int length);

        /// <summary>Copies the text of a state, <c>WorldState(key: value, ...)</c>.</summary>
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "htn_state_text_utf8")]
        public static extern int StateTextUtf8(IntPtr state, [Out] byte[] buffer, int capacity, out int length);

        /// <summary>Copies the details of the state's last failure.</summary>
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "htn_state_last_error")]
        public static extern int StateLastError(IntPtr state, out HtnNativeError error);

        /// <summary>Copies the message of the state's last failure.</summary>
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "htn_state_last_error_message")]
        public static extern int StateLastErrorMessage(IntPtr state, [Out] byte[] buffer, int capacity, out int length);

        /// <summary>Evaluates constraints in order on a state of the domain; <paramref name="result"/> is 1 or 0.</summary>
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "htn_constraints_satisfied")]
        public static extern int ConstraintsSatisfied(
            IntPtr domain, IntPtr state, int[] constraints, int count, IntPtr context, out int result);

        /// <summary>Copies every failing condition of the constraints (the full count always in <paramref name="count"/>).</summary>
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "htn_constraints_find_unsatisfied")]
        public static extern int ConstraintsFindUnsatisfied(
            IntPtr domain, IntPtr state, int[] constraints, int constraintCount, IntPtr context,
            [Out] HtnNativeUnsatisfied[] entries, int capacity, out int count);

        /// <summary>Copies the distinct keys of the failing conditions, in order of first appearance.</summary>
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "htn_constraints_find_unsatisfied_keys")]
        public static extern int ConstraintsFindUnsatisfiedKeys(
            IntPtr domain, IntPtr state, int[] constraints, int constraintCount, IntPtr context,
            [Out] int[] keys, int capacity, out int count);

        /// <summary>Copies the text of a report entry made on <paramref name="state"/>.</summary>
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "htn_unsatisfied_text_utf8")]
        public static extern int UnsatisfiedTextUtf8(
            IntPtr domain, IntPtr state, ref HtnNativeUnsatisfied entry, [Out] byte[] buffer, int capacity, out int length);

        /// <summary>Applies an effect set to a state of the domain (not atomic).</summary>
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "htn_effect_set_apply")]
        public static extern int EffectSetApply(IntPtr domain, IntPtr state, int effectSet, IntPtr context);

        /// <summary>
        /// Creates a planner of a built domain ordering methods with a strategy (depth-first for IntPtr.Zero)
        /// and a depth limit in [1, 1024]; IntPtr.Zero for an invalid argument or when out of memory.
        /// </summary>
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "htn_planner_create")]
        public static extern IntPtr PlannerCreate(IntPtr domain, IntPtr strategy, int maxDepth);

        /// <summary>Destroys a planner.</summary>
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "htn_planner_destroy")]
        public static extern void PlannerDestroy(IntPtr planner);

        /// <summary>Plans the first <paramref name="rootCount"/> roots from a copy of the state.</summary>
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "htn_plan")]
        public static extern int Plan(IntPtr planner, IntPtr state, [In] HtnNativeTaskRef[] roots, int rootCount, IntPtr context);

        /// <summary>Copies the last plan's primitive task ids into a caller buffer.</summary>
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "htn_planner_tasks")]
        public static extern int PlannerTasks(IntPtr planner, [Out] int[] tasks, int capacity, out int count);

        /// <summary>Copies the last plan's decomposition records into a caller buffer.</summary>
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "htn_planner_records")]
        public static extern int PlannerRecords(IntPtr planner, [Out] HtnNativeRecord[] records, int capacity, out int count);

        /// <summary>Copies the candidate pool of the last plan's records into a caller buffer.</summary>
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "htn_planner_candidates")]
        public static extern int PlannerCandidates(IntPtr planner, [Out] int[] candidates, int capacity, out int count);

        /// <summary>Returns the number of roots the last plan call planned (after an error, the position of the failing root).</summary>
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "htn_planner_planned_roots")]
        public static extern int PlannerPlannedRoots(IntPtr planner);

        /// <summary>Returns the simulated state after the last plan call, read-only, valid until the next call.</summary>
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "htn_planner_state")]
        public static extern IntPtr PlannerState(IntPtr planner);

        /// <summary>Subscribes an <see cref="EventFunction"/> to a planner event; the id goes to <paramref name="subscription"/>.</summary>
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "htn_planner_subscribe")]
        public static extern int PlannerSubscribe(IntPtr planner, int kind, IntPtr handler, IntPtr user, out long subscription);

        /// <summary>Removes a planner event subscription; a no-op for an id that is gone.</summary>
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "htn_planner_unsubscribe")]
        public static extern int PlannerUnsubscribe(IntPtr planner, long subscription);

        /// <summary>Copies the details of the planner's last failure.</summary>
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "htn_planner_last_error")]
        public static extern int PlannerLastError(IntPtr planner, out HtnNativeError error);

        /// <summary>Copies the message of the planner's last failure.</summary>
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "htn_planner_last_error_message")]
        public static extern int PlannerLastErrorMessage(IntPtr planner, [Out] byte[] buffer, int capacity, out int length);

        /// <summary>Creates the empty plan of a built domain; IntPtr.Zero for a null domain or when out of memory.</summary>
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "htn_executable_plan_create")]
        public static extern IntPtr ExecutablePlanCreate(IntPtr domain);

        /// <summary>Creates an independent handle on the same plan value (tasks and records shared); IntPtr.Zero when out of memory.</summary>
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "htn_executable_plan_copy")]
        public static extern IntPtr ExecutablePlanCopy(IntPtr plan);

        /// <summary>Destroys an executable plan handle.</summary>
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "htn_executable_plan_destroy")]
        public static extern void ExecutablePlanDestroy(IntPtr plan);

        /// <summary>Replaces the plan with tasks and records (candidates in a pool) at cursor 0.</summary>
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "htn_executable_plan_assign")]
        public static extern int ExecutablePlanAssign(
            IntPtr plan, [In] int[] tasks, int taskCount, [In] HtnNativeRecord[] records, int recordCount, [In] int[] candidates, int candidateCount);

        /// <summary>Replaces the plan with the last plan of a planner of the same domain.</summary>
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "htn_executable_plan_assign_planner")]
        public static extern int ExecutablePlanAssignPlanner(IntPtr plan, IntPtr planner);

        /// <summary>Marks the current task executed: the cursor moves by one, the next task not started.</summary>
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "htn_executable_plan_advance")]
        public static extern int ExecutablePlanAdvance(IntPtr plan);

        /// <summary>Marks the current task running.</summary>
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "htn_executable_plan_start_current")]
        public static extern int ExecutablePlanStartCurrent(IntPtr plan);

        /// <summary>Copies the shape and cursor of a plan.</summary>
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "htn_executable_plan_cursor")]
        public static extern int ExecutablePlanCursor(IntPtr plan, out HtnNativePlanCursor cursor);

        /// <summary>Copies every task of a plan into a caller buffer.</summary>
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "htn_executable_plan_tasks")]
        public static extern int ExecutablePlanTasks(IntPtr plan, [Out] int[] tasks, int capacity, out int count);

        /// <summary>Copies the records of a plan (absolute spans) into a caller buffer.</summary>
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "htn_executable_plan_records")]
        public static extern int ExecutablePlanRecords(IntPtr plan, [Out] HtnNativeRecord[] records, int capacity, out int count);

        /// <summary>Copies the candidate pool of a plan into a caller buffer.</summary>
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "htn_executable_plan_candidates")]
        public static extern int ExecutablePlanCandidates(IntPtr plan, [Out] int[] candidates, int capacity, out int count);

        /// <summary>Copies the remaining records (rebased spans) and their opened flags into caller buffers.</summary>
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "htn_executable_plan_remaining_records")]
        public static extern int ExecutablePlanRemainingRecords(IntPtr plan, [Out] HtnNativeRecord[] records, [Out] int[] opened, int capacity, out int count);

        /// <summary>Whether execution entered the span of a record (absolute indices); 1 or 0 in <paramref name="opened"/>.</summary>
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "htn_executable_plan_is_opened")]
        public static extern int ExecutablePlanIsOpened(IntPtr plan, ref HtnNativeRecord record, out int opened);

        /// <summary>Copies the details of the plan handle's last failure.</summary>
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "htn_executable_plan_last_error")]
        public static extern int ExecutablePlanLastError(IntPtr plan, out HtnNativeError error);

        /// <summary>Copies the message of the plan handle's last failure.</summary>
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "htn_executable_plan_last_error_message")]
        public static extern int ExecutablePlanLastErrorMessage(IntPtr plan, [Out] byte[] buffer, int capacity, out int length);

        /// <summary>Creates a validation of states of a built domain; IntPtr.Zero for a null domain or when out of memory.</summary>
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "htn_validation_create")]
        public static extern IntPtr ValidationCreate(IntPtr domain);

        /// <summary>Destroys a validation.</summary>
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "htn_validation_destroy")]
        public static extern void ValidationDestroy(IntPtr validation);

        /// <summary>Validates the remaining tasks and records of a plan from a copy of a state.</summary>
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "htn_validate_plan")]
        public static extern int ValidatePlan(IntPtr validation, IntPtr plan, IntPtr state, IntPtr context);

        /// <summary>Validates remaining tasks and rebased records with their opened flags from a copy of a state.</summary>
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "htn_validate_remaining")]
        public static extern int ValidateRemaining(
            IntPtr validation, [In] int[] tasks, int taskCount, [In] HtnNativeRecord[] records, [In] int[] opened, int recordCount, IntPtr state, IntPtr context);

        /// <summary>Returns 1 and the violation of the last validation, 0 when it found none, or an error.</summary>
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "htn_validation_violation")]
        public static extern int ValidationViolation(IntPtr validation, out HtnNativeViolation violation);

        /// <summary>Copies the failed conditions of the last violation into a caller buffer.</summary>
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "htn_validation_conditions")]
        public static extern int ValidationConditions(IntPtr validation, [Out] HtnNativeUnsatisfied[] conditions, int capacity, out int count);

        /// <summary>Copies the distinct failed keys of the last violation into a caller buffer.</summary>
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "htn_validation_keys")]
        public static extern int ValidationKeys(IntPtr validation, [Out] int[] keys, int capacity, out int count);

        /// <summary>Returns the simulated state reaching the last violation, read-only, valid until the next validation.</summary>
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "htn_validation_state")]
        public static extern IntPtr ValidationState(IntPtr validation);

        /// <summary>Copies the details of the validation's last failure.</summary>
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "htn_validation_last_error")]
        public static extern int ValidationLastError(IntPtr validation, out HtnNativeError error);

        /// <summary>Copies the message of the validation's last failure.</summary>
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "htn_validation_last_error_message")]
        public static extern int ValidationLastErrorMessage(IntPtr validation, [Out] byte[] buffer, int capacity, out int length);

        /// <summary>Creates the depth-first strategy (port order); IntPtr.Zero when out of memory.</summary>
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "htn_strategy_create_depth_first")]
        public static extern IntPtr StrategyCreateDepthFirst();

        /// <summary>Creates the random strategy over .NET's seeded System.Random algorithm; IntPtr.Zero when out of memory.</summary>
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "htn_strategy_create_random")]
        public static extern IntPtr StrategyCreateRandom(int seed);

        /// <summary>Creates a declared heuristic without scores; IntPtr.Zero when out of memory.</summary>
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "htn_strategy_create_declared_heuristic")]
        public static extern IntPtr StrategyCreateDeclaredHeuristic();

        /// <summary>Declares a constant score of a method ID.</summary>
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "htn_heuristic_add_constant")]
        public static extern int HeuristicAddConstant(IntPtr strategy, byte[] methodId, double value);

        /// <summary>Declares a score reading a numeric key.</summary>
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "htn_heuristic_add_key")]
        public static extern int HeuristicAddKey(IntPtr strategy, byte[] methodId, byte[] key);

        /// <summary>Declares a score computed by a <see cref="ScoreFunction"/>.</summary>
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "htn_heuristic_add_callback")]
        public static extern int HeuristicAddCallback(IntPtr strategy, byte[] methodId, IntPtr score, IntPtr user);

        /// <summary>Returns the number of declared scores, or an error.</summary>
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "htn_heuristic_scored_count")]
        public static extern int HeuristicScoredCount(IntPtr strategy);

        /// <summary>Copies the method ID of a declared score (declaration order).</summary>
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "htn_heuristic_scored_id_utf8")]
        public static extern int HeuristicScoredIdUtf8(IntPtr strategy, int index, [Out] byte[] buffer, int capacity, out int length);

        /// <summary>Copies the declared IDs that name no method of the domain, sorted ordinally, each NUL-terminated.</summary>
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "htn_heuristic_find_unknown_method_ids")]
        public static extern int HeuristicFindUnknownMethodIds(IntPtr strategy, IntPtr domain, [Out] byte[] buffer, int capacity, out int length, out int count);

        /// <summary>Creates a strategy that calls an <see cref="OrderFunction"/>; IntPtr.Zero when out of memory.</summary>
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "htn_strategy_create_callback")]
        public static extern IntPtr StrategyCreateCallback(byte[] name, IntPtr order, IntPtr user);

        /// <summary>Destroys a strategy.</summary>
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "htn_strategy_destroy")]
        public static extern void StrategyDestroy(IntPtr strategy);

        /// <summary>Orders the feasible methods of a compound on a state of the domain.</summary>
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "htn_strategy_order")]
        public static extern int StrategyOrder(
            IntPtr strategy, IntPtr domain, IntPtr state, int compound, [In] int[] feasible, int count, int depth, IntPtr context, [Out] int[] order);

        /// <summary>Copies the draws of a random strategy's last call, in input order.</summary>
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "htn_strategy_last_draws")]
        public static extern int StrategyLastDraws(IntPtr strategy, [Out] double[] draws, int capacity, out int count);

        /// <summary>Copies the scores of a declared heuristic's last call, in returned order.</summary>
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "htn_strategy_last_scores")]
        public static extern int StrategyLastScores(IntPtr strategy, [Out] double[] scores, int capacity, out int count);

        /// <summary>Copies the details of the strategy's last failure.</summary>
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "htn_strategy_last_error")]
        public static extern int StrategyLastError(IntPtr strategy, out HtnNativeError error);

        /// <summary>Copies the message of the strategy's last failure.</summary>
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "htn_strategy_last_error_message")]
        public static extern int StrategyLastErrorMessage(IntPtr strategy, [Out] byte[] buffer, int capacity, out int length);

        /// <summary>Creates a planning cost recorder; IntPtr.Zero when out of memory.</summary>
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "htn_cost_recorder_create")]
        public static extern IntPtr CostRecorderCreate();

        /// <summary>Destroys a cost recorder, detaching it from every planner.</summary>
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "htn_cost_recorder_destroy")]
        public static extern void CostRecorderDestroy(IntPtr recorder);

        /// <summary>Attaches a cost recorder to a planner; the attachment id goes to <paramref name="attachment"/>.</summary>
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "htn_cost_recorder_attach")]
        public static extern int CostRecorderAttach(IntPtr recorder, IntPtr planner, out long attachment);

        /// <summary>Removes an attachment; a no-op for an id that is gone.</summary>
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "htn_cost_recorder_detach")]
        public static extern int CostRecorderDetach(IntPtr recorder, long attachment);

        /// <summary>Forgets everything a cost recorder recorded.</summary>
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "htn_cost_recorder_reset")]
        public static extern int CostRecorderReset(IntPtr recorder);

        /// <summary>Copies the cost a recorder summed so far.</summary>
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "htn_cost_recorder_snapshot")]
        public static extern int CostRecorderSnapshot(IntPtr recorder, out HtnNativePlanningCost cost);

        /// <summary>Copies the C# core's text of a planning cost.</summary>
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "htn_planning_cost_text_utf8")]
        public static extern int PlanningCostTextUtf8(ref HtnNativePlanningCost cost, [Out] byte[] buffer, int capacity, out int length);

        /// <summary>Creates an empty action registry (ABI 8); IntPtr.Zero when out of memory.</summary>
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "htn_actions_create")]
        public static extern IntPtr ActionsCreate();

        /// <summary>Destroys an action registry.</summary>
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "htn_actions_destroy")]
        public static extern void ActionsDestroy(IntPtr actions);

        /// <summary>Registers an action callback under an ID; its index goes to <paramref name="index"/>.</summary>
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "htn_actions_add")]
        public static extern int ActionsAdd(IntPtr actions, byte[] actionId, IntPtr action, IntPtr user, out int index);

        /// <summary>Number of registered action IDs, or an error.</summary>
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "htn_actions_count")]
        public static extern int ActionsCount(IntPtr actions);

        /// <summary>The index of an action ID, -1 when it is not registered, or an error below -1.</summary>
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "htn_actions_find")]
        public static extern int ActionsFind(IntPtr actions, byte[] actionId);

        /// <summary>Copies the details of the registry's last failure.</summary>
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "htn_actions_last_error")]
        public static extern int ActionsLastError(IntPtr actions, out HtnNativeError error);

        /// <summary>Copies the message of the registry's last failure.</summary>
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "htn_actions_last_error_message")]
        public static extern int ActionsLastErrorMessage(IntPtr actions, [Out] byte[] buffer, int capacity, out int length);

        /// <summary>Creates an agent copying its roots; on failure the details and the core message are copied out.</summary>
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "htn_agent_create")]
        public static extern int AgentCreate(
            byte[] id,
            IntPtr planner,
            IntPtr actions,
            IntPtr blackboard,
            [In] HtnNativeTaskRef[] roots,
            int rootCount,
            ref HtnNativeAgentOptions options,
            IntPtr context,
            out IntPtr agent,
            out HtnNativeError error,
            [Out] byte[] message,
            int capacity,
            out int length);

        /// <summary>Disposes and frees an agent.</summary>
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "htn_agent_destroy")]
        public static extern void AgentDestroy(IntPtr agent);

        /// <summary>Aborts the running action, empties the plan, leaves the queue and releases the listeners.</summary>
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "htn_agent_dispose")]
        public static extern int AgentDispose(IntPtr agent);

        /// <summary>Runs one agent tick; the result is read with <see cref="AgentResult"/>.</summary>
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "htn_agent_tick")]
        public static extern int AgentTick(IntPtr agent);

        /// <summary>Copies the view of the last tick's result.</summary>
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "htn_agent_result")]
        public static extern int AgentResult(IntPtr agent, out HtnNativeTickResult result);

        /// <summary>Copies what the agent reports about itself.</summary>
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "htn_agent_get_info")]
        public static extern int AgentGetInfo(IntPtr agent, out HtnNativeAgentInfo info);

        /// <summary>Replaces the value of a plan handle of the agent's domain with the agent's current plan.</summary>
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "htn_agent_plan")]
        public static extern int AgentPlan(IntPtr agent, IntPtr plan);

        /// <summary>Copies the agent's roots into a caller buffer.</summary>
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "htn_agent_roots")]
        public static extern int AgentRoots(IntPtr agent, [Out] HtnNativeTaskRef[] roots, int capacity, out int count);

        /// <summary>Replaces the agent's roots; the next tick aborts the running action and replans.</summary>
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "htn_agent_set_roots")]
        public static extern int AgentSetRoots(IntPtr agent, [In] HtnNativeTaskRef[] roots, int rootCount);

        /// <summary>Asks for a replan on the next tick and clears a stop.</summary>
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "htn_agent_request_replan")]
        public static extern int AgentRequestReplan(IntPtr agent);

        /// <summary>Clears a stop; the next tick replans.</summary>
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "htn_agent_resume")]
        public static extern int AgentResume(IntPtr agent);

        /// <summary>Writes the authority read when the options name no authority function.</summary>
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "htn_agent_set_authority")]
        public static extern int AgentSetAuthority(IntPtr agent, int hasAuthority);

        /// <summary>Counts a change of the engine's blackboard that the native state cannot hold.</summary>
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "htn_agent_note_external_change")]
        public static extern int AgentNoteExternalChange(IntPtr agent);

        /// <summary>Writes the facts of a channel into the blackboard; <paramref name="keys"/> (UTF-8 pointers) filters them, a count of -1 accepts every key.</summary>
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "htn_agent_listen")]
        public static extern int AgentListen(IntPtr agent, IntPtr channel, [In] IntPtr[] keys, int keyCount, out long listener);

        /// <summary>Stops one listener; a no-op for an id that is gone.</summary>
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "htn_agent_stop_listening")]
        public static extern int AgentStopListening(IntPtr agent, long listener);

        /// <summary>Subscribes a handler to an agent event; the subscription id goes to <paramref name="subscription"/>.</summary>
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "htn_agent_subscribe")]
        public static extern int AgentSubscribe(IntPtr agent, int kind, IntPtr handler, IntPtr user, out long subscription);

        /// <summary>Removes an agent event subscription; a no-op for an id that is gone.</summary>
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "htn_agent_unsubscribe")]
        public static extern int AgentUnsubscribe(IntPtr agent, long subscription);

        /// <summary>Copies the details of the agent's last failure.</summary>
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "htn_agent_last_error")]
        public static extern int AgentLastError(IntPtr agent, out HtnNativeError error);

        /// <summary>Copies the message of the agent's last failure.</summary>
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "htn_agent_last_error_message")]
        public static extern int AgentLastErrorMessage(IntPtr agent, [Out] byte[] buffer, int capacity, out int length);

        /// <summary>Creates a shared fact channel; IntPtr.Zero when out of memory.</summary>
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "htn_channel_create")]
        public static extern IntPtr ChannelCreate();

        /// <summary>Destroys a shared fact channel.</summary>
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "htn_channel_destroy")]
        public static extern void ChannelDestroy(IntPtr channel);

        /// <summary>Publishes a fact to every subscriber; a String value travels as <paramref name="text"/>.</summary>
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "htn_channel_raise")]
        public static extern int ChannelRaise(IntPtr channel, byte[] key, ref HtnNativeValue value, byte[] text, IntPtr context);

        /// <summary>Subscribes a handler to the fact-raised event.</summary>
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "htn_channel_subscribe")]
        public static extern int ChannelSubscribe(IntPtr channel, int kind, IntPtr handler, IntPtr user, out long subscription);

        /// <summary>Removes a channel subscription; a no-op for an id that is gone.</summary>
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "htn_channel_unsubscribe")]
        public static extern int ChannelUnsubscribe(IntPtr channel, long subscription);

        /// <summary>Copies the details of the channel's last failure.</summary>
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "htn_channel_last_error")]
        public static extern int ChannelLastError(IntPtr channel, out HtnNativeError error);

        /// <summary>Copies the message of the channel's last failure.</summary>
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "htn_channel_last_error_message")]
        public static extern int ChannelLastErrorMessage(IntPtr channel, [Out] byte[] buffer, int capacity, out int length);

        /// <summary>Creates a planning queue; IntPtr.Zero for an argument out of range or when out of memory.</summary>
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "htn_queue_create")]
        public static extern IntPtr QueueCreate(int maxPlansPerFrame, double maxMillisecondsPerFrame, IntPtr clock, IntPtr clockUser);

        /// <summary>Destroys a planning queue; its agents plan immediately from then on.</summary>
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "htn_queue_destroy")]
        public static extern void QueueDestroy(IntPtr queue);

        /// <summary>Builds plans for waiting agents within the budget; the number built goes to <paramref name="built"/>.</summary>
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "htn_queue_process_frame")]
        public static extern int QueueProcessFrame(IntPtr queue, out int built);

        /// <summary>Number of agents waiting, or an error.</summary>
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "htn_queue_pending_count")]
        public static extern int QueuePendingCount(IntPtr queue);

        /// <summary>1 when the agent is waiting in the queue, 0 otherwise, or an error.</summary>
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "htn_queue_is_queued")]
        public static extern int QueueIsQueued(IntPtr queue, IntPtr agent);

        /// <summary>The agent whose planning failed in the last frame, or IntPtr.Zero.</summary>
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "htn_queue_failed_agent")]
        public static extern IntPtr QueueFailedAgent(IntPtr queue);

        /// <summary>Subscribes a handler to the frame-processed event.</summary>
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "htn_queue_subscribe")]
        public static extern int QueueSubscribe(IntPtr queue, int kind, IntPtr handler, IntPtr user, out long subscription);

        /// <summary>Removes a queue subscription; a no-op for an id that is gone.</summary>
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "htn_queue_unsubscribe")]
        public static extern int QueueUnsubscribe(IntPtr queue, long subscription);

        /// <summary>Copies the details of the queue's last failure.</summary>
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "htn_queue_last_error")]
        public static extern int QueueLastError(IntPtr queue, out HtnNativeError error);

        /// <summary>Copies the message of the queue's last failure.</summary>
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "htn_queue_last_error_message")]
        public static extern int QueueLastErrorMessage(IntPtr queue, [Out] byte[] buffer, int capacity, out int length);
    }
}
