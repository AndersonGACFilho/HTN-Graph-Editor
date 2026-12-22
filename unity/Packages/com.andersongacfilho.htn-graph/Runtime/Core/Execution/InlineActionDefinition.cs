namespace HtnGraph.Execution
{
    using System;

    /// <summary>A lambda action declared in DomainBuilder with PrimitiveBuilder.Do(tick).</summary>
    public sealed class InlineActionDefinition
    {
        /// <summary>Creates a definition.</summary>
        /// <param name="actionId">Generated action ID.</param>
        /// <param name="tick">The lambda.</param>
        /// <param name="sourceFile">File where the lambda was written.</param>
        /// <param name="sourceLine">Line where the lambda was written.</param>
        /// <exception cref="ArgumentNullException">actionId or tick is null.</exception>
        public InlineActionDefinition(string actionId, Func<AgentContext, TaskStatus> tick, string sourceFile, int sourceLine)
        {
            ActionId = actionId ?? throw new ArgumentNullException(nameof(actionId));
            Tick = tick ?? throw new ArgumentNullException(nameof(tick));
            SourceFile = sourceFile ?? string.Empty;
            SourceLine = sourceLine;
        }

        /// <summary>Generated action ID: "inline." followed by the primitive ID with "/" replaced by ".".</summary>
        public string ActionId { get; }

        /// <summary>The lambda.</summary>
        public Func<AgentContext, TaskStatus> Tick { get; }

        /// <summary>File where the lambda was written ([CallerFilePath]); used later by the editor's code preview.</summary>
        public string SourceFile { get; }

        /// <summary>Line where the lambda was written ([CallerLineNumber]).</summary>
        public int SourceLine { get; }
    }
}
