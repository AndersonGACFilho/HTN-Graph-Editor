namespace HtnGraph.Native
{
    /// <summary>Declares the methods of one compound task (the mirror of <c>CompoundBuilder</c>).</summary>
    public sealed class NativeCompoundBuilder
    {
        private readonly NativeDomainBuilder _owner;
        private readonly int _compound;

        internal NativeCompoundBuilder(NativeDomainBuilder owner, int compound)
        {
            _owner = owner;
            _compound = compound;
        }

        /// <summary>Tags the compound as a Behavior.</summary>
        /// <returns>This builder.</returns>
        public NativeCompoundBuilder Behavior()
        {
            _owner.Domain.EnsureNotBuilt();
            _owner.Domain.SetBehavior(_compound);
            return this;
        }

        /// <summary>Declares the next method (next port); id defaults to "compoundId." plus the segment derived from the name.</summary>
        /// <param name="name">Display name of the method.</param>
        /// <param name="id">Full method ID, or null to derive it.</param>
        /// <returns>The builder of the method.</returns>
        public NativeMethodBuilder Method(string name, string id = null)
        {
            _owner.Domain.EnsureNotBuilt();
            return new NativeMethodBuilder(_owner, this, _owner.Domain.DeclareMethod(_compound, name, id));
        }

        /// <summary>Returns to the domain builder.</summary>
        /// <returns>The domain builder.</returns>
        public NativeDomainBuilder End()
        {
            _owner.Domain.EnsureNotBuilt();
            return _owner;
        }
    }
}
