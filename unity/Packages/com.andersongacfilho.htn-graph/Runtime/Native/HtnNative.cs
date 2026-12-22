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
        public const int AbiVersion = 2;

        /// <summary>Default planner depth limit, as in the C# core.</summary>
        public const int DefaultMaxDepth = 64;

#if (UNITY_WEBGL || UNITY_IOS) && !UNITY_EDITOR
        private const string Library = "__Internal";
#else
        private const string Library = "htncore";
#endif

        /// <summary>
        /// Free-logic precondition called by the native planner: 1 satisfied, 0 not satisfied, a
        /// negative value to abort planning. It must never let an exception escape.
        /// </summary>
        /// <param name="state">The planner's simulated state, readable with <see cref="StateGet"/>.</param>
        /// <param name="user">The pointer registered with <see cref="MethodAddCallback"/>.</param>
        /// <param name="context">The pointer passed to <see cref="Plan"/>.</param>
        /// <returns>1, 0, or a negative failure code.</returns>
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        public delegate int CheckFunction(IntPtr state, IntPtr user, IntPtr context);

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

        /// <summary>Appends a precondition to a primitive.</summary>
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "htn_primitive_add_condition")]
        public static extern int PrimitiveAddCondition(
            IntPtr domain, int primitive, int key, int op, ref HtnNativeValue value);

        /// <summary>Appends an effect to a primitive; <paramref name="defaultValue"/> may be IntPtr.Zero.</summary>
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "htn_primitive_add_effect")]
        public static extern int PrimitiveAddEffect(
            IntPtr domain, int primitive, int key, int op, ref HtnNativeValue operand, IntPtr defaultValue);

        /// <summary>Appends an effect with a default for arithmetic on a missing key.</summary>
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "htn_primitive_add_effect")]
        public static extern int PrimitiveAddEffectWithDefault(
            IntPtr domain, int primitive, int key, int op, ref HtnNativeValue operand, ref HtnNativeValue defaultValue);

        /// <summary>Appends a data precondition to a method.</summary>
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "htn_method_add_condition")]
        public static extern int MethodAddCondition(
            IntPtr domain, int method, int key, int op, ref HtnNativeValue value);

        /// <summary>Appends a free-logic precondition (a function pointer and its user pointer) to a method.</summary>
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "htn_method_add_callback")]
        public static extern int MethodAddCallback(IntPtr domain, int method, IntPtr check, IntPtr user);

        /// <summary>Appends a subtask reference to a method.</summary>
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "htn_method_add_subtask")]
        public static extern int MethodAddSubtask(IntPtr domain, int method, int task);

        /// <summary>Copies the details of the domain's last failure.</summary>
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "htn_domain_last_error")]
        public static extern int DomainLastError(IntPtr domain, out HtnNativeError error);

        /// <summary>Copies the message of the domain's last failure (UTF-8, without terminator in the length).</summary>
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "htn_domain_last_error_message")]
        public static extern int DomainLastErrorMessage(IntPtr domain, [Out] byte[] buffer, int capacity, out int length);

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
