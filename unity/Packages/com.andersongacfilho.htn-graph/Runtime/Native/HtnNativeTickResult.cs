namespace HtnGraph.Native
{
    using System;
    using System.Runtime.InteropServices;

    /// <summary>Blittable mirror of <c>htn_tick_result</c> (ABI 8): the result of one agent tick, a view valid until the agent's next tick, root change or destruction.</summary>
    [StructLayout(LayoutKind.Sequential)]
    public struct HtnNativeTickResult
    {
        /// <summary>Number of the tick.</summary>
        public long TickIndex;

        /// <summary>The primitive executed, -1 when none.</summary>
        public int Task;

        /// <summary>Status code, -1 when no action ran.</summary>
        public int Status;

        /// <summary>Replan trigger code when a plan was adopted in the tick, -1 otherwise.</summary>
        public int Trigger;

        /// <summary>The primitive whose running action was aborted, -1 when none.</summary>
        public int AbortedTask;

        /// <summary>Stop reason code when stopped, -1 otherwise.</summary>
        public int StopReason;

        /// <summary>1 when waiting for the planning queue.</summary>
        public int WaitingForPlanning;

        /// <summary>1 when the tick did nothing for lack of authority.</summary>
        public int SkippedWithoutAuthority;

        /// <summary>Entries at <see cref="Planned"/>.</summary>
        public int PlannedCount;

        /// <summary>Entries at <see cref="Remaining"/>.</summary>
        public int RemainingCount;

        /// <summary>Bytes at <see cref="Message"/>, 0 when none.</summary>
        public int MessageLength;

        /// <summary>Padding.</summary>
        public int Reserved;

        /// <summary>Primitive indices of the adopted plan.</summary>
        public IntPtr Planned;

        /// <summary>Primitive indices still pending.</summary>
        public IntPtr Remaining;

        /// <summary>UTF-8 message, not terminated.</summary>
        public IntPtr Message;

        /// <summary>The validation holding the violation behind the trigger, or IntPtr.Zero.</summary>
        public IntPtr Violation;
    }
}
