namespace HtnGraph.Domain
{
    /// <summary>Severity of a validation issue, most severe first.</summary>
    public enum ValidationSeverity
    {
        /// <summary>The domain cannot run as intended.</summary>
        Error,

        /// <summary>The domain runs but probably not as intended.</summary>
        Warning,

        /// <summary>Worth knowing; often intentional.</summary>
        Info,
    }
}
