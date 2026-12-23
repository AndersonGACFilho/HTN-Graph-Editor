namespace HtnGraph.Native
{
    using System;
    using System.Runtime.InteropServices;
    using AOT;

    /// <summary>
    /// The static entry points native code calls for agents, shared fact channels and planning queues (ABI 8):
    /// actions, the goal, the authority, the agent events, the fact-raised and frame-processed events and the
    /// queue clock. Static, with <c>[MonoPInvokeCallback]</c>, so they work on Mono and IL2CPP alike; no exception
    /// escapes them: a caught exception goes to the sink the call context (or, where the core gives no context,
    /// the registration) names, the native call fails, and the wrapper rethrows the exception after it returns.
    /// </summary>
    internal static class AgentCallbacks
    {
        private static readonly HtnNative.ActionFunction ActionCallback = Act;

        private static readonly HtnNative.CheckFunction GoalCallback = Goal;

        private static readonly HtnNative.AuthorityFunction AuthorityCallback = Authority;

        private static readonly HtnNative.EventFunction EventCallback = Raise;

        private static readonly HtnNative.EventFunction FactCallback = Fact;

        private static readonly HtnNative.EventFunction FrameCallback = Frame;

        private static readonly HtnNative.ClockFunction ClockCallback = Clock;

        /// <summary>Native function pointer of <see cref="Act"/>, valid for the process lifetime.</summary>
        public static readonly IntPtr ActionPointer = Marshal.GetFunctionPointerForDelegate(ActionCallback);

        /// <summary>Native function pointer of <see cref="Goal"/>, valid for the process lifetime.</summary>
        public static readonly IntPtr GoalPointer = Marshal.GetFunctionPointerForDelegate(GoalCallback);

        /// <summary>Native function pointer of <see cref="Authority"/>, valid for the process lifetime.</summary>
        public static readonly IntPtr AuthorityPointer = Marshal.GetFunctionPointerForDelegate(AuthorityCallback);

        /// <summary>Native function pointer of <see cref="Raise"/> (agent events), valid for the process lifetime.</summary>
        public static readonly IntPtr EventPointer = Marshal.GetFunctionPointerForDelegate(EventCallback);

        /// <summary>Native function pointer of <see cref="Fact"/> (fact raised), valid for the process lifetime.</summary>
        public static readonly IntPtr FactPointer = Marshal.GetFunctionPointerForDelegate(FactCallback);

        /// <summary>Native function pointer of <see cref="Frame"/> (frame processed), valid for the process lifetime.</summary>
        public static readonly IntPtr FramePointer = Marshal.GetFunctionPointerForDelegate(FrameCallback);

        /// <summary>Native function pointer of <see cref="Clock"/>, valid for the process lifetime.</summary>
        public static readonly IntPtr ClockPointer = Marshal.GetFunctionPointerForDelegate(ClockCallback);

        /// <summary>The agent whose call context <paramref name="context"/> is, or null.</summary>
        internal static NativeCoreAgent AgentOf(IntPtr context)
        {
            return context == IntPtr.Zero ? null : (GCHandle.FromIntPtr(context).Target as PlanCallSink)?.Owner as NativeCoreAgent;
        }

        [MonoPInvokeCallback(typeof(HtnNative.ActionFunction))]
        private static int Act(ref HtnNativeActionCall call, IntPtr user, IntPtr context, out int status)
        {
            status = 0;
            try
            {
                status = AgentOf(context).RunAction(ref call);
                return 0;
            }
            catch (Exception exception)
            {
                FreeLogicCallbacks.Report(context, exception);
                return FreeLogicCallbacks.Failed;
            }
        }

        [MonoPInvokeCallback(typeof(HtnNative.CheckFunction))]
        private static int Goal(IntPtr state, IntPtr user, IntPtr context)
        {
            try
            {
                return AgentOf(context).EvaluateGoal() ? 1 : 0;
            }
            catch (Exception exception)
            {
                FreeLogicCallbacks.Report(context, exception);
                return FreeLogicCallbacks.Failed;
            }
        }

        [MonoPInvokeCallback(typeof(HtnNative.AuthorityFunction))]
        private static int Authority(IntPtr user, IntPtr context)
        {
            try
            {
                return AgentOf(context).ReadAuthority() ? 1 : 0;
            }
            catch (Exception exception)
            {
                FreeLogicCallbacks.Report(context, exception);
                return FreeLogicCallbacks.Failed;
            }
        }

        [MonoPInvokeCallback(typeof(HtnNative.EventFunction))]
        private static int Raise(int kind, IntPtr payload, IntPtr user, IntPtr context)
        {
            try
            {
                AgentOf(context).RaiseEvent(kind, payload);
                return 0;
            }
            catch (Exception exception)
            {
                FreeLogicCallbacks.Report(context, exception);
                return FreeLogicCallbacks.Failed;
            }
        }

        [MonoPInvokeCallback(typeof(HtnNative.EventFunction))]
        private static int Fact(int kind, IntPtr payload, IntPtr user, IntPtr context)
        {
            try
            {
                ((NativeSharedFactChannel)GCHandle.FromIntPtr(user).Target).OnFactRaised();
                return 0;
            }
            catch (Exception exception)
            {
                FreeLogicCallbacks.Report(context, exception);
                return FreeLogicCallbacks.Failed;
            }
        }

        [MonoPInvokeCallback(typeof(HtnNative.EventFunction))]
        private static int Frame(int kind, IntPtr payload, IntPtr user, IntPtr context)
        {
            NativePlanningQueue queue = null;
            try
            {
                // The core gives frame handlers no context: the queue's own sink receives the exception.
                queue = (NativePlanningQueue)GCHandle.FromIntPtr(user).Target;
                queue.OnFrameProcessed(Marshal.PtrToStructure<HtnNativeQueueFrame>(payload));
                return 0;
            }
            catch (Exception exception)
            {
                queue?.Capture(exception);
                return FreeLogicCallbacks.Failed;
            }
        }

        [MonoPInvokeCallback(typeof(HtnNative.ClockFunction))]
        private static long Clock(IntPtr user)
        {
            NativePlanningQueue queue = null;
            try
            {
                queue = (NativePlanningQueue)GCHandle.FromIntPtr(user).Target;
                return queue.Now();
            }
            catch (Exception exception)
            {
                // A clock cannot fail a native call: the queue rethrows the exception once the frame returns.
                queue?.Capture(exception);
                return 0;
            }
        }
    }
}
