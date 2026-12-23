namespace HtnGraph.Native
{
    using System;
    using System.Runtime.InteropServices;
    using AOT;

    /// <summary>
    /// The static entry points native code calls for managed method scores and managed strategies. Static,
    /// with <c>[MonoPInvokeCallback]</c>, so they work on Mono and IL2CPP alike; no exception escapes them:
    /// a caught exception goes to the sink the call context names and is rethrown after the native call
    /// returns.
    /// </summary>
    internal static class StrategyCallbacks
    {
        private static readonly HtnNative.ScoreFunction ScoreCallback = Score;

        private static readonly HtnNative.OrderFunction OrderCallback = Order;

        /// <summary>Native function pointer of <see cref="Score"/>, valid for the process lifetime.</summary>
        public static readonly IntPtr ScorePointer = Marshal.GetFunctionPointerForDelegate(ScoreCallback);

        /// <summary>Native function pointer of <see cref="Order"/>, valid for the process lifetime.</summary>
        public static readonly IntPtr OrderPointer = Marshal.GetFunctionPointerForDelegate(OrderCallback);

        [MonoPInvokeCallback(typeof(HtnNative.ScoreFunction))]
        private static int Score(IntPtr state, IntPtr user, IntPtr context, out double score)
        {
            score = 0;
            try
            {
                var registration = (ScoreRegistration)GCHandle.FromIntPtr(user).Target;
                score = registration.Evaluate(DomainOf(context), state, SinkOf(context)?.Outside);
                return 0;
            }
            catch (Exception exception)
            {
                FreeLogicCallbacks.Report(context, exception);
                return FreeLogicCallbacks.Failed;
            }
        }

        [MonoPInvokeCallback(typeof(HtnNative.OrderFunction))]
        private static int Order(IntPtr domain, IntPtr state, int compound, IntPtr feasible, int count, int depth, IntPtr order, IntPtr user, IntPtr context)
        {
            try
            {
                var registration = (StrategyRegistration)GCHandle.FromIntPtr(user).Target;
                return registration.Order(DomainOf(context), state, compound, feasible, count, depth, order, SinkOf(context)?.Outside);
            }
            catch (Exception exception)
            {
                FreeLogicCallbacks.Report(context, exception);
                return FreeLogicCallbacks.Failed;
            }
        }

        private static PlanCallSink SinkOf(IntPtr context)
        {
            return context == IntPtr.Zero ? null : GCHandle.FromIntPtr(context).Target as PlanCallSink;
        }

        private static NativeDomain DomainOf(IntPtr context)
        {
            var domain = SinkOf(context)?.Domain;
            return domain ?? throw new InvalidOperationException("A managed strategy or score runs only inside NativeStrategy.OrderMethods.");
        }
    }
}
