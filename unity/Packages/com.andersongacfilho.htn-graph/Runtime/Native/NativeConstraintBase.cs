namespace HtnGraph.Native
{
    /// <summary>
    /// Base of a free-logic constraint written as a class for the native core (the equivalent of
    /// <c>ConstraintBase</c>, form 6); reads only the state it receives. Register it with
    /// <see cref="NativeDomain.AddConstraintClass"/>.
    /// </summary>
    public abstract class NativeConstraintBase
    {
        /// <summary>Name shown in the graph, on wires and in logs; read once when the instance is registered.</summary>
        public abstract string Name { get; }

        /// <summary>Whether the constraint holds in the state; must only read it.</summary>
        /// <param name="state">The evaluated state, valid during the call only.</param>
        /// <returns>Whether the constraint holds.</returns>
        public abstract bool IsSatisfied(NativeStateView state);
    }
}
