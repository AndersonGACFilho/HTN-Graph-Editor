namespace HtnGraph.Native
{
    using HtnGraph.Effects;

    /// <summary>
    /// Base of a free-logic effect set written as a class for the native core (the equivalent of
    /// <c>EffectBase</c>, form 6); changes only the state it receives. Register it with
    /// <see cref="NativeDomain.AddEffectSetClass"/>.
    /// </summary>
    public abstract class NativeEffectBase
    {
        /// <summary>Name shown in the graph and in logs; read once when the instance is registered.</summary>
        public abstract string Name { get; }

        /// <summary>When the effect set applies; read once when the instance is registered.</summary>
        public abstract EffectType Type { get; }

        /// <summary>Changes the state through the writer; must not open or close trials.</summary>
        /// <param name="state">The state to change, valid during the call only.</param>
        public abstract void Apply(NativeStateWriter state);
    }
}
