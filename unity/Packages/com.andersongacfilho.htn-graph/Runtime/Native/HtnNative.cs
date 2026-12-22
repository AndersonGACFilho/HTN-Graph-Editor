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
        public const int AbiVersion = 3;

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

        /// <summary>Returns the ABI version of the loaded library.</summary>
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "htn_abi_version")]
        public static extern int GetAbiVersion();

        /// <summary>Creates an empty, unfrozen domain; IntPtr.Zero when out of memory.</summary>
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "htn_domain_create")]
        public static extern IntPtr DomainCreate();

        /// <summary>Destroys a domain; states and planners made from it must be destroyed first.</summary>
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "htn_domain_destroy")]
        public static extern void DomainDestroy(IntPtr domain);

        /// <summary>Interns a world state key name.</summary>
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "htn_domain_intern_key")]
        public static extern int DomainInternKey(IntPtr domain, byte[] name, out int key);

        /// <summary>Interns a String literal; ids are 0 to N-1 in interning order.</summary>
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "htn_domain_intern_string")]
        public static extern int DomainInternString(IntPtr domain, byte[] text, out int id);

        /// <summary>Adds a primitive task.</summary>
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "htn_domain_add_primitive")]
        public static extern int DomainAddPrimitive(IntPtr domain, byte[] id, out int task);

        /// <summary>Adds a compound task.</summary>
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "htn_domain_add_compound")]
        public static extern int DomainAddCompound(IntPtr domain, byte[] id, out int task);

        /// <summary>Adds a method (ID <c>compound.method</c>) to a compound task.</summary>
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "htn_domain_add_method")]
        public static extern int DomainAddMethod(IntPtr domain, int compound, byte[] id, out int method);

        /// <summary>
        /// Adds a data constraint to the domain's library: the conditions checked in order (the first
        /// failure wins), then the name, then its uniqueness; nothing is added on failure.
        /// </summary>
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "htn_domain_add_constraint")]
        public static extern int DomainAddConstraint(
            IntPtr domain, byte[] name, [In] HtnNativeCondition[] conditions, int count, out int constraint);

        /// <summary>
        /// Adds a free-logic constraint evaluated by <paramref name="check"/>; <paramref name="origin"/> is the
        /// source file of a lambda or the full type name of a class (<paramref name="originKind"/> 0 or 1).
        /// </summary>
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "htn_domain_add_constraint_callback")]
        public static extern int DomainAddConstraintCallback(
            IntPtr domain, byte[] name, int originKind, byte[] origin, int sourceLine, IntPtr check, IntPtr user, out int constraint);

        /// <summary>Adds a data effect set: the effects checked in order, then the name, the type and its uniqueness.</summary>
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "htn_domain_add_effect_set")]
        public static extern int DomainAddEffectSet(
            IntPtr domain, byte[] name, int type, [In] HtnNativeEffect[] effects, int count, out int effectSet);

        /// <summary>Adds a free-logic effect set applied by <paramref name="apply"/>.</summary>
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "htn_domain_add_effect_set_callback")]
        public static extern int DomainAddEffectSetCallback(
            IntPtr domain, byte[] name, int type, int originKind, byte[] origin, int sourceLine, IntPtr apply, IntPtr user, out int effectSet);

        /// <summary>Appends a precondition constraint, by reference, to a primitive.</summary>
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "htn_primitive_add_constraint")]
        public static extern int PrimitiveAddConstraint(IntPtr domain, int primitive, int constraint);

        /// <summary>Appends an effect set, by reference, to a primitive.</summary>
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "htn_primitive_add_effect_set")]
        public static extern int PrimitiveAddEffectSet(IntPtr domain, int primitive, int effectSet);

        /// <summary>Appends a precondition constraint, by reference, to a method.</summary>
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "htn_method_add_constraint")]
        public static extern int MethodAddConstraint(IntPtr domain, int method, int constraint);

        /// <summary>Appends a subtask reference to a method.</summary>
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "htn_method_add_subtask")]
        public static extern int MethodAddSubtask(IntPtr domain, int method, int task);

        /// <summary>Copies the details of the domain's last failure.</summary>
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "htn_domain_last_error")]
        public static extern int DomainLastError(IntPtr domain, out HtnNativeError error);

        /// <summary>Copies the message of the domain's last failure (UTF-8, without terminator in the length).</summary>
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "htn_domain_last_error_message")]
        public static extern int DomainLastErrorMessage(IntPtr domain, [Out] byte[] buffer, int capacity, out int length);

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

        /// <summary>Creates a state with every key missing; freezes the domain.</summary>
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "htn_state_create")]
        public static extern IntPtr StateCreate(IntPtr domain);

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

        /// <summary>Creates a planner with a depth limit in [1, 1024]; freezes the domain.</summary>
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "htn_planner_create")]
        public static extern IntPtr PlannerCreate(IntPtr domain, int maxDepth);

        /// <summary>Destroys a planner.</summary>
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "htn_planner_destroy")]
        public static extern void PlannerDestroy(IntPtr planner);

        /// <summary>Plans the first <paramref name="rootCount"/> roots from a copy of the state.</summary>
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "htn_plan")]
        public static extern int Plan(IntPtr planner, IntPtr state, int[] roots, int rootCount, IntPtr context);

        /// <summary>Copies the last plan's primitive task ids into a caller buffer.</summary>
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "htn_planner_tasks")]
        public static extern int PlannerTasks(IntPtr planner, [Out] int[] tasks, int capacity, out int count);

        /// <summary>Copies the last plan's decomposition records into a caller buffer.</summary>
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "htn_planner_records")]
        public static extern int PlannerRecords(IntPtr planner, [Out] HtnNativeRecord[] records, int capacity, out int count);

        /// <summary>Returns the number of roots the last plan call planned.</summary>
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "htn_planner_planned_roots")]
        public static extern int PlannerPlannedRoots(IntPtr planner);

        /// <summary>Copies the details of the planner's last failure.</summary>
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "htn_planner_last_error")]
        public static extern int PlannerLastError(IntPtr planner, out HtnNativeError error);

        /// <summary>Copies the message of the planner's last failure.</summary>
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "htn_planner_last_error_message")]
        public static extern int PlannerLastErrorMessage(IntPtr planner, [Out] byte[] buffer, int capacity, out int length);
    }
}
