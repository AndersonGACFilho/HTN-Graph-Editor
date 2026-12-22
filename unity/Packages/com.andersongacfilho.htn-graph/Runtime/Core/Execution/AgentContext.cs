namespace HtnGraph.Execution
{
    using System;
    using System.Collections.Generic;
    using HtnGraph.World;

    /// <summary>What an action sees of its agent: blackboard, randomness and runtime services.</summary>
    public sealed class AgentContext
    {
        private readonly Dictionary<Type, object> _services = new Dictionary<Type, object>();
        private readonly Func<Type, object> _serviceFallback;

        /// <summary>Creates a context.</summary>
        /// <param name="agentId">Identifier of the agent.</param>
        /// <param name="blackboard">The agent's blackboard.</param>
        /// <param name="random">The agent's seeded generator.</param>
        /// <param name="serviceFallback">Resolves services not registered explicitly (the Unity layer uses GetComponent); may be null.</param>
        /// <exception cref="ArgumentNullException">blackboard or random is null.</exception>
        public AgentContext(string agentId, WorldState blackboard, Random random, Func<Type, object> serviceFallback = null)
        {
            AgentId = agentId ?? string.Empty;
            Blackboard = blackboard ?? throw new ArgumentNullException(nameof(blackboard));
            Random = random ?? throw new ArgumentNullException(nameof(random));
            _serviceFallback = serviceFallback;
        }

        /// <summary>Identifier of the agent, used in logs and messages.</summary>
        public string AgentId { get; }

        /// <summary>The agent's blackboard.</summary>
        public WorldState Blackboard { get; }

        /// <summary>The agent's seeded generator.</summary>
        public Random Random { get; }

        /// <summary>Number of the current agent tick, starting at 1; 0 before the first tick.</summary>
        public long TickIndex { get; internal set; }

        /// <summary>Seconds elapsed since the previous agent tick, as given by the driver.</summary>
        public double DeltaTime { get; set; }

        /// <summary>Registers or replaces a service.</summary>
        /// <typeparam name="T">The service type it is registered under.</typeparam>
        /// <param name="service">The service.</param>
        /// <exception cref="ArgumentNullException">service is null.</exception>
        public void SetService<T>(T service)
            where T : class
        {
            _services[typeof(T)] = service ?? throw new ArgumentNullException(nameof(service));
        }

        /// <summary>Looks a service up: explicit registrations first, then the fallback.</summary>
        /// <typeparam name="T">The service type.</typeparam>
        /// <param name="service">The service, or null.</param>
        /// <returns>Whether a service was found.</returns>
        public bool TryGet<T>(out T service)
            where T : class
        {
            if (_services.TryGetValue(typeof(T), out var registered))
            {
                service = (T)registered;
                return true;
            }

            service = _serviceFallback?.Invoke(typeof(T)) as T;
            return service != null;
        }

        /// <summary>Returns a service or throws.</summary>
        /// <typeparam name="T">The service type.</typeparam>
        /// <returns>The service.</returns>
        /// <exception cref="InvalidOperationException">The service is not available.</exception>
        public T Get<T>()
            where T : class
        {
            if (!TryGet<T>(out var service))
            {
                throw new InvalidOperationException("Service " + typeof(T).Name + " is not available to agent '" + AgentId + "'.");
            }

            return service;
        }
    }
}
