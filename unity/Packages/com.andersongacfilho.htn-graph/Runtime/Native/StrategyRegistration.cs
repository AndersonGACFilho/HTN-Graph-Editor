namespace HtnGraph.Native
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Runtime.InteropServices;
    using HtnGraph.Domain;
    using HtnGraph.Planning;
    using HtnGraph.World;

    /// <summary>
    /// A managed strategy registered as a native callback strategy: native indices become the managed
    /// domain's tasks and methods (matched by ID), and the returned methods become native indices again.
    /// </summary>
    internal sealed class StrategyRegistration
    {
        private const int Unknown = -1;

        private readonly IMethodSelectionStrategy _strategy;
        private readonly HtnGraph.Domain.Domain _managed;
        private readonly List<Method> _feasible = new List<Method>();
        private int[] _input = new int[0];
        private int[] _output = new int[0];

        public StrategyRegistration(IMethodSelectionStrategy strategy, HtnGraph.Domain.Domain managed)
        {
            _strategy = strategy;
            _managed = managed;
        }

        /// <summary>Runs the managed strategy and writes its order; returns the order's length.</summary>
        public int Order(NativeDomain domain, IntPtr state, int compound, IntPtr feasible, int count, int depth, IntPtr order, IReadOnlyWorldState outside)
        {
            if (_input.Length < count)
            {
                _input = new int[count];
                _output = new int[count];
            }

            if (count > 0)
            {
                Marshal.Copy(feasible, _input, 0, count);
            }

            var task = Compound(domain.CompoundId(compound));
            _feasible.Clear();
            for (var i = 0; i < count; i++)
            {
                _feasible.Add(Method(domain.MethodId(_input[i])));
            }

            IReadOnlyList<Method> ordered;
            var view = new NativeReadOnlyWorldState(domain, state, outside);
            try
            {
                ordered = _strategy.OrderMethods(task, _feasible.ToArray(), depth, view);
            }
            finally
            {
                view.Invalidate();
            }

            if (ordered == null || ordered.Count > count)
            {
                // The native buffer holds `count` entries, so the core could not list this order: the C#
                // planner's message is built here instead.
                var returned = ordered == null ? "null" : string.Join(", ", ordered.Select(m => m?.Id ?? "null"));
                throw new MethodOrderingException("Strategy " + _strategy.GetType().Name + " returned an invalid order for task '"
                    + task.Id + "': expected a permutation of [" + string.Join(", ", _feasible.Select(m => m.Id))
                    + "], got [" + returned + "].");
            }

            var written = Math.Min(ordered.Count, count);
            for (var i = 0; i < written; i++)
            {
                var method = ordered[i];
                _output[i] = method != null && domain.TryGetMethod(method.Id, out var index) ? index : Unknown;
            }

            if (written > 0)
            {
                Marshal.Copy(_output, 0, order, written);
            }

            return ordered.Count;
        }

        private CompoundTask Compound(string id)
        {
            return _managed.TryGetCompound(id, out var compound)
                ? compound
                : throw new InvalidOperationException("Compound '" + id + "' of the native domain is not in the managed domain.");
        }

        private Method Method(string id)
        {
            return _managed.TryGetMethod(id, out var method)
                ? method
                : throw new InvalidOperationException("Method '" + id + "' of the native domain is not in the managed domain.");
        }
    }
}
