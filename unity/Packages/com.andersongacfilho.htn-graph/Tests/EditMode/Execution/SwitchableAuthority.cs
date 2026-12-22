namespace HtnGraph.Tests.Execution
{
    using HtnGraph.Execution;

    /// <summary>Authority double whose answer the test sets.</summary>
    internal sealed class SwitchableAuthority : IAuthority
    {
        /// <inheritdoc/>
        public bool HasAuthority { get; set; } = true;
    }
}
