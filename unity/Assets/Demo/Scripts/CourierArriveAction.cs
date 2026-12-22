namespace HtnGraph.Demo
{
    using System;
    using HtnGraph.Demo.Robots;
    using HtnGraph.Execution;
    using UnityEngine;

    /// <summary>Walks to a courier site and runs a callback on arrival (picking or dropping the crate).</summary>
    public sealed class CourierArriveAction : HtnAction
    {
        private readonly NavigateAction _walk;
        private readonly Action<CourierServices> _onArrive;

        /// <summary>Creates the action.</summary>
        /// <param name="site">Picks the site from the courier's sites.</param>
        /// <param name="onArrive">Runs once when the courier arrives, or null.</param>
        public CourierArriveAction(Func<CourierSites, Transform> site, Action<CourierServices> onArrive = null)
        {
            _walk = new NavigateAction(context => Target(context, site));
            _onArrive = onArrive;
        }

        /// <inheritdoc/>
        public override void OnStart(AgentContext context)
        {
            _walk.OnStart(context);
        }

        /// <inheritdoc/>
        public override TaskStatus Tick(AgentContext context)
        {
            var status = _walk.Tick(context);
            if (status == TaskStatus.Success && _onArrive != null && context.TryGet<CourierServices>(out var services))
            {
                _onArrive(services);
            }

            return status;
        }

        /// <inheritdoc/>
        public override void OnEnd(AgentContext context, TaskStatus status)
        {
            _walk.OnEnd(context, status);
        }

        /// <inheritdoc/>
        public override void OnAbort(AgentContext context)
        {
            _walk.OnAbort(context);
        }

        private static Vector3? Target(AgentContext context, Func<CourierSites, Transform> site)
        {
            if (!context.TryGet<CourierServices>(out var services) || services.Sites == null || site(services.Sites) == null)
            {
                Debug.LogError("[HTN] Courier '" + context.AgentId + "' needs CourierServices with every site assigned.");
                return null;
            }

            return site(services.Sites).position;
        }
    }
}
