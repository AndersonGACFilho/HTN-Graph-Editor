namespace HtnGraph.Native
{
    using System;
    using System.Runtime.InteropServices;
    using AOT;

    /// <summary>
    /// The static entry point native code calls for planner events (ABI 6). Static, with
    /// <c>[MonoPInvokeCallback]</c>, so it works on Mono and IL2CPP alike; no exception escapes it: a caught
    /// exception goes to the sink the call context names, the plan call is aborted, and the exception is
    /// rethrown after the native call returns.
    /// </summary>
    internal static class PlannerEventCallbacks
    {
        private static readonly HtnNative.EventFunction RaiseCallback = Raise;

        /// <summary>Native function pointer of <see cref="Raise"/>, valid for the process lifetime.</summary>
        public static readonly IntPtr RaisePointer = Marshal.GetFunctionPointerForDelegate(RaiseCallback);

        [MonoPInvokeCallback(typeof(HtnNative.EventFunction))]
        private static int Raise(int kind, IntPtr payload, IntPtr user, IntPtr context)
        {
            try
            {
                var bridge = (PlannerEventBridge)GCHandle.FromIntPtr(user).Target;

                // During a NativeCoreAgent call the handlers see, and may write, the agent's C# blackboard.
                var agent = AgentCallbacks.AgentOf(context);
                agent?.EnterCallback();
                try
                {
                    bridge.Raise(kind, payload);
                }
                finally
                {
                    agent?.ExitCallback();
                }

                return 0;
            }
            catch (Exception exception)
            {
                FreeLogicCallbacks.Report(context, exception);
                return FreeLogicCallbacks.Failed;
            }
        }
    }
}
