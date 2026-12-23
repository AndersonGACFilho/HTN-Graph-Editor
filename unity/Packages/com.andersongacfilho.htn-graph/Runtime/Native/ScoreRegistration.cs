namespace HtnGraph.Native
{
    using System;
    using HtnGraph.Planning;

    /// <summary>A managed method score registered with a native declared heuristic.</summary>
    internal sealed class ScoreRegistration
    {
        private readonly MethodScore _score;

        public ScoreRegistration(MethodScore score)
        {
            _score = score;
        }

        /// <summary>Runs the score on a read-only view of the native state, valid only during the call.</summary>
        public double Evaluate(NativeDomain domain, IntPtr state, HtnGraph.World.IReadOnlyWorldState outside)
        {
            var view = new NativeReadOnlyWorldState(domain, state, outside);
            try
            {
                return _score(view);
            }
            finally
            {
                view.Invalidate();
            }
        }
    }
}
