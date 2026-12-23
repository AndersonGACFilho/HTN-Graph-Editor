namespace HtnGraph.Native
{
    using System;
    using System.Collections.Generic;
    using System.Linq;

    /// <summary>
    /// A method chosen by the native planner: its primitives are plan[Start, End); its candidates are the
    /// strategy's order and its failed methods the candidates tried before it. In the remaining records of an
    /// executable plan, the span is rebased on the cursor and <see cref="Opened"/> tells whether execution entered it.
    /// </summary>
    public readonly struct NativeDecomposition
    {
        private static readonly int[] None = Array.Empty<int>();

        private readonly int[] _candidates;

        /// <summary>Creates a record without candidates.</summary>
        /// <param name="method">Method id.</param>
        /// <param name="compound">Compound task id.</param>
        /// <param name="start">First plan index of the span.</param>
        /// <param name="end">Plan index after the span.</param>
        /// <param name="depth">Depth of the compound.</param>
        public NativeDecomposition(int method, int compound, int start, int end, int depth)
            : this(method, compound, start, end, depth, None, 0)
        {
        }

        /// <summary>Creates a record.</summary>
        /// <param name="method">Method id.</param>
        /// <param name="compound">Compound task id.</param>
        /// <param name="start">First plan index of the span.</param>
        /// <param name="end">Plan index after the span.</param>
        /// <param name="depth">Depth of the compound.</param>
        /// <param name="candidates">Method ids in the order the strategy offered them (copied).</param>
        /// <param name="failedCount">Number of failed methods: the first <paramref name="failedCount"/> candidates.</param>
        /// <exception cref="ArgumentNullException">candidates is null.</exception>
        /// <exception cref="ArgumentOutOfRangeException">failedCount is outside [0, candidates.Count].</exception>
        public NativeDecomposition(int method, int compound, int start, int end, int depth, IReadOnlyList<int> candidates, int failedCount)
            : this(method, compound, start, end, depth, candidates, failedCount, false)
        {
        }

        /// <summary>Creates a record with an opened flag.</summary>
        /// <param name="method">Method id.</param>
        /// <param name="compound">Compound task id.</param>
        /// <param name="start">First plan index of the span.</param>
        /// <param name="end">Plan index after the span.</param>
        /// <param name="depth">Depth of the compound.</param>
        /// <param name="candidates">Method ids in the order the strategy offered them (copied).</param>
        /// <param name="failedCount">Number of failed methods: the first <paramref name="failedCount"/> candidates.</param>
        /// <param name="opened">Whether execution entered the span.</param>
        /// <exception cref="ArgumentNullException">candidates is null.</exception>
        /// <exception cref="ArgumentOutOfRangeException">failedCount is outside [0, candidates.Count].</exception>
        public NativeDecomposition(int method, int compound, int start, int end, int depth, IReadOnlyList<int> candidates, int failedCount, bool opened)
        {
            if (candidates == null)
            {
                throw new ArgumentNullException(nameof(candidates));
            }

            if (failedCount < 0 || failedCount > candidates.Count)
            {
                throw new ArgumentOutOfRangeException(nameof(failedCount), failedCount, "The failed count must lie in [0, " + candidates.Count + "].");
            }

            Method = method;
            Compound = compound;
            Start = start;
            End = end;
            Depth = depth;
            _candidates = candidates.ToArray();
            FailedCount = failedCount;
            Opened = opened;
        }

        /// <summary>Method id; see <see cref="NativeDomain.MethodId"/>.</summary>
        public int Method { get; }

        /// <summary>Compound task id; see <see cref="NativeDomain.CompoundId"/>.</summary>
        public int Compound { get; }

        /// <summary>First plan index of the span.</summary>
        public int Start { get; }

        /// <summary>Plan index after the span.</summary>
        public int End { get; }

        /// <summary>Depth of the compound (roots are 0).</summary>
        public int Depth { get; }

        /// <summary>Method ids in the order the strategy offered them.</summary>
        public IReadOnlyList<int> Candidates => _candidates ?? None;

        /// <summary>Number of failed methods.</summary>
        public int FailedCount { get; }

        /// <summary>Whether execution entered the span (remaining records of an executable plan); false in planner output.</summary>
        public bool Opened { get; }

        /// <summary>Method ids tried before <see cref="Method"/> and discarded by backtracking (a prefix of <see cref="Candidates"/>).</summary>
        public IReadOnlyList<int> Failed => Candidates.Take(FailedCount).ToArray();
    }
}
