namespace HtnGraph.Native
{
    using System;
    using System.Globalization;
    using HtnGraph.Effects;

    /// <summary>
    /// Turns native status codes into the exceptions of the C# core. World value, world state and
    /// missing-key failures carry the message the native core formats (worded as the C# core words
    /// it); the adapter builds the text only of the failures the core leaves unworded.
    /// </summary>
    internal static class NativeErrors
    {
        private const int ElementTask = 1;
        private const int ElementMethod = 2;

        /// <summary>The C# core's message for a change after the domain was built.</summary>
        public const string FrozenMessage = "The builder has already built its domain";

        /// <summary>The C# core's message for a reentrant plan call.</summary>
        public const string ReentrantMessage = "Planner.Plan is not reentrant.";

        /// <summary>Throws for a failed domain construction call about the task or method <paramref name="id"/>.</summary>
        /// <param name="status">The negative status.</param>
        /// <param name="domain">The domain that failed.</param>
        /// <param name="kind">"primitive", "compound" or "method".</param>
        /// <param name="id">The ID passed to the call.</param>
        public static void ThrowForDefinition(int status, NativeDomain domain, string kind, string id)
        {
            switch ((HtnNativeStatus)status)
            {
                case HtnNativeStatus.InvalidId:
                    throw new DomainDefinitionException(new[]
                    {
                        kind == "method"
                            ? "Invalid method ID '" + id + "': expected compound.method in lowercase letters, digits and underscores"
                            : "Invalid task ID '" + id + "': expected lowercase letters, digits and underscores, segments separated by '/'",
                    });
                case HtnNativeStatus.DuplicateId:
                    throw new DomainDefinitionException(new[] { "Duplicate " + kind + " ID '" + id + "'" });
                default:
                    throw domain.LastError(status);
            }
        }

        /// <summary>Returns the exception for a failed call, or null for HTN_OK and HTN_NO_PLAN.</summary>
        /// <param name="status">The status.</param>
        /// <param name="error">Details from the last-error call of the failing handle.</param>
        /// <param name="message">The message from the last-error message call of the failing handle.</param>
        /// <param name="domain">The domain, for key, task and method names.</param>
        /// <param name="captured">The exception a free-logic callback caught, if any.</param>
        /// <returns>The exception to throw, or null.</returns>
        public static Exception ForStatus(int status, HtnNativeError error, string message, NativeDomain domain, Exception captured)
        {
            switch ((HtnNativeStatus)status)
            {
                case HtnNativeStatus.Ok:
                case HtnNativeStatus.NoPlan:
                    return null;
                case HtnNativeStatus.Frozen:
                    return new InvalidOperationException(FrozenMessage);
                case HtnNativeStatus.Reentrant:
                    return new InvalidOperationException(ReentrantMessage);
                case HtnNativeStatus.MissingKey:
                    // Same text as the native message; the exception also carries the key and operator.
                    return new MissingWorldKeyException(domain.KeyName(error.Key), (EffectOperator)error.Operator);
                case HtnNativeStatus.Type:
                    return new WorldValueException(message);
                case HtnNativeStatus.Overflow:
                    return new OverflowException(message);
                case HtnNativeStatus.DivideByZero:
                    return new DivideByZeroException(message);
                case HtnNativeStatus.InvalidOperation:
                    return new InvalidOperationException(message);
                case HtnNativeStatus.Callback:
                    return captured ?? new InvalidOperationException("Free logic of method '"
                        + Element(error, domain) + "' failed with code "
                        + error.A.ToString(CultureInfo.InvariantCulture) + ".");
                case HtnNativeStatus.OutOfMemory:
                    return new OutOfMemoryException("The native HTN core is out of memory.");
                case HtnNativeStatus.Unsupported:
                    return new NotSupportedException("The native HTN core does not support this operation yet.");
                default:
                    return new ArgumentException(string.IsNullOrEmpty(message)
                        ? "Native HTN call failed with status " + (HtnNativeStatus)status + "."
                        : message);
            }
        }

        private static string Element(HtnNativeError error, NativeDomain domain)
        {
            switch (error.ElementKind)
            {
                case ElementMethod:
                    return domain.MethodId(error.Element);
                case ElementTask:
                    return domain.TaskId(error.Element);
                default:
                    return string.Empty;
            }
        }
    }
}
