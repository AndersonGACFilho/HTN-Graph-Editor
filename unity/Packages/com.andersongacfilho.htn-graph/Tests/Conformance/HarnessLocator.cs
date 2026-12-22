namespace HtnGraph.Tests.Conformance
{
    using System;
    using System.Linq;

    /// <summary>Locates the single IConformanceHarness implementation in the conformance assembly.</summary>
    public static class HarnessLocator
    {
        /// <summary>The harness instance, or null when no implementation exists yet.</summary>
        /// <returns>A new harness instance, or null.</returns>
        /// <exception cref="InvalidOperationException">More than one implementation exists.</exception>
        public static IConformanceHarness Find()
        {
            var implementations = typeof(HarnessLocator).Assembly.GetTypes()
                .Where(type => type.IsClass && !type.IsAbstract)
                .Where(type => typeof(IConformanceHarness).IsAssignableFrom(type))
                .Where(type => type.GetConstructor(Type.EmptyTypes) != null)
                .OrderBy(type => type.FullName, StringComparer.Ordinal)
                .ToList();
            if (implementations.Count == 0)
            {
                return null;
            }

            if (implementations.Count > 1)
            {
                var names = string.Join(", ", implementations.Select(type => type.FullName));
                throw new InvalidOperationException(
                    "Expected at most one IConformanceHarness, found: " + names);
            }

            return (IConformanceHarness)Activator.CreateInstance(implementations[0]);
        }
    }
}
