namespace HtnGraph.Native
{
    using System;

    /// <summary>Receives the exception a free-logic callback caught during one planner's plan call.</summary>
    internal sealed class PlanCallSink
    {
        public Exception Captured { get; private set; }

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
