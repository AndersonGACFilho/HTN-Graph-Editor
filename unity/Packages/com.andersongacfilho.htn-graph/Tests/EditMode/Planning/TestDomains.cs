namespace HtnGraph.Tests.Planning
{
    using System.Collections.Generic;
    using System.Linq;
    using HtnGraph.Conditions;
    using HtnGraph.Domain;

    /// <summary>Small domains for the planning tests, built with the model constructors.</summary>
    internal static class TestDomains
    {
        /// <summary>One compound "pick" with methods pick.m0 ... pick.m(n-1), each calling one primitive.</summary>
        public static CompoundTask CompoundWithMethods(int count)
        {
            var compound = new CompoundTask("pick", "Pick");
            for (var i = 0; i < count; i++)
            {
                var primitive = new PrimitiveTask("step" + i, "Step " + i, "test.step");
                compound.AddMethod(new Method("pick.m" + i, "M" + i, new Constraint[0], new ITask[] { primitive }));
            }

            return compound;
        }

        public static IReadOnlyList<Method> Methods(CompoundTask compound)
        {
            return compound.Methods.ToList();
        }
    }
}
