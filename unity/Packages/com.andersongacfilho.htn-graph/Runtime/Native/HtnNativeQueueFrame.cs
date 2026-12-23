namespace HtnGraph.Native
{
    using System.Runtime.InteropServices;

    /// <summary>Blittable mirror of <c>htn_queue_frame</c> (ABI 8, 16 bytes): what one planning queue frame did.</summary>
    [StructLayout(LayoutKind.Sequential)]
    public struct HtnNativeQueueFrame
    {
        /// <summary>Plans built in the frame.</summary>
        public int PlansBuilt;

        /// <summary>Agents still waiting after the frame.</summary>
        public int Deferred;

        /// <summary>Time spent planning, in 100 ns ticks.</summary>
        public long ElapsedTicks;
    }
}
