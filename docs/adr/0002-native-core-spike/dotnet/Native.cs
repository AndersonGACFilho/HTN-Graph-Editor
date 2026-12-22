namespace SpikeBench
{
    using System;
    using System.Runtime.InteropServices;

    /// <summary>Blittable mirror of htn_value (16 bytes).</summary>
    [StructLayout(LayoutKind.Explicit, Size = 16)]
    public struct HtnValue
    {
        [FieldOffset(0)] public int Kind;
        [FieldOffset(8)] public long I;
        [FieldOffset(8)] public double F;

        public static HtnValue Bool(bool b) => new HtnValue { Kind = 0, I = b ? 1 : 0 };
    }

    /// <summary>Same layout as BoolCheck in bench_native.cpp; lives in unmanaged memory.</summary>
    [StructLayout(LayoutKind.Sequential)]
    public unsafe struct BoolCheck
    {
        public int Count;
        public fixed int Keys[3];
        public fixed int Expected[3];
        public int Pad;
        public long Calls;
    }

    /// <summary>The C ABI of libhtnspike. Only blittable parameters, so no marshalling stubs on the hot path.</summary>
    public static unsafe class Native
    {
        private const string Lib = "htnspike";

        [DllImport(Lib, CallingConvention = CallingConvention.Cdecl)] public static extern IntPtr htn_domain_create();
        [DllImport(Lib, CallingConvention = CallingConvention.Cdecl)] public static extern void htn_domain_destroy(IntPtr domain);
        [DllImport(Lib, CallingConvention = CallingConvention.Cdecl)] public static extern int htn_intern_key(IntPtr domain, byte* key);
        [DllImport(Lib, CallingConvention = CallingConvention.Cdecl)] public static extern int htn_add_primitive(IntPtr domain, byte* id);
        [DllImport(Lib, CallingConvention = CallingConvention.Cdecl)] public static extern int htn_add_compound(IntPtr domain, byte* id);
        [DllImport(Lib, CallingConvention = CallingConvention.Cdecl)] public static extern int htn_add_method(IntPtr domain, int compound, byte* id);
        [DllImport(Lib, CallingConvention = CallingConvention.Cdecl)] public static extern int htn_primitive_add_condition(IntPtr domain, int primitive, int key, int op, HtnValue value);
        [DllImport(Lib, CallingConvention = CallingConvention.Cdecl)] public static extern int htn_primitive_add_effect(IntPtr domain, int primitive, int key, int op, HtnValue value);
        [DllImport(Lib, CallingConvention = CallingConvention.Cdecl)] public static extern int htn_method_add_condition(IntPtr domain, int method, int key, int op, HtnValue value);
        [DllImport(Lib, CallingConvention = CallingConvention.Cdecl)] public static extern int htn_method_add_callback_condition(IntPtr domain, int method, delegate* unmanaged[Cdecl]<IntPtr, IntPtr, int> check, IntPtr user);
        [DllImport(Lib, CallingConvention = CallingConvention.Cdecl)] public static extern int htn_method_add_subtask(IntPtr domain, int method, int task);
        [DllImport(Lib, CallingConvention = CallingConvention.Cdecl)] public static extern IntPtr htn_state_create(IntPtr domain);
        [DllImport(Lib, CallingConvention = CallingConvention.Cdecl)] public static extern void htn_state_destroy(IntPtr state);
        [DllImport(Lib, CallingConvention = CallingConvention.Cdecl)] public static extern int htn_state_set(IntPtr state, int key, HtnValue value);
        [DllImport(Lib, CallingConvention = CallingConvention.Cdecl)] public static extern int htn_state_get_bool(IntPtr state, int key, int* value);
        [DllImport(Lib, CallingConvention = CallingConvention.Cdecl)] public static extern IntPtr htn_planner_create(IntPtr domain, int maxDepth);
        [DllImport(Lib, CallingConvention = CallingConvention.Cdecl)] public static extern void htn_planner_destroy(IntPtr planner);
        [DllImport(Lib, CallingConvention = CallingConvention.Cdecl)] public static extern int htn_plan(IntPtr planner, IntPtr state, int* roots, int rootCount, int* outTaskIds, int capacity, int* outCount);
        [DllImport(Lib, CallingConvention = CallingConvention.Cdecl)] public static extern int htn_noop(int x);
        [DllImport(Lib, CallingConvention = CallingConvention.Cdecl)] public static extern int htn_call_check(delegate* unmanaged[Cdecl]<IntPtr, IntPtr, int> check, IntPtr state, IntPtr user, int times);

        /// <summary>Calls a native function taking a UTF-8 id (build time only, never on the hot path).</summary>
        public static int WithUtf8(string text, Func<IntPtr, int> call)
        {
            var bytes = new byte[System.Text.Encoding.UTF8.GetByteCount(text) + 1];
            System.Text.Encoding.UTF8.GetBytes(text, 0, text.Length, bytes, 0);
            fixed (byte* p = bytes)
            {
                return call((IntPtr)p);
            }
        }
    }
}
