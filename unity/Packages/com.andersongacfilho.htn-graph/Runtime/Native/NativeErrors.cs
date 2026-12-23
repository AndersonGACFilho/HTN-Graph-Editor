namespace HtnGraph.Native
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using HtnGraph.Conditions;
    using HtnGraph.Effects;

    /// <summary>
    /// Turns native status codes into the exceptions of the C# core. Failures the native core words
    /// (world values, world state, missing keys, conditions, effects, constraints, effect sets,
    /// libraries, free logic) carry its message, and argument failures the C# core's parameter name;
    /// the adapter builds the text only of the failures the core leaves unworded.
    /// </summary>
    internal static class NativeErrors
    {
        private const int ElementPrimitive = 1;
        private const int ElementMethod = 2;
        private const int ElementCompound = 3;
        private const int GroupConstraint = 1;
        private const int GroupEffectSet = 2;
        private const int OperatorCondition = 1;
        private const int OperatorEffect = 2;
        private const int ArgumentName = 1;
        private const int ArgumentOperator = 2;
        private const int ArgumentValue = 3;
        private const int ArgumentDefault = 4;
        private const int ArgumentType = 5;
        private const int ArgumentSourceLine = 6;
        private const int ArgumentLogic = 7;
        private const int ArgumentLibrary = 8;
        private const int ArgumentConstraintName = 10;
        private const int ArgumentEffectSetName = 11;
        private const int ArgumentNameOrId = 12;
        private const int ArgumentCompoundNameOrId = 13;
        private const int ArgumentActionId = 14;
        private const int ArgumentPrefix = 15;
        private const int ArgumentId = 16;
        private const int ArgumentScores = 21;
        private const int ArgumentScoreKey = 22;
        private const int ArgumentDecompositions = 28;
        private const int ArgumentRemainingDecompositions = 29;

        /// <summary>The C# core's message for a change after the domain was built.</summary>
        public const string FrozenMessage = "The builder has already built its domain";

        /// <summary>The C# core's message for a reentrant plan call.</summary>
        public const string ReentrantMessage = "Planner.Plan is not reentrant.";

        /// <summary>Returns the exception for a failed call, or null for HTN_OK and HTN_NO_PLAN.</summary>
        /// <param name="status">The status.</param>
        /// <param name="error">Details from the last-error call of the failing handle.</param>
        /// <param name="message">The message from the last-error message call of the failing handle.</param>
        /// <param name="domain">The domain, for key, task, method, constraint and effect set names; null when the failure names none.</param>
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
                    return new InvalidOperationException(string.IsNullOrEmpty(message) ? ReentrantMessage : message);
                case HtnNativeStatus.MissingKey when error.OperatorKind != OperatorEffect:
                    // A score's key (C# MethodScores.FromKey throws KeyNotFoundException).
                    return new KeyNotFoundException(message);
                case HtnNativeStatus.MissingKey:
                    // Same text as the native message; the exception also carries the key and operator.
                    return new MissingWorldKeyException(domain.KeyName(error.Key), (EffectOperator)error.Operator);
                case HtnNativeStatus.MethodOrdering:
                    return new MethodOrderingException(message);
                case HtnNativeStatus.Type:
                    return new WorldValueException(message);
                case HtnNativeStatus.Overflow:
                    return new OverflowException(message);
                case HtnNativeStatus.DivideByZero:
                    return new DivideByZeroException(message);
                case HtnNativeStatus.InvalidOperation:
                    return new InvalidOperationException(message);
                case HtnNativeStatus.NotFound:
                    return new KeyNotFoundException(message);
                case HtnNativeStatus.Callback:
                    return captured ?? new InvalidOperationException(FreeLogicFailure(error, domain));
                case HtnNativeStatus.Argument:
                    return ForArgument(error, message);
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

        // The C# core's exception for an invalid argument: its parameter name and, for an
        // out-of-range value, the value itself.
        private static Exception ForArgument(HtnNativeError error, string message)
        {
            switch (error.Argument)
            {
                case ArgumentOperator:
                    return error.OperatorKind == OperatorCondition
                        ? new ArgumentOutOfRangeException("op", (ConditionOperator)error.Operator, message)
                        : new ArgumentOutOfRangeException("op", (EffectOperator)error.Operator, message);
                case ArgumentType:
                    return new ArgumentOutOfRangeException("type", (EffectType)(int)error.A, message);
                case ArgumentSourceLine:
                    return new ArgumentOutOfRangeException("sourceLine", (int)error.A, message);
                case ArgumentName:
                    return new ArgumentException(message, "name");
                case ArgumentValue:
                    return new ArgumentException(message, "value");
                case ArgumentDefault:
                    return new ArgumentException(message, "defaultValue");
                case ArgumentLogic:
                    return new ArgumentException(message, "logic");
                case ArgumentLibrary:
                    return new ArgumentException(message, error.GroupKind == GroupEffectSet ? "effectSets" : "constraints");
                case ArgumentConstraintName:
                    return new ArgumentException(message, "constraintName");
                case ArgumentEffectSetName:
                    return new ArgumentException(message, "effectSetName");
                case ArgumentNameOrId:
                    return new ArgumentException(message, "nameOrId");
                case ArgumentCompoundNameOrId:
                    return new ArgumentException(message, "compoundNameOrId");
                case ArgumentActionId:
                    return new ArgumentException(message, "actionId");
                case ArgumentPrefix:
                    return new ArgumentException(message, "prefix");
                case ArgumentId:
                    return new ArgumentException(message, "id");
                case ArgumentScores:
                    return new ArgumentException(message, "scores");
                case ArgumentScoreKey:
                    return new ArgumentException(message, "key");
                case ArgumentDecompositions:
                    return new ArgumentOutOfRangeException("decompositions", message);
                case ArgumentRemainingDecompositions:
                    return new ArgumentOutOfRangeException("remainingDecompositions", message);
                default:
                    return new ArgumentException(string.IsNullOrEmpty(message)
                        ? "Native HTN call failed with status " + HtnNativeStatus.Argument + "."
                        : message);
            }
        }

        // A raw callback (not the adapter's) returned a negative code.
        private static string FreeLogicFailure(HtnNativeError error, NativeDomain domain)
        {
            var code = error.A.ToString(CultureInfo.InvariantCulture);
            if (domain != null && error.Group >= 0 && error.GroupKind == GroupConstraint)
            {
                return "Free-logic constraint '" + domain.ConstraintAt(error.Group).Name + "' failed with code " + code + ".";
            }

            if (domain != null && error.Group >= 0 && error.GroupKind == GroupEffectSet)
            {
                return "Free-logic effect set '" + domain.EffectSetAt(error.Group).Name + "' failed with code " + code + ".";
            }

            return "Free logic of " + Element(error, domain) + " failed with code " + code + ".";
        }

        private static string Element(HtnNativeError error, NativeDomain domain)
        {
            switch (error.ElementKind)
            {
                case ElementMethod when domain != null:
                    return "method '" + domain.MethodId(error.Element) + "'";
                case ElementPrimitive when domain != null:
                    return "primitive '" + domain.PrimitiveId(error.Element) + "'";
                case ElementCompound when domain != null:
                    return "compound '" + domain.CompoundId(error.Element) + "'";
                default:
                    return "a native call";
            }
        }
    }
}
