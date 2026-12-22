namespace HtnGraph.Tests.Events
{
    using System;
    using System.Collections.Generic;
    using System.Threading;
    using HtnGraph.Events;
    using NUnit.Framework;
    using UnityEngine.TestTools.Constraints;
    using Is = UnityEngine.TestTools.Constraints.Is;

    /// <summary>Tests of the event primitive: order, snapshot, exceptions, tokens and threading.</summary>
    public class HtnEventTests
    {
        /// <summary>A new event has no subscribers.</summary>
        [Test]
        public void HasSubscribers_NewEvent_IsFalse()
        {
            Assert.That(new HtnEvent<int>().HasSubscribers, Is.False);
        }

        /// <summary>Subscribing makes it have subscribers.</summary>
        [Test]
        public void HasSubscribers_AfterSubscribe_IsTrue()
        {
            var evt = new HtnEvent<int>();
            evt.Subscribe(_ => { });

            Assert.That(evt.HasSubscribers, Is.True);
        }

        /// <summary>Disposing the only token removes the subscription.</summary>
        [Test]
        public void HasSubscribers_AfterTokenDisposed_IsFalse()
        {
            var evt = new HtnEvent<int>();
            evt.Subscribe(_ => { }).Dispose();

            Assert.That(evt.HasSubscribers, Is.False);
        }

        /// <summary>A null handler is rejected.</summary>
        [Test]
        public void Subscribe_NullHandler_ThrowsArgumentNullException()
        {
            Assert.Throws<ArgumentNullException>(() => new HtnEvent<int>().Subscribe(null));
        }

        /// <summary>Invoking without subscribers does nothing.</summary>
        [Test]
        public void Invoke_NoSubscribers_DoesNothing()
        {
            Assert.DoesNotThrow(() => new HtnEvent<int>().Invoke(1));
        }

        /// <summary>Handlers run in subscription order.</summary>
        [Test]
        public void Invoke_ThreeHandlers_CallsInSubscriptionOrder()
        {
            var calls = new List<string>();
            var evt = new HtnEvent<int>();
            evt.Subscribe(_ => calls.Add("a"));
            evt.Subscribe(_ => calls.Add("b"));
            evt.Subscribe(_ => calls.Add("c"));
            evt.Invoke(0);

            Assert.That(calls, Is.EqualTo(new[] { "a", "b", "c" }));
        }

        /// <summary>The payload reaches the handler.</summary>
        [Test]
        public void Invoke_Payload_ReachesHandler()
        {
            var received = 0;
            var evt = new HtnEvent<int>();
            evt.Subscribe(value => received = value);
            evt.Invoke(42);

            Assert.That(received, Is.EqualTo(42));
        }

        /// <summary>A handler subscribed during an invocation is not called in it.</summary>
        [Test]
        public void Invoke_HandlerSubscribesAnother_NewHandlerNotCalledThisTime()
        {
            var lateCalls = 0;
            var evt = new HtnEvent<int>();
            evt.Subscribe(_ => evt.Subscribe(__ => lateCalls++));
            evt.Invoke(0);

            Assert.That(lateCalls, Is.EqualTo(0));
        }

        /// <summary>A handler subscribed during an invocation is called in the next one.</summary>
        [Test]
        public void Invoke_HandlerSubscribesAnother_NewHandlerCalledNextTime()
        {
            var lateCalls = 0;
            var subscribed = false;
            var evt = new HtnEvent<int>();
            evt.Subscribe(_ =>
            {
                if (!subscribed)
                {
                    subscribed = true;
                    evt.Subscribe(__ => lateCalls++);
                }
            });
            evt.Invoke(0);
            evt.Invoke(0);

            Assert.That(lateCalls, Is.EqualTo(1));
        }

        /// <summary>A handler disposed during an invocation is still called in it.</summary>
        [Test]
        public void Invoke_HandlerDisposesLaterHandler_LaterHandlerStillCalledThisTime()
        {
            var laterCalls = 0;
            IDisposable later = null;
            var evt = new HtnEvent<int>();
            evt.Subscribe(_ => later.Dispose());
            later = evt.Subscribe(_ => laterCalls++);
            evt.Invoke(0);

            Assert.That(laterCalls, Is.EqualTo(1));
        }

        /// <summary>A handler that disposes itself is not called next time.</summary>
        [Test]
        public void Invoke_HandlerDisposesItself_NotCalledNextTime()
        {
            var calls = 0;
            IDisposable token = null;
            var evt = new HtnEvent<int>();
            token = evt.Subscribe(_ =>
            {
                calls++;
                token.Dispose();
            });
            evt.Invoke(0);
            evt.Invoke(0);

            Assert.That(calls, Is.EqualTo(1));
        }

        /// <summary>A throwing handler stops the invocation.</summary>
        [Test]
        public void Invoke_HandlerThrows_LaterHandlersNotCalled()
        {
            var laterCalls = 0;
            var evt = new HtnEvent<int>();
            evt.Subscribe(_ => throw new InvalidOperationException("boom"));
            evt.Subscribe(_ => laterCalls++);
            try
            {
                evt.Invoke(0);
            }
            catch (InvalidOperationException)
            {
            }

            Assert.That(laterCalls, Is.EqualTo(0));
        }

        /// <summary>The handler's exception reaches the caller unchanged.</summary>
        [Test]
        public void Invoke_HandlerThrows_ExceptionReachesCaller()
        {
            var evt = new HtnEvent<int>();
            evt.Subscribe(_ => throw new InvalidOperationException("boom"));

            Assert.That(() => evt.Invoke(0), Throws.InvalidOperationException.With.Message.EqualTo("boom"));
        }

        /// <summary>The same delegate subscribed twice is called twice.</summary>
        [Test]
        public void Invoke_SameDelegateSubscribedTwice_CalledTwice()
        {
            var calls = 0;
            Action<int> handler = _ => calls++;
            var evt = new HtnEvent<int>();
            evt.Subscribe(handler);
            evt.Subscribe(handler);
            evt.Invoke(0);

            Assert.That(calls, Is.EqualTo(2));
        }

        /// <summary>Disposing one of two subscriptions of one delegate keeps the other.</summary>
        [Test]
        public void Dispose_OneOfTwoSubscriptionsOfSameDelegate_OtherStillCalled()
        {
            var calls = 0;
            Action<int> handler = _ => calls++;
            var evt = new HtnEvent<int>();
            var first = evt.Subscribe(handler);
            evt.Subscribe(handler);
            first.Dispose();
            evt.Invoke(0);

            Assert.That(calls, Is.EqualTo(1));
        }

        /// <summary>Disposing twice does nothing more.</summary>
        [Test]
        public void Dispose_Twice_DoesNothing()
        {
            var evt = new HtnEvent<int>();
            var token = evt.Subscribe(_ => { });
            evt.Subscribe(_ => { });
            token.Dispose();
            token.Dispose();

            Assert.That(evt.HasSubscribers, Is.True);
        }

        /// <summary>A using scope removes the subscription even when its body throws.</summary>
        [Test]
        public void Dispose_InsideUsingWhenBodyThrows_RemovesSubscription()
        {
            var evt = new HtnEvent<int>();
            try
            {
                using (evt.Subscribe(_ => { }))
                {
                    throw new InvalidOperationException("boom");
                }
            }
            catch (InvalidOperationException)
            {
            }

            Assert.That(evt.HasSubscribers, Is.False);
        }

        /// <summary>A nested invocation uses the subscriptions current at its own start.</summary>
        [Test]
        public void Invoke_ReentrantInvoke_NestedCallUsesCurrentSubscriptions()
        {
            var lateCalls = 0;
            var evt = new HtnEvent<int>();
            evt.Subscribe(depth =>
            {
                if (depth == 0)
                {
                    evt.Subscribe(_ => lateCalls++);
                    evt.Invoke(1);
                }
            });
            evt.Invoke(0);

            Assert.That(lateCalls, Is.EqualTo(1));
        }

        /// <summary>Invoking three subscribers allocates nothing.</summary>
        [Test]
        public void Invoke_ThreeSubscribers_DoesNotAllocate()
        {
            var sum = 0;
            var evt = new HtnEvent<int>();
            evt.Subscribe(value => sum += value);
            evt.Subscribe(value => sum -= value);
            evt.Subscribe(value => sum += value);
            evt.Invoke(1);

            Assert.That(() => evt.Invoke(1), Is.Not.AllocatingGCMemory());
        }

        /// <summary>Two events never share subscribers.</summary>
        [Test]
        public void Subscribe_TwoEvents_DoNotShareSubscribers()
        {
            var first = new HtnEvent<int>();
            first.Subscribe(_ => { });

            Assert.That(new HtnEvent<int>().HasSubscribers, Is.False);
        }

        /// <summary>Concurrent subscribe and dispose keep a consistent number of subscriptions.</summary>
        [Test]
        public void SubscribeAndDispose_ConcurrentThreads_KeepsConsistentCount()
        {
            const int ThreadCount = 4;
            const int PerThread = 1000;
            var calls = 0;
            var evt = new HtnEvent<int>();
            var threads = new Thread[ThreadCount];
            for (var t = 0; t < ThreadCount; t++)
            {
                threads[t] = new Thread(() =>
                {
                    for (var i = 0; i < PerThread; i++)
                    {
                        var token = evt.Subscribe(_ => Interlocked.Increment(ref calls));
                        if (i % 2 == 0)
                        {
                            token.Dispose();
                        }
                    }
                });
                threads[t].Start();
            }

            foreach (var thread in threads)
            {
                thread.Join();
            }

            evt.Invoke(0);

            Assert.That(calls, Is.EqualTo(ThreadCount * PerThread / 2));
        }
    }
}
