namespace HtnGraph.Demo.Patrol
{
    using HtnGraph.Demo.Robots;
    using HtnGraph.Domain;
    using HtnGraph.Execution;
    using HtnGraph.Unity;
    using UnityEngine;

    /// <summary>Minimal domain proving the pipeline: walk to the next waypoint, then replan.</summary>
    [CreateAssetMenu(menuName = "HTN Demo/Patrol Domain")]
    public sealed class PatrolDomainSource : DomainSource
    {
        /// <summary>Action id of the patrol step.</summary>
        public const string GoToNextWaypointId = "demo.go_to_next_waypoint";

        /// <inheritdoc/>
        public override void RegisterActions(ActionRegistry registry)
        {
            base.RegisterActions(registry);
            if (!registry.Contains(GoToNextWaypointId))
            {
                registry.Register(GoToNextWaypointId, () => new NavigateAction(CurrentWaypoint, onStart: AdvanceCursor));
            }
        }

        /// <inheritdoc/>
        protected override Domain BuildDomain()
        {
            var builder = CreateBuilder("demo_patrol");
            builder.Compound("patrol")
                .Method("next_waypoint")
                .Condition("Has waypoints", c => c.Greater("waypoint_count", 0))
                .Action("go_to_next_waypoint").Do(GoToNextWaypointId).End();
            return builder.Build();
        }

        private static void AdvanceCursor(AgentContext context)
        {
            if (context.TryGet<PatrolCursor>(out var cursor) && context.TryGet<RobotServices>(out var services))
            {
                cursor.Advance(services.Waypoints.Count);
            }
        }

        private static Vector3? CurrentWaypoint(AgentContext context)
        {
            if (!context.TryGet<RobotServices>(out var services) || !context.TryGet<PatrolCursor>(out var cursor))
            {
                Debug.LogError("[HTN] Robot '" + context.AgentId + "' needs RobotServices and PatrolCursor to patrol.");
                return null;
            }

            if (cursor.Index < 0 || cursor.Index >= services.Waypoints.Count || services.Waypoints[cursor.Index] == null)
            {
                Debug.LogError("[HTN] Robot '" + context.AgentId + "' has no waypoint " + cursor.Index + " in RobotServices.Waypoints.");
                return null;
            }

            return services.Waypoints[cursor.Index].position;
        }
    }
}
