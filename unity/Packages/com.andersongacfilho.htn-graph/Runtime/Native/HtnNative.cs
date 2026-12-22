namespace HtnGraph.Native
{
    using System;
    using System.Runtime.InteropServices;

    /// <summary>
    /// P/Invoke bindings of the native core's C ABI (<c>native/capi/include/htn/htn.h</c>). Every
    /// parameter is blittable; strings are null-terminated UTF-8 byte arrays.
    /// </summary>
    public static class HtnNative
    {
        /// <summary>The ABI version these bindings were written for (<c>HTN_ABI_VERSION</c>).</summary>
        public const int AbiVersion = 1;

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

        /// <summary>Creates a state with every key missing; freezes the domain.</summary>
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "htn_state_create")]
        public static extern IntPtr StateCreate(IntPtr domain);

        /// <summary>Destroys a state.</summary>
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "htn_state_destroy")]
        public static extern void StateDestroy(IntPtr state);

        /// <summary>Writes a value.</summary>
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "htn_state_set")]
        public static extern int StateSet(IntPtr state, int key, ref HtnNativeValue value);

        /// <summary>Reads a value: 1 present, 0 missing, or a negative status.</summary>
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "htn_state_get")]
        public static extern int StateGet(IntPtr state, int key, out HtnNativeValue value);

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
    }
}
