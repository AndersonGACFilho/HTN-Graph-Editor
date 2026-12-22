namespace HtnGraph.Native
{
    using System;

    /// <summary>A managed free-logic effect set registered with the native domain.</summary>
    internal sealed class EffectLogicRegistration
    {
        private readonly Action<NativeStateWriter> _apply;
        private readonly NativeCallScope _scope = new NativeCallScope();

        public EffectLogicRegistration(Action<NativeStateWriter> apply)
        {
            _apply = apply;
        }

        /// <summary>Runs the logic with a writer valid only until it returns.</summary>
        public void Apply(IntPtr state)
        {
            var token = _scope.Enter(out var previous);
            try
            {
                _apply(new NativeStateWriter(state, _scope, token));
            }
            finally
            {
                _scope.Exit(previous);
            }
        }
    }
}
