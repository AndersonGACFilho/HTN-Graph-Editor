namespace HtnGraph.Unity
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Reflection;
    using HtnGraph.Execution;

    /// <summary>Finds action classes carrying HtnActionAttribute; keeps no cache.</summary>
    public static class HtnActionDiscovery
    {
#if !UNITY_EDITOR
        private static readonly string[] SkippedAssemblyPrefixes = { "System", "Mono", "Unity", "mscorlib" };
#endif

        /// <summary>Returns every concrete HtnAction type with the attribute, ordered by full name.</summary>
        /// <returns>The types.</returns>
        public static IReadOnlyList<Type> FindActionTypes()
        {
            return Candidates()
                .Where(type => !type.IsAbstract && !type.ContainsGenericParameters && typeof(HtnAction).IsAssignableFrom(type)
                    && type.GetCustomAttribute<HtnActionAttribute>(false) != null)
                .Distinct()
                .OrderBy(type => type.FullName, StringComparer.Ordinal)
                .ToList();
        }

        private static IEnumerable<Type> Candidates()
        {
#if UNITY_EDITOR
            return UnityEditor.TypeCache.GetTypesWithAttribute<HtnActionAttribute>(); // hook-allow: csharp-conventions editor-only path behind #if UNITY_EDITOR
#else
            return AppDomain.CurrentDomain.GetAssemblies()
                .Where(assembly => !SkippedAssemblyPrefixes.Any(prefix => assembly.GetName().Name.StartsWith(prefix, StringComparison.Ordinal)))
                .SelectMany(LoadableTypes);
#endif
        }

#if !UNITY_EDITOR
        private static IEnumerable<Type> LoadableTypes(Assembly assembly)
        {
            try
            {
                return assembly.GetTypes();
            }
            catch (ReflectionTypeLoadException exception)
            {
                return exception.Types.Where(type => type != null);
            }
        }
#endif
    }
}
