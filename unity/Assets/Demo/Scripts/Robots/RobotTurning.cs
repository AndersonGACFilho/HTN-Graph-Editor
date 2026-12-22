namespace HtnGraph.Demo.Robots
{
    using UnityEngine;

    /// <summary>Turns a robot's body toward a point on the ground plane.</summary>
    public static class RobotTurning
    {
        /// <summary>Rotates <paramref name="body"/> toward <paramref name="point"/> at 540 degrees per second.</summary>
        /// <param name="body">The robot's transform.</param>
        /// <param name="point">The point to face.</param>
        /// <param name="deltaTime">Elapsed time.</param>
        public static void Face(Transform body, Vector3 point, float deltaTime)
        {
            var direction = Vector3.ProjectOnPlane(point - body.position, Vector3.up);
            if (direction.sqrMagnitude > 0.0001f)
            {
                body.rotation = Quaternion.RotateTowards(body.rotation, Quaternion.LookRotation(direction), 540f * deltaTime);
            }
        }
    }
}
