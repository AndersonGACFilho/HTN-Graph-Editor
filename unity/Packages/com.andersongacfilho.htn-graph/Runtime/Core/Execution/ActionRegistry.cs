namespace HtnGraph.Execution
{
    using System;
    using System.Collections.Generic;
    using System.Reflection;
    using System.Text.RegularExpressions;
    using HtnGraph.Domain;

    /// <summary>Maps action IDs to factories; shared read-only once built. Not thread-safe for writes.</summary>
    public sealed class ActionRegistry : IActionIdCatalog
    {
        /// <summary>Pattern every action ID must match.</summary>
        public const string IdPattern = "^[a-z][a-z0-9_]*(\\.[a-z][a-z0-9_]*)+$";

        private static readonly Regex IdRegex = new Regex(IdPattern, RegexOptions.CultureInvariant);

        private readonly Dictionary<string, Func<HtnAction>> _factories = new Dictionary<string, Func<HtnAction>>(StringComparer.Ordinal);
        private readonly Dictionary<string, object> _sources = new Dictionary<string, object>(StringComparer.Ordinal);
        private readonly List<string> _ids = new List<string>();

        /// <summary>IDs registered so far.</summary>
        public IReadOnlyCollection<string> ActionIds => _ids;

        /// <summary>Registers a factory under an ID.</summary>
        /// <param name="actionId">The action ID.</param>
        /// <param name="factory">Creates a new instance.</param>
        /// <exception cref="ArgumentException">The ID is malformed.</exception>
        /// <exception cref="ArgumentNullException">factory is null.</exception>
        /// <exception cref="InvalidOperationException">The ID is already registered.</exception>
        public void Register(string actionId, Func<HtnAction> factory)
        {
            Add(actionId, factory ?? throw new ArgumentNullException(nameof(factory)), factory);
        }

        /// <summary>Registers a class carrying <see cref="HtnActionAttribute"/> and a public parameterless constructor.</summary>
        /// <typeparam name="TAction">The action class.</typeparam>
        public void Register<TAction>()
            where TAction : HtnAction, new()
        {
            Register(typeof(TAction));
        }

        /// <summary>Registers a class carrying <see cref="HtnActionAttribute"/> and a public parameterless constructor.</summary>
        /// <param name="actionType">The action class.</param>
        /// <exception cref="ArgumentNullException">actionType is null.</exception>
        /// <exception cref="ArgumentException">The type is not a usable action class.</exception>
        public void Register(Type actionType)
        {
            if (actionType == null)
            {
                throw new ArgumentNullException(nameof(actionType));
            }

            var attribute = actionType.GetCustomAttribute<HtnActionAttribute>(false);
            var constructor = actionType.GetConstructor(Type.EmptyTypes);
            if (!typeof(HtnAction).IsAssignableFrom(actionType) || actionType.IsAbstract || attribute == null || constructor == null)
            {
                throw new ArgumentException("Type " + actionType.FullName
                    + " must derive from HtnAction, carry [HtnAction] and have a public parameterless constructor.", nameof(actionType));
            }

            if (_sources.TryGetValue(attribute.Id ?? string.Empty, out var source) && Equals(source, actionType))
            {
                return;
            }

            Add(attribute.Id, () => (HtnAction)constructor.Invoke(null), actionType);
        }

        /// <summary>Registers every non-abstract type deriving from HtnAction that carries the attribute; ignores the others.</summary>
        /// <param name="types">The candidate types, in registration order.</param>
        /// <exception cref="ArgumentNullException">types is null.</exception>
        public void RegisterAll(IEnumerable<Type> types)
        {
            if (types == null)
            {
                throw new ArgumentNullException(nameof(types));
            }

            foreach (var type in types)
            {
                if (type != null && !type.IsAbstract && typeof(HtnAction).IsAssignableFrom(type)
                    && type.GetCustomAttribute<HtnActionAttribute>(false) != null)
                {
                    Register(type);
                }
            }
        }

        /// <summary>Registers a delegate action under an ID.</summary>
        /// <param name="actionId">The action ID.</param>
        /// <param name="tick">The tick delegate.</param>
        /// <exception cref="ArgumentNullException">tick is null.</exception>
        public void RegisterDelegate(string actionId, Func<AgentContext, TaskStatus> tick)
        {
            if (tick == null)
            {
                throw new ArgumentNullException(nameof(tick));
            }

            Add(actionId, () => new DelegateAction(tick), tick);
        }

        /// <summary>Registers every inline action a DomainBuilder collected; IDs already registered by the same definition are skipped.</summary>
        /// <param name="definitions">The definitions.</param>
        /// <exception cref="ArgumentNullException">definitions or an element is null.</exception>
        public void RegisterInline(IEnumerable<InlineActionDefinition> definitions)
        {
            if (definitions == null)
            {
                throw new ArgumentNullException(nameof(definitions));
            }

            foreach (var definition in definitions)
            {
                if (definition == null)
                {
                    throw new ArgumentNullException(nameof(definitions), "A definition is null");
                }

                if (_sources.TryGetValue(definition.ActionId, out var source) && ReferenceEquals(source, definition))
                {
                    continue;
                }

                var tick = definition.Tick;
                Add(definition.ActionId, () => new DelegateAction(tick), definition);
            }
        }

        /// <summary>Whether an ID is registered.</summary>
        /// <param name="actionId">The action ID.</param>
        /// <returns>Whether it is registered.</returns>
        public bool Contains(string actionId)
        {
            return actionId != null && _factories.ContainsKey(actionId);
        }

        /// <summary>Creates a new instance for an ID.</summary>
        /// <param name="actionId">The action ID.</param>
        /// <returns>A new instance.</returns>
        /// <exception cref="KeyNotFoundException">No action is registered with the ID.</exception>
        public HtnAction Create(string actionId)
        {
            if (actionId == null || !_factories.TryGetValue(actionId, out var factory))
            {
                throw new KeyNotFoundException("No action is registered with id '" + actionId + "'.");
            }

            return factory();
        }

        private void Add(string actionId, Func<HtnAction> factory, object source)
        {
            if (actionId == null || !IdRegex.IsMatch(actionId))
            {
                throw new ArgumentException("Action id '" + actionId + "' must match " + IdPattern + ".", nameof(actionId));
            }

            if (_factories.ContainsKey(actionId))
            {
                throw new InvalidOperationException("Action id '" + actionId + "' is already registered.");
            }

            _factories.Add(actionId, factory);
            _sources.Add(actionId, source);
            _ids.Add(actionId);
        }
    }
}
