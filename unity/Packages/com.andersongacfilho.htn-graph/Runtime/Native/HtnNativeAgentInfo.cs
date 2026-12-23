namespace HtnGraph.Native
{
    using System.Runtime.InteropServices;

    /// <summary>Blittable mirror of <c>htn_agent_info</c> (ABI 8, 40 bytes): what an agent reports about itself.</summary>
    [StructLayout(LayoutKind.Sequential)]
    public struct HtnNativeAgentInfo
    {
        /// <summary>Number of ticks run.</summary>
        public long TickCount;

        /// <summary>Stop reason code, -1 while running.</summary>
        public int StopReason;

        /// <summary>1 while queued or holding a plan not yet adopted.</summary>
        public int WaitingForPlanning;

        /// <summary>1 when the last tick had authority (and before the first).</summary>
        public int HadAuthority;

        /// <summary>1 once disposed.</summary>
        public int Disposed;

        /// <summary>The current execution's primitive, -1 when none.</summary>
        public int ExecutionTask;

        /// <summary>Its action index, -1 when none.</summary>
        public int ExecutionAction;

        /// <summary>Its state code (C# ActionExecutionState), -1 when none.</summary>
        public int ExecutionState;

        /// <summary>Its last status code, -1 before its first tick or when none.</summary>
        public int ExecutionLastStatus;
    }
}
