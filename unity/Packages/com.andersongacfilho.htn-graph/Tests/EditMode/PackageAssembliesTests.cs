namespace HtnGraph.Tests
{
    using System;
    using System.Linq;
    using System.Reflection;
    using NUnit.Framework;

    /// <summary>
    /// Smoke tests for the package assembly layout: the core stays free of Unity, and the
    /// Unity and editor assemblies are compiled and loaded.
    /// </summary>
    public class PackageAssembliesTests
    {
        /// <summary>The core assembly references no UnityEngine or UnityEditor assembly.</summary>
        [Test]
        public void RuntimeAssembly_ReferencedAssemblies_ContainNoUnityEngineOrEditor()
        {
            var unityReferences = FindLoadedAssembly("HtnGraph.Runtime")
                .GetReferencedAssemblies()
                .Select(reference => reference.Name)
                .Where(name => name.StartsWith("UnityEngine", StringComparison.Ordinal)
                    || name.StartsWith("UnityEditor", StringComparison.Ordinal));

            Assert.That(unityReferences, Is.Empty);
        }

        /// <summary>The Unity integration assembly is loaded in the editor.</summary>
        [Test]
        public void UnityAssembly_InEditor_IsLoaded()
        {
            Assert.That(IsLoaded("HtnGraph.Unity"), Is.True);
        }

        /// <summary>The editor assembly is loaded in the editor.</summary>
        [Test]
        public void EditorAssembly_InEditor_IsLoaded()
        {
            Assert.That(IsLoaded("HtnGraph.Editor"), Is.True);
        }

        private static bool IsLoaded(string assemblyName)
        {
            return AppDomain.CurrentDomain.GetAssemblies()
                .Any(assembly => assembly.GetName().Name == assemblyName);
        }

        private static Assembly FindLoadedAssembly(string assemblyName)
        {
            return AppDomain.CurrentDomain.GetAssemblies()
                .FirstOrDefault(assembly => assembly.GetName().Name == assemblyName)
                ?? throw new AssertionException($"Assembly '{assemblyName}' is not loaded.");
        }
    }
}
