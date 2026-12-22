namespace HtnGraph.Tests.Architecture
{
    using System;
    using System.Linq;
    using System.Reflection;
    using System.Text.RegularExpressions;
    using HtnGraph.Conditions;
    using HtnGraph.Diagnostics;
    using HtnGraph.Domain;
    using HtnGraph.Effects;
    using HtnGraph.Execution;
    using NUnit.Framework;

    /// <summary>Architecture rules of the core assembly: no static mutable state, no engine references.</summary>
    public class StaticStateTests
    {
        private static readonly Type[] ImmutableTypes =
        {
            typeof(string),
            typeof(Regex),
            typeof(LocalAuthority),
            typeof(NullHtnLogger),
            typeof(ExecutablePlan),
            typeof(PlanValidation),
            typeof(ValidationReport),
            typeof(ConstraintLibrary),
            typeof(EffectLibrary),
        };

        private static Assembly Runtime => typeof(HtnAgent).Assembly;

        /// <summary>Every static field is const, or static readonly of an immutable type.</summary>
        [Test]
        public void RuntimeAssembly_StaticFields_AreConstOrReadOnlyImmutable()
        {
            var offenders = Runtime.GetTypes()
                .Where(type => !type.Name.StartsWith("<>c", StringComparison.Ordinal))
                .SelectMany(type => type.GetFields(BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
                .Where(field => !field.IsLiteral && !(field.IsInitOnly && IsImmutable(field)))
                .Select(field => field.DeclaringType.FullName + "." + field.Name)
                .ToList();

            Assert.That(offenders, Is.Empty);
        }

        /// <summary>The core assembly references no UnityEngine assembly.</summary>
        [Test]
        public void RuntimeAssembly_References_DoNotIncludeUnityEngine()
        {
            Assert.That(
                Runtime.GetReferencedAssemblies().Select(name => name.Name),
                Has.None.StartsWith("UnityEngine"));
        }

        private static bool IsImmutable(FieldInfo field)
        {
            // <PrivateImplementationDetails> holds the compiler's constant data for array initializers.
            var type = field.FieldType;
            return type.IsPrimitive || type.IsEnum || ImmutableTypes.Contains(type)
                || field.DeclaringType.Name == "<PrivateImplementationDetails>";
        }
    }
}
