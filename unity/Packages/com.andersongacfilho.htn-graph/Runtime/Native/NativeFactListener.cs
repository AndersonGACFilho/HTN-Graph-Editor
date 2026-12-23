namespace HtnGraph.Native
{
    using System;
    using System.Collections.Generic;

    /// <summary>
    /// One <see cref="NativeCoreAgent.ListenTo"/> subscription: the native listener writes the facts whose keys the
    /// agent's domain knows; the channel applies the C# rule to the agent's C# blackboard for the others. Disposing
    /// it stops listening.
    /// </summary>
    internal sealed class NativeFactListener : IDisposable
    {
        private bool _disposed;

        public NativeFactListener(NativeCoreAgent agent, NativeSharedFactChannel channel, long id, HashSet<string> accepted, long order)
        {
            Agent = agent;
            Channel = channel;
            Id = id;
            Accepted = accepted;
            Order = order;
        }

        /// <summary>The listening agent.</summary>
        public NativeCoreAgent Agent { get; }

        /// <summary>The channel.</summary>
        public NativeSharedFactChannel Channel { get; }

        /// <summary>The native listener id.</summary>
        public long Id { get; }

        /// <summary>Keys accepted; null accepts every key.</summary>
        public HashSet<string> Accepted { get; }

        /// <summary>Position of the native subscription among the channel's subscriptions.</summary>
        public long Order { get; }

        /// <summary>Whether the listener still writes.</summary>
        public bool IsActive => !_disposed && Agent.IsAlive;

        /// <summary>Stops listening.</summary>
        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            Agent.StopListening(this);
            Channel.Remove(this);
        }
    }
}
