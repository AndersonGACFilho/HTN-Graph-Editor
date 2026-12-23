namespace HtnGraph.Native
{
    using System;

    /// <summary>
    /// Receives the exception a free-logic callback caught during one native call (a plan, an evaluation, an
    /// ordering call, or an agent, channel or queue call), and names the domain of an ordering call for its callbacks.
    /// </summary>
    internal sealed class PlanCallSink
    {
        public Exception Captured { get; private set; }

        /// <summary>The domain of the ordering call in progress, or null.</summary>
        public NativeDomain Domain { get; set; }

        /// <summary>The managed input state of a <see cref="NativeCorePlanner"/> call, for the keys its domain does not know; or null.</summary>
        public HtnGraph.World.IReadOnlyWorldState Outside { get; set; }

        /// <summary>The agent, channel or queue wrapper whose native calls use this sink as their context, or null.</summary>
        public object Owner { get; set; }

        public void Capture(Exception exception)
        {
            if (Captured == null)
            {
                Captured = exception;
            }
        }

        public Exception Take()
        {
            var captured = Captured;
            Captured = null;
            return captured;
        }
    }
}
