namespace HtnGraph
{
    using System;
    using System.IO;

    /// <summary>Immutable description of where the code of a free-logic element lives.</summary>
    public sealed class FreeLogicOrigin : IEquatable<FreeLogicOrigin>
    {
        private FreeLogicOrigin(FreeLogicKind kind, Type logicType, string sourceFile, int sourceLine)
        {
            Kind = kind;
            LogicType = logicType;
            SourceFile = sourceFile;
            SourceLine = sourceLine;
        }

        /// <summary>Lambda or class.</summary>
        public FreeLogicKind Kind { get; }

        /// <summary>The subclass for Class; null for Lambda.</summary>
        public Type LogicType { get; }

        /// <summary>File captured by the compiler for Lambda ("" when unknown); "" for Class.</summary>
        public string SourceFile { get; }

        /// <summary>Line captured by the compiler for Lambda (0 when unknown); 0 for Class.</summary>
        public int SourceLine { get; }

        /// <summary>Whether a non-empty file and a positive line are known.</summary>
        public bool HasSourceLocation => SourceFile.Length > 0 && SourceLine > 0;

        /// <summary>Origin of a lambda, with the file and line captured at its call site.</summary>
        /// <param name="sourceFile">Compile-time path of the file, kept verbatim; null is stored as "".</param>
        /// <param name="sourceLine">Line of the call; 0 when unknown.</param>
        /// <returns>The origin.</returns>
        /// <exception cref="ArgumentOutOfRangeException">sourceLine is negative.</exception>
        public static FreeLogicOrigin ForLambda(string sourceFile, int sourceLine)
        {
            if (sourceLine < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(sourceLine), sourceLine, "Source line must not be negative");
            }

            return new FreeLogicOrigin(FreeLogicKind.Lambda, null, sourceFile ?? string.Empty, sourceLine);
        }

        /// <summary>Origin of a ConstraintBase or EffectBase subclass.</summary>
        /// <param name="logicType">The subclass.</param>
        /// <returns>The origin.</returns>
        /// <exception cref="ArgumentNullException">logicType is null.</exception>
        public static FreeLogicOrigin ForClass(Type logicType)
        {
            return new FreeLogicOrigin(FreeLogicKind.Class, logicType ?? throw new ArgumentNullException(nameof(logicType)), string.Empty, 0);
        }

        /// <summary>Same kind, type, file (ordinal) and line.</summary>
        /// <param name="other">The origin to compare with.</param>
        /// <returns>Whether both origins are the same.</returns>
        public bool Equals(FreeLogicOrigin other)
        {
            return other != null && Kind == other.Kind && LogicType == other.LogicType
                && string.Equals(SourceFile, other.SourceFile, StringComparison.Ordinal) && SourceLine == other.SourceLine;
        }

        /// <inheritdoc/>
        public override bool Equals(object obj)
        {
            return Equals(obj as FreeLogicOrigin);
        }

        /// <inheritdoc/>
        public override int GetHashCode()
        {
            unchecked
            {
                var hash = ((int)Kind * 397) ^ (LogicType != null ? LogicType.GetHashCode() : 0);
                hash = (hash * 397) ^ StringComparer.Ordinal.GetHashCode(SourceFile);
                return (hash * 397) ^ SourceLine;
            }
        }

        /// <summary>"lambda at Domain.cs:42", "lambda (source unknown)" or "class Game.Npc.LowHealth".</summary>
        /// <returns>The text.</returns>
        public override string ToString()
        {
            if (Kind == FreeLogicKind.Class)
            {
                return "class " + LogicType.FullName;
            }

            return HasSourceLocation ? "lambda at " + Path.GetFileName(SourceFile) + ":" + SourceLine : "lambda (source unknown)";
        }
    }
}
