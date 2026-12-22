namespace HtnGraph.Tests.Execution
{
    using System;
    using HtnGraph.Domain;
    using HtnGraph.Execution;
    using HtnGraph.World;
    using NUnit.Framework;

    /// <summary>Tests of the action lifecycle: call order, states, abort and errors.</summary>
    public class ActionExecutionTests
    {
        private static readonly PrimitiveTask Aim = new PrimitiveTask("aim", "Aim", "test.aim");

        /// <summary>The first tick calls OnStart, then Tick.</summary>
        [Test]
        public void Tick_FirstCall_CallsOnStartBeforeTick()
        {
            var action = new RecordingAction(TaskStatus.Running);
            new ActionExecution(Aim, action).Tick(Context());

            Assert.That(action.Calls, Is.EqualTo(new[] { "OnStart", "Tick" }));
        }

        /// <summary>OnStart runs once per execution.</summary>
        [Test]
        public void Tick_SecondCall_DoesNotCallOnStartAgain()
        {
            var action = new RecordingAction(TaskStatus.Running, TaskStatus.Running);
            var execution = new ActionExecution(Aim, action);
            execution.Tick(Context());
            execution.Tick(Context());

            Assert.That(action.Calls, Is.EqualTo(new[] { "OnStart", "Tick", "Tick" }));
        }

        /// <summary>A Running tick leaves the execution running.</summary>
        [Test]
        public void Tick_Running_StateIsRunning()
        {
            var execution = new ActionExecution(Aim, new RecordingAction(TaskStatus.Running));
            execution.Tick(Context());

            Assert.That(execution.State, Is.EqualTo(ActionExecutionState.Running));
        }

        /// <summary>A Success tick calls OnEnd with Success.</summary>
        [Test]
        public void Tick_Success_CallsOnEndWithSuccess()
        {
            var action = new RecordingAction(TaskStatus.Success);
            new ActionExecution(Aim, action).Tick(Context());

            Assert.That(action.Calls, Is.EqualTo(new[] { "OnStart", "Tick", "OnEnd:Success" }));
        }

        /// <summary>A Failure tick calls OnEnd with Failure.</summary>
        [Test]
        public void Tick_Failure_CallsOnEndWithFailure()
        {
            var action = new RecordingAction(TaskStatus.Failure);
            new ActionExecution(Aim, action).Tick(Context());

            Assert.That(action.Calls, Is.EqualTo(new[] { "OnStart", "Tick", "OnEnd:Failure" }));
        }

        /// <summary>Ticking an ended execution fails.</summary>
        [Test]
        public void Tick_AfterEnded_ThrowsInvalidOperationException()
        {
            var execution = new ActionExecution(Aim, new RecordingAction(TaskStatus.Success));
            execution.Tick(Context());

            Assert.That(
                () => execution.Tick(Context()),
                Throws.InvalidOperationException.With.Message.EqualTo("Action 'test.aim' of task 'aim' has already ended."));
        }

        /// <summary>A status outside the enum fails.</summary>
        [Test]
        public void Tick_UndefinedStatus_ThrowsInvalidOperationException()
        {
            var execution = new ActionExecution(Aim, new RecordingAction((TaskStatus)7));

            Assert.That(
                () => execution.Tick(Context()),
                Throws.InvalidOperationException.With.Message.EqualTo("Action 'test.aim' returned undefined status 7."));
        }

        /// <summary>An OnStart that throws leaves the execution not started.</summary>
        [Test]
        public void Tick_OnStartThrows_StateStaysNotStarted()
        {
            var execution = new ActionExecution(Aim, new RecordingAction { ThrowOnStart = true });
            Swallow(() => execution.Tick(Context()));

            Assert.That(execution.State, Is.EqualTo(ActionExecutionState.NotStarted));
        }

        /// <summary>A Tick that throws leaves the execution running.</summary>
        [Test]
        public void Tick_TickThrows_StateIsRunning()
        {
            var execution = new ActionExecution(Aim, new RecordingAction { ThrowOnTick = true });
            Swallow(() => execution.Tick(Context()));

            Assert.That(execution.State, Is.EqualTo(ActionExecutionState.Running));
        }

        /// <summary>Aborting a running execution calls OnAbort.</summary>
        [Test]
        public void Abort_Running_CallsOnAbort()
        {
            var action = new RecordingAction(TaskStatus.Running);
            var execution = new ActionExecution(Aim, action);
            execution.Tick(Context());
            execution.Abort(Context());

            Assert.That(action.Calls, Does.Contain("OnAbort"));
        }

        /// <summary>Aborting replaces OnEnd.</summary>
        [Test]
        public void Abort_Running_DoesNotCallOnEnd()
        {
            var action = new RecordingAction(TaskStatus.Running);
            var execution = new ActionExecution(Aim, action);
            execution.Tick(Context());
            execution.Abort(Context());

            Assert.That(action.Calls, Has.None.StartsWith("OnEnd"));
        }

        /// <summary>An execution that never started cannot be aborted.</summary>
        [Test]
        public void Abort_NotStarted_ReturnsFalse()
        {
            var execution = new ActionExecution(Aim, new RecordingAction());

            Assert.That(execution.Abort(Context()), Is.False);
        }

        /// <summary>An ended execution cannot be aborted.</summary>
        [Test]
        public void Abort_Ended_ReturnsFalse()
        {
            var execution = new ActionExecution(Aim, new RecordingAction(TaskStatus.Success));
            execution.Tick(Context());

            Assert.That(execution.Abort(Context()), Is.False);
        }

        /// <summary>A second abort does nothing.</summary>
        [Test]
        public void Abort_Twice_CallsOnAbortOnce()
        {
            var action = new RecordingAction(TaskStatus.Running);
            var execution = new ActionExecution(Aim, action);
            execution.Tick(Context());
            execution.Abort(Context());
            execution.Abort(Context());

            Assert.That(action.Calls.FindAll(call => call == "OnAbort"), Has.Count.EqualTo(1));
        }

        private static AgentContext Context()
        {
            return new AgentContext("agent", new WorldState(), new Random(1));
        }

        private static void Swallow(Action call)
        {
            try
            {
                call();
            }
            catch (InvalidOperationException)
            {
            }
        }
    }
}
