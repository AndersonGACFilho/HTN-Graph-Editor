namespace HtnGraph.Native
{
    /// <summary>A method chosen by the native planner: its primitives are plan[Start, End).</summary>
    public readonly struct NativeDecomposition
    {
        /// <summary>Creates a record.</summary>
        /// <param name="method">Method id.</param>
        /// <param name="compound">Compound task id.</param>
        /// <param name="start">First plan index of the span.</param>
        /// <param name="end">Plan index after the span.</param>
        /// <param name="depth">Depth of the compound.</param>
        public NativeDecomposition(int method, int compound, int start, int end, int depth)
        {
            Method = method;
            Compound = compound;
            Start = start;
            End = end;
            Depth = depth;
        }

        /// <summary>Method id; see <see cref="NativeDomain.MethodId"/>.</summary>
        public int Method { get; }

        /// <summary>Compound task id; see <see cref="NativeDomain.TaskId"/>.</summary>
        public int Compound { get; }

        /// <summary>First plan index of the span.</summary>
        public int Start { get; }

        /// <summary>Plan index after the span.</summary>
        public int End { get; }

        /// <summary>Depth of the compound (roots are 0).</summary>
        public int Depth { get; }
    }
}
