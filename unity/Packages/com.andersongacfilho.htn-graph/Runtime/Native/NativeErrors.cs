namespace HtnGraph.Native
{
    using System;
    using System.Globalization;
    using HtnGraph.Conditions;
    using HtnGraph.Effects;
    using HtnGraph.World;

    /// <summary>
    /// Turns native status codes into the exceptions, and the exact messages, of the C# core.
    /// </summary>
    internal static class NativeErrors
    {
        private const int ElementTask = 1;
        private const int ElementMethod = 2;
        private const int OperatorCondition = 1;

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
            HtnNative.DomainLastError(domain.Handle, out var error);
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
                    throw ForStatus(status, error, domain, null);
            }
        }

        /// <summary>Returns the exception for a failed call, or null for HTN_OK and HTN_NO_PLAN.</summary>
        /// <param name="status">The status.</param>
        /// <param name="error">Details from the last-error call of the failing handle.</param>
        /// <param name="domain">The domain, for key, task and method names.</param>
        /// <param name="captured">The exception a free-logic callback caught, if any.</param>
        public static Exception ForStatus(int status, HtnNativeError error, NativeDomain domain, Exception captured)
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
                    return new MissingWorldKeyException(domain.KeyName(error.Key), (EffectOperator)error.Operator);
                case HtnNativeStatus.Type:
                    return new WorldValueException("Operator '" + Symbol(error) + "' requires numeric values. Got "
                        + (WorldValueKind)error.LeftKind + " and " + (WorldValueKind)error.RightKind + ".");
                case HtnNativeStatus.Overflow:
                    var symbol = Symbol(error);
                    return new OverflowException("Operator '" + symbol + "' overflows a 64-bit integer: "
                        + error.A.ToString(CultureInfo.InvariantCulture) + " " + symbol + " "
                        + error.B.ToString(CultureInfo.InvariantCulture) + ".");
                case HtnNativeStatus.Callback:
                    return captured ?? new InvalidOperationException("Free logic of method '"
                        + Element(error, domain) + "' failed with code "
                        + error.A.ToString(CultureInfo.InvariantCulture) + ".");
                case HtnNativeStatus.OutOfMemory:
                    return new OutOfMemoryException("The native HTN core is out of memory.");
                case HtnNativeStatus.Unsupported:
                    return new NotSupportedException("The native HTN core does not support this operation yet.");
                default:
                    return new ArgumentException("Native HTN call failed with status "
                        + (HtnNativeStatus)status + ".");
            }
        }

        private static string Symbol(HtnNativeError error)
        {
            return error.OperatorKind == OperatorCondition
                ? OperatorSymbols.ToSymbol((ConditionOperator)error.Operator)
                : OperatorSymbols.ToSymbol((EffectOperator)error.Operator);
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
