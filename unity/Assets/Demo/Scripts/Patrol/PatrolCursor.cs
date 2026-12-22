namespace HtnGraph.Demo.Patrol
{
    using UnityEngine;

    /// <summary>Per-robot patrol position, so pooled action instances hold no per-agent state.</summary>
    public sealed class PatrolCursor : MonoBehaviour
    {
        /// <summary>Index of the waypoint the robot walks to; -1 before the first leg.</summary>
        public int Index { get; private set; } = -1;

        /// <summary>Moves to the next waypoint of a loop of <paramref name="count"/> waypoints.</summary>
        /// <param name="count">Number of waypoints.</param>
        public void Advance(int count)
        {
            Index = count > 0 ? (Index + 1) % count : -1;
        }
    }
}
