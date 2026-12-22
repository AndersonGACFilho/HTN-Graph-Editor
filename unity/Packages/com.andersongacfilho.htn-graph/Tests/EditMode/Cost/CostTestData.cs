namespace HtnGraph.Tests.Cost
{
    using System.Collections.Generic;
    using HtnGraph.Conditions;
    using HtnGraph.Domain;
    using HtnGraph.Effects;
    using HtnGraph.Planning;
    using HtnGraph.World;

    /// <summary>States, primitives and records for the cost tests.</summary>
    internal static class CostTestData
    {
        public static WorldState State(params (string Key, WorldValue Value)[] entries)
        {
            var state = new WorldState();
            foreach (var (key, value) in entries)
            {
                state.Set(key, value);
            }

            return state;
        }

        public static PrimitiveTask Primitive(string id, EffectType type, params Effect[] effects)
        {
            return new PrimitiveTask(id, id, "test." + id, null, new[] { new EffectSet(id + " effects", type, effects) });
        }

        public static MethodDecomposition Record(int start, int end)
        {
            var compound = new CompoundTask("deliver", "Deliver");
            var method = new Method("deliver.by_road", "By road", new Constraint[0], new ITask[0]);
            compound.AddMethod(method);
            return new MethodDecomposition(method, compound, start, end, 0, new List<Method> { method }, new List<Method>());
        }
    }
}
