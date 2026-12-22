namespace HtnGraph.Tests.Support
{
    using HtnGraph.Execution;
    using UnityEngine;

    /// <summary>Switchable authority component.</summary>
    public sealed class TestAuthority : MonoBehaviour, IAuthority
    {
        /// <summary>Answer returned by HasAuthority.</summary>
        public bool Granted = true;

        /// <inheritdoc/>
        public bool HasAuthority => Granted;
    }
}
