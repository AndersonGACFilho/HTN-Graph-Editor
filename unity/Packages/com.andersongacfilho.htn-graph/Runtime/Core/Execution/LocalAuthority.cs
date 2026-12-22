namespace HtnGraph.Execution
{
    /// <summary>Authority of a game without networking: always true.</summary>
    public sealed class LocalAuthority : IAuthority
    {
        private LocalAuthority()
        {
        }

        /// <summary>The shared instance; stateless.</summary>
        public static LocalAuthority Instance { get; } = new LocalAuthority();

        /// <summary>Always true.</summary>
        public bool HasAuthority => true;
    }
}
