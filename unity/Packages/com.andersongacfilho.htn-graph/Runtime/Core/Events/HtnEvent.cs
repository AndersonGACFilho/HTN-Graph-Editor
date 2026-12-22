namespace HtnGraph.Events
{
    using System;
    using System.Threading;

    /// <summary>Multicast event with disposable, scoped subscriptions.</summary>
    /// <typeparam name="T">Payload type; use a readonly struct or immutable class for several values.</typeparam>
    public sealed class HtnEvent<T>
    {
        private readonly object _gate = new object();
        private Entry[] _entries = Array.Empty<Entry>();

        /// <summary>Creates an event with no subscriber.</summary>
        public HtnEvent()
        {
        }

        /// <summary>
        /// Whether at least one subscription is active; publishers check it before building a payload.
        /// </summary>
        public bool HasSubscribers => Volatile.Read(ref _entries).Length > 0;

        /// <summary>Adds a handler; disposing the returned token removes exactly this subscription.</summary>
        /// <param name="handler">The handler.</param>
        /// <returns>The subscription token.</returns>
        /// <exception cref="ArgumentNullException">handler is null.</exception>
        public IDisposable Subscribe(Action<T> handler)
        {
            if (handler == null)
            {
                throw new ArgumentNullException(nameof(handler));
            }

            var token = new Subscription(this);
            lock (_gate)
            {
                var current = _entries;
                var next = new Entry[current.Length + 1];
                Array.Copy(current, next, current.Length);
                next[current.Length] = new Entry(token, handler);
                Volatile.Write(ref _entries, next);
            }

            return token;
        }

        /// <summary>Calls every handler subscribed at the moment of the call, in subscription order.</summary>
        /// <param name="payload">The payload passed to every handler.</param>
        public void Invoke(T payload)
        {
            var entries = Volatile.Read(ref _entries);
            for (var i = 0; i < entries.Length; i++)
            {
                entries[i].Handler(payload);
            }
        }

        private void Remove(Subscription token)
        {
            lock (_gate)
            {
                var current = _entries;
                var index = Array.FindIndex(current, entry => ReferenceEquals(entry.Token, token));
                if (index < 0)
                {
                    return;
                }

                var next = new Entry[current.Length - 1];
                Array.Copy(current, 0, next, 0, index);
                Array.Copy(current, index + 1, next, index, current.Length - index - 1);
                Volatile.Write(ref _entries, next);
            }
        }

        private readonly struct Entry
        {
            public Entry(Subscription token, Action<T> handler)
            {
                Token = token;
                Handler = handler;
            }

            public Subscription Token { get; }

            public Action<T> Handler { get; }
        }

        private sealed class Subscription : IDisposable
        {
            private HtnEvent<T> _owner;

            public Subscription(HtnEvent<T> owner)
            {
                _owner = owner;
            }

            public void Dispose()
            {
                Interlocked.Exchange(ref _owner, null)?.Remove(this);
            }
        }
    }
}
