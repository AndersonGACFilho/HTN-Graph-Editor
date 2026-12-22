namespace HtnGraph.Native
{
    using System;
    using System.Runtime.InteropServices;
    using AOT;

    /// <summary>
    /// The one static entry point native code calls for managed free logic. Static, with
    /// <c>[MonoPInvokeCallback]</c>, so it works on Mono and IL2CPP alike; no exception escapes it.
    /// </summary>
    internal static class FreeLogicCallbacks
    {
        /// <summary>Returned to native code when the managed check threw.</summary>
        public const int Failed = -1;

        private static readonly HtnNative.CheckFunction Callback = Check;

        /// <summary>Native function pointer of <see cref="Check"/>, valid for the process lifetime.</summary>
        public static readonly IntPtr Pointer = Marshal.GetFunctionPointerForDelegate(Callback);

        [MonoPInvokeCallback(typeof(HtnNative.CheckFunction))]
        private static int Check(IntPtr state, IntPtr user, IntPtr context)
        {
            try
            {
                var registration = (FreeLogicRegistration)GCHandle.FromIntPtr(user).Target;
                return registration.Check(new NativeStateView(state)) ? 1 : 0;
            }
            catch (Exception exception)
            {
                Report(context, exception);
                return Failed;
            }
        }

        private static void Report(IntPtr context, Exception exception)
        {
            try
            {
                if (context != IntPtr.Zero && GCHandle.FromIntPtr(context).Target is PlanCallSink sink)
                {
                    sink.Capture(exception);
                }
            }
            catch (InvalidOperationException)
            {
                // A context that is not a live GCHandle cannot receive the exception; the planner
                // still reports HTN_ERR_CALLBACK.
            }
        }
    }
}
