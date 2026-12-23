namespace HtnGraph.Native
{
    using System.Runtime.InteropServices;

    /// <summary>Blittable mirror of <c>htn_action_call</c> (ABI 8, 24 bytes): one call of an engine action by an agent.</summary>
    [StructLayout(LayoutKind.Sequential)]
    public struct HtnNativeActionCall
    {
        /// <summary>Phase: 0 rent, 1 start, 2 tick, 3 end, 4 abort, 5 return.</summary>
        public int Phase;

        /// <summary>The primitive being executed.</summary>
        public int Task;

        /// <summary>The action's index in the registry.</summary>
        public int Action;

        /// <summary>End: the terminal status; otherwise 0 (running).</summary>
        public int Status;

        /// <summary>The agent tick making the call; 0 outside a tick.</summary>
        public long TickIndex;
    }
}
