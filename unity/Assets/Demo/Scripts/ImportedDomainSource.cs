namespace HtnGraph.Demo
{
    using HtnGraph.Domain;
    using HtnGraph.Execution;
    using HtnGraph.Hddl;
    using HtnGraph.Unity;
    using UnityEngine;

    /// <summary>Domain source that imports the courier domain from its exported HDDL text; actions bind by their restored ids.</summary>
    [CreateAssetMenu(menuName = "HTN Graph Demo/Imported Courier Domain")]
    public sealed class ImportedDomainSource : DomainSource
    {
        [SerializeField]
        [TextArea(4, 20)]
        private string _hddl = string.Empty;

        [SerializeField]
        private CourierDomainSource _actions;

        /// <summary>Sets the HDDL text and the source of the action bindings; the content builder calls it.</summary>
        /// <param name="hddl">The domain text with structured comments.</param>
        /// <param name="actions">The code domain whose actions the restored ids name.</param>
        public void Configure(string hddl, CourierDomainSource actions)
        {
            _hddl = hddl;
            _actions = actions;
        }

        /// <inheritdoc/>
        public override void RegisterActions(ActionRegistry registry)
        {
            base.RegisterActions(registry);
            if (_actions != null)
            {
                _actions.RegisterActions(registry);
            }
        }

        /// <inheritdoc/>
        protected override Domain BuildDomain()
        {
            var result = new HddlImporter().ImportDomain(_hddl ?? string.Empty);
            if (result.Domain == null)
            {
                Debug.LogError("[HTN Demo] The imported courier domain failed:\n" + string.Join("\n", System.Linq.Enumerable.Select(result.Report.Issues, i => i.Message)));
            }

            return result.Domain;
        }
    }
}
