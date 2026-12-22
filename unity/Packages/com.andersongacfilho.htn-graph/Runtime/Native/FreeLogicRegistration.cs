namespace HtnGraph.Native
{
    using System;

    /// <summary>A managed free-logic precondition registered with the native domain.</summary>
    internal sealed class FreeLogicRegistration
    {
        public FreeLogicRegistration(Func<NativeStateView, bool> check)
        {
            Check = check;
        }

        public Func<NativeStateView, bool> Check { get; }
    }
}
