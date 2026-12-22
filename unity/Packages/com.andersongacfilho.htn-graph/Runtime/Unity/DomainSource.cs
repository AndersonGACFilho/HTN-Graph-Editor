namespace HtnGraph.Unity
{
    using System.Collections.Generic;
    using HtnGraph.Domain;
    using HtnGraph.Execution;
    using UnityEngine;

    /// <summary>ScriptableObject that builds a code-defined domain once and shares it with every agent.</summary>
    public abstract class DomainSource : ScriptableObject
    {
        private readonly List<DomainBuilder> _builders = new List<DomainBuilder>();
        private Domain _domain;

        /// <summary>The domain, built on first access and cached for the lifetime of this asset instance.</summary>
        public Domain Domain => _domain ?? (_domain = BuildDomain());

        /// <summary>
        /// Registers actions not discovered by attribute; the base registers the lambdas of builders made
        /// with CreateBuilder. A world's registry receives the same domain's actions from every agent, so
        /// overrides call the base and check <see cref="ActionRegistry.Contains"/> before registering.
        /// </summary>
        /// <param name="registry">The agent's or the world's registry.</param>
        public virtual void RegisterActions(ActionRegistry registry)
        {
            _ = Domain;
            foreach (var builder in _builders)
            {
                registry.RegisterInline(builder.InlineActions);
            }
        }

        /// <summary>Returns the compound task with the given id.</summary>
        /// <param name="taskId">The compound task id.</param>
        /// <returns>The compound task.</returns>
        /// <exception cref="KeyNotFoundException">No compound task has that id.</exception>
        public CompoundTask FindCompoundTask(string taskId)
        {
            if (taskId == null || !Domain.TryGetCompound(taskId, out var compound))
            {
                throw new KeyNotFoundException("Domain '" + Domain.Name + "' has no compound task '" + taskId + "'.");
            }

            return compound;
        }

        /// <summary>Builds the domain, typically with a builder from CreateBuilder.</summary>
        /// <returns>The domain.</returns>
        protected abstract Domain BuildDomain();

        /// <summary>Creates a DomainBuilder whose lambda actions this source registers automatically.</summary>
        /// <param name="name">The domain name.</param>
        /// <returns>The builder.</returns>
        protected DomainBuilder CreateBuilder(string name)
        {
            var builder = new DomainBuilder(name);
            _builders.Add(builder);
            return builder;
        }

        /// <summary>Clears the cache, so a domain reload in the editor rebuilds the domain.</summary>
        protected virtual void OnDisable()
        {
            _domain = null;
            _builders.Clear();
        }
    }
}
