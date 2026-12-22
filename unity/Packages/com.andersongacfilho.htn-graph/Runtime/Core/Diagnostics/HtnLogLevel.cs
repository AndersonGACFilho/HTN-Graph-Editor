namespace HtnGraph.Diagnostics
{
    /// <summary>Severity of a log line.</summary>
    public enum HtnLogLevel
    {
        /// <summary>Planner trace and per-tick task statuses.</summary>
        Debug,

        /// <summary>Replans, plans, failures, aborts and goal stops.</summary>
        Info,

        /// <summary>Empty plans, unplanned roots, depth limits and stops without a goal.</summary>
        Warning,

        /// <summary>Errors.</summary>
        Error,
    }
}
