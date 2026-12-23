namespace HtnGraph.Native
{
    using System;
    using System.Runtime.InteropServices;
    using AOT;

    /// <summary>
    /// The static entry points native code calls for managed free logic (constraints and effect
    /// sets). Static, with <c>[MonoPInvokeCallback]</c>, so they work on Mono and IL2CPP alike; no
    /// exception escapes them: a caught exception goes to the sink the call context names and is
    /// rethrown after the native call returns.
    /// </summary>
    internal static class FreeLogicCallbacks
    {
        /// <summary>Returned to native code when the managed check threw.</summary>
        public const int Failed = -1;

        private static readonly HtnNative.CheckFunction Callback = Check;

        private static readonly HtnNative.ApplyFunction ApplyCallback = Apply;

        /// <summary>Native function pointer of <see cref="Check"/>, valid for the process lifetime.</summary>
        public static readonly IntPtr Pointer = Marshal.GetFunctionPointerForDelegate(Callback);

        /// <summary>Native function pointer of <see cref="Apply"/>, valid for the process lifetime.</summary>
        public static readonly IntPtr ApplyPointer = Marshal.GetFunctionPointerForDelegate(ApplyCallback);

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

        [MonoPInvokeCallback(typeof(HtnNative.ApplyFunction))]
        private static int Apply(IntPtr state, IntPtr user, IntPtr context)
        {
            try
            {
                ((EffectLogicRegistration)GCHandle.FromIntPtr(user).Target).Apply(state);
                return 0;
            }
            catch (Exception exception)
            {
                Report(context, exception);
                return Failed;
            }
        }

        /// <summary>Stores an exception in the sink the call context names, if any.</summary>
        internal static void Report(IntPtr context, Exception exception)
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
                // A context that is not a live GCHandle cannot receive the exception; the native
                // call still reports HTN_ERR_CALLBACK.
            }
        }
    }
}
