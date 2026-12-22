namespace HtnGraph.Planning
{
    using System;
    using System.Collections.Generic;
    using HtnGraph.Domain;

    /// <summary>Records that a method decomposed a compound task over a half-open plan span.</summary>
    public sealed class MethodDecomposition : IEquatable<MethodDecomposition>
    {
        /// <summary>Creates a record.</summary>
        /// <param name="method">The method applied.</param>
        /// <param name="compoundTask">The compound task the method decomposed.</param>
        /// <param name="startIndex">First plan position produced by the method.</param>
        /// <param name="endIndex">Position after the last one produced.</param>
        /// <param name="depth">Decomposition depth of the compound task.</param>
        /// <param name="candidates">Feasible methods in the order the strategy offered them.</param>
        /// <param name="failed">Methods tried before the chosen one whose decomposition failed.</param>
        /// <param name="opened">Whether execution has entered the span.</param>
        /// <exception cref="ArgumentNullException">A reference argument is null.</exception>
        /// <exception cref="ArgumentOutOfRangeException">
        /// Indices are negative, <paramref name="endIndex"/> is below <paramref name="startIndex"/>, or
        /// <paramref name="depth"/> is negative.
        /// </exception>
        public MethodDecomposition(
            Method method,
            CompoundTask compoundTask,
            int startIndex,
            int endIndex,
            int depth,
            IReadOnlyList<Method> candidates,
            IReadOnlyList<Method> failed,
            bool opened = false)
        {
            if (startIndex < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(startIndex), startIndex, "The start index must not be negative.");
            }

            if (endIndex < startIndex)
            {
                throw new ArgumentOutOfRangeException(nameof(endIndex), endIndex, "The end index must not be below the start index.");
            }

            if (depth < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(depth), depth, "The depth must not be negative.");
            }

            Method = method ?? throw new ArgumentNullException(nameof(method));
            CompoundTask = compoundTask ?? throw new ArgumentNullException(nameof(compoundTask));
            Candidates = candidates ?? throw new ArgumentNullException(nameof(candidates));
            Failed = failed ?? throw new ArgumentNullException(nameof(failed));
            StartIndex = startIndex;
            EndIndex = endIndex;
            Depth = depth;
            Opened = opened;
        }

        /// <summary>The method applied.</summary>
        public Method Method { get; }

        /// <summary>The compound task the method decomposed.</summary>
        public CompoundTask CompoundTask { get; }

        /// <summary>First plan position produced by the method, nested methods included.</summary>
        public int StartIndex { get; }

        /// <summary>Position after the last one produced; equals <see cref="StartIndex"/> for a method without primitives.</summary>
        public int EndIndex { get; }

        /// <summary>Decomposition depth of <see cref="CompoundTask"/>; 0 for a root.</summary>
        public int Depth { get; }

        /// <summary>Feasible methods in the order the strategy offered them.</summary>
        public IReadOnlyList<Method> Candidates { get; }

        /// <summary>Methods tried before <see cref="Method"/> whose decomposition failed.</summary>
        public IReadOnlyList<Method> Failed { get; }

        /// <summary>Whether execution has entered the span; set by the executable plan, false in planner output.</summary>
        public bool Opened { get; }

        /// <summary>True when the span holds no primitive task.</summary>
        public bool IsEmpty => StartIndex == EndIndex;

        /// <summary>Returns a copy with a new span and opened flag.</summary>
        /// <param name="startIndex">New start index.</param>
        /// <param name="endIndex">New end index.</param>
        /// <param name="opened">New opened flag.</param>
        /// <returns>The copy.</returns>
        public MethodDecomposition Rebased(int startIndex, int endIndex, bool opened)
        {
            return new MethodDecomposition(Method, CompoundTask, startIndex, endIndex, Depth, Candidates, Failed, opened);
        }

        /// <summary>
        /// Value equality: same method and task instances, same indices, depth and flag, same candidate
        /// and failed sequences.
        /// </summary>
        /// <param name="other">The record to compare with.</param>
        /// <returns>Whether both records are equal.</returns>
        public bool Equals(MethodDecomposition other)
        {
            return other != null
                && ReferenceEquals(Method, other.Method)
                && ReferenceEquals(CompoundTask, other.CompoundTask)
                && StartIndex == other.StartIndex
                && EndIndex == other.EndIndex
                && Depth == other.Depth
                && Opened == other.Opened
                && SameSequence(Candidates, other.Candidates)
                && SameSequence(Failed, other.Failed);
        }

        /// <inheritdoc/>
        public override bool Equals(object obj)
        {
            return Equals(obj as MethodDecomposition);
        }

        /// <inheritdoc/>
        public override int GetHashCode()
        {
            unchecked
            {
                var hash = Method.GetHashCode();
                hash = (hash * 397) ^ CompoundTask.GetHashCode();
                hash = (hash * 397) ^ StartIndex;
                hash = (hash * 397) ^ EndIndex;
                return (hash * 397) ^ Depth;
            }
        }

        /// <summary>"method [start,end) depth d".</summary>
        /// <returns>The text.</returns>
        public override string ToString()
        {
            return Method.Id + " [" + StartIndex + "," + EndIndex + ") depth " + Depth;
        }

        private static bool SameSequence(IReadOnlyList<Method> first, IReadOnlyList<Method> second)
        {
            if (first.Count != second.Count)
            {
                return false;
            }

            for (var i = 0; i < first.Count; i++)
            {
                if (!ReferenceEquals(first[i], second[i]))
                {
                    return false;
                }
            }

            return true;
        }
    }
}
