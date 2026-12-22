namespace HtnGraph.Demo.Tests
{
    using System.Collections.Generic;
    using HtnGraph.Demo.Mechanics;
    using HtnGraph.Demo.Robots;
    using UnityEngine;

    /// <summary>Navigator double that records calls; the test moves it by hand.</summary>
    internal sealed class FakeRobotNavigator : IRobotNavigator
    {
        public Vector3 Position { get; set; }

        public JumpState JumpState { get; set; }

        public bool PathsSucceed { get; set; } = true;

        public List<Vector3> Destinations { get; } = new List<Vector3>();

        public int Resets { get; private set; }

        public bool TrySetDestination(Vector3 target)
        {
            Destinations.Add(target);
            return PathsSucceed;
        }

        public void ResetPath()
        {
            Resets++;
        }

        public bool IsOnJumpLink(out JumpLink link)
        {
            link = null;
            return false;
        }

        public void BeginJump(JumpLink link)
        {
        }
    }
}
