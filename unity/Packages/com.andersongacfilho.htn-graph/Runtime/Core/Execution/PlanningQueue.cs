namespace HtnGraph.Execution
{
    using System;
    using System.Collections.Generic;
    using System.Diagnostics;
    using HtnGraph.Events;

    /// <summary>
    /// Defers replans beyond a per-frame budget to later frames; one queue per world. Call
    /// <see cref="ProcessFrame"/> once per frame before the world's agents tick: if it is never
    /// called, queued agents wait indefinitely.
    /// </summary>
    public sealed class PlanningQueue
    {
        /// <summary>Default number of plans built per frame.</summary>
        public const int DefaultMaxPlansPerFrame = 4;

        private readonly int _maxPlansPerFrame;
        private readonly double _maxMillisecondsPerFrame;
        private readonly Func<TimeSpan> _clock;
        private readonly Queue<Ticket> _order = new Queue<Ticket>();
        private readonly Dictionary<HtnAgent, long> _tickets = new Dictionary<HtnAgent, long>();
        private long _nextTicket;

        /// <summary>Creates a queue.</summary>
        /// <param name="maxPlansPerFrame">Plans built per ProcessFrame call; at least 1.</param>
        /// <param name="maxMillisecondsPerFrame">Planning time per call after which the rest waits; 0 means no time limit.</param>
        /// <param name="clock">Monotonic clock; defaults to a Stopwatch-based clock.</param>
        /// <exception cref="ArgumentOutOfRangeException">maxPlansPerFrame is below 1, or maxMillisecondsPerFrame is negative or NaN.</exception>
        public PlanningQueue(int maxPlansPerFrame = DefaultMaxPlansPerFrame, double maxMillisecondsPerFrame = 0, Func<TimeSpan> clock = null)
        {
            if (maxPlansPerFrame < 1)
            {
                throw new ArgumentOutOfRangeException(nameof(maxPlansPerFrame), maxPlansPerFrame, "Must be at least 1.");
            }

            if (double.IsNaN(maxMillisecondsPerFrame) || maxMillisecondsPerFrame < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(maxMillisecondsPerFrame), maxMillisecondsPerFrame, "Must not be negative.");
            }

            _maxPlansPerFrame = maxPlansPerFrame;
            _maxMillisecondsPerFrame = maxMillisecondsPerFrame;
            _clock = clock ?? StopwatchClock;
        }

        /// <summary>Agents waiting for a plan.</summary>
        public int PendingCount => _tickets.Count;

        /// <summary>Raised after each ProcessFrame with what it did.</summary>
        public HtnEvent<PlanningQueueFrame> FrameProcessed { get; } = new HtnEvent<PlanningQueueFrame>();

        /// <summary>Whether an agent is waiting.</summary>
        /// <param name="agent">The agent.</param>
        /// <returns>Whether it is queued.</returns>
        public bool IsQueued(HtnAgent agent)
        {
            return agent != null && _tickets.ContainsKey(agent);
        }

        /// <summary>
        /// Builds plans for waiting agents in FIFO order within the budget, dropping agents stopped,
        /// disposed or without authority; always builds at least one plan when an agent is waiting.
        /// </summary>
        /// <returns>The number of plans built.</returns>
        public int ProcessFrame()
        {
            var start = _clock();
            var built = 0;
            while (built < _maxPlansPerFrame && TryDequeue(out var agent))
            {
                if (agent.IsDisposed || agent.IsStopped || !agent.Authority.HasAuthority)
                {
                    continue;
                }

                agent.PlanFromQueue();
                built++;
                if (_maxMillisecondsPerFrame > 0 && (_clock() - start).TotalMilliseconds >= _maxMillisecondsPerFrame)
                {
                    break;
                }
            }

            if (FrameProcessed.HasSubscribers)
            {
                FrameProcessed.Invoke(new PlanningQueueFrame(built, PendingCount, _clock() - start));
            }

            return built;
        }

        internal void Enqueue(HtnAgent agent)
        {
            if (_tickets.ContainsKey(agent))
            {
                return;
            }

            var ticket = _nextTicket++;
            _tickets.Add(agent, ticket);
            _order.Enqueue(new Ticket(agent, ticket));
        }

        internal void Remove(HtnAgent agent)
        {
            _tickets.Remove(agent);
        }

        private static TimeSpan StopwatchClock()
        {
            return TimeSpan.FromTicks((long)(Stopwatch.GetTimestamp() * ((double)TimeSpan.TicksPerSecond / Stopwatch.Frequency)));
        }

        private bool TryDequeue(out HtnAgent agent)
        {
            while (_order.Count > 0)
            {
                var next = _order.Dequeue();
                if (_tickets.TryGetValue(next.Agent, out var ticket) && ticket == next.Number)
                {
                    _tickets.Remove(next.Agent);
                    agent = next.Agent;
                    return true;
                }
            }

            agent = null;
            return false;
        }

        private readonly struct Ticket
        {
            public Ticket(HtnAgent agent, long number)
            {
                Agent = agent;
                Number = number;
            }

            public HtnAgent Agent { get; }

            public long Number { get; }
        }
    }
}
