namespace HtnGraph.Domain
{
    /// <summary>Declares the methods of one compound task.</summary>
    public sealed class CompoundBuilder
    {
        private readonly DomainBuilder _owner;
        private readonly DomainAssembler.CompoundDeclaration _declaration;

        internal CompoundBuilder(DomainBuilder owner, DomainAssembler.CompoundDeclaration declaration)
        {
            _owner = owner;
            _declaration = declaration;
        }

        /// <summary>Tags the compound as a Behavior.</summary>
        /// <returns>This builder.</returns>
        public CompoundBuilder Behavior()
        {
            _owner.EnsureNotBuilt();
            _declaration.IsBehavior = true;
            return this;
        }

        /// <summary>
        /// Declares the next method (next port); id defaults to "compoundId." + StableId.FromName(name).
        /// </summary>
        /// <param name="name">Display name of the method.</param>
        /// <param name="id">Full method ID, or null to derive it.</param>
        /// <returns>The builder of the method.</returns>
        public MethodBuilder Method(string name, string id = null)
        {
            _owner.EnsureNotBuilt();
            var declaration = new DomainAssembler.MethodDeclaration(DomainBuilder.RequireName(name, nameof(name)), id?.Trim());
            _declaration.Methods.Add(declaration);
            return new MethodBuilder(_owner, this, declaration);
        }

        /// <summary>Returns to the domain builder.</summary>
        /// <returns>The domain builder.</returns>
        public DomainBuilder End()
        {
            _owner.EnsureNotBuilt();
            return _owner;
        }
    }
}
