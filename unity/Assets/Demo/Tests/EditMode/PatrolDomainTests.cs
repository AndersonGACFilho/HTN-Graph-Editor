namespace HtnGraph.Demo.Tests
{
    using System.Linq;
    using HtnGraph.Demo.Patrol;
    using HtnGraph.Domain;
    using HtnGraph.Planning;
    using HtnGraph.World;
    using NUnit.Framework;
    using UnityEngine;

    /// <summary>Tests of the patrol domain.</summary>
    public class PatrolDomainTests
    {
        /// <summary>With waypoints the plan is one walk to the next waypoint.</summary>
        [Test]
        public void Plan_WaypointsPresent_PlansGoToNextWaypoint()
        {
            Assert.That(Plan(6).Tasks.Select(task => task.Id), Is.EqualTo(new[] { "go_to_next_waypoint" }));
        }

        /// <summary>Without waypoints there is no plan.</summary>
        [Test]
        public void Plan_NoWaypoints_HasNoPlan()
        {
            Assert.That(Plan(0).HasPlan, Is.False);
        }

        private static PlanningResult Plan(int waypoints)
        {
            var source = ScriptableObject.CreateInstance<PatrolDomainSource>();
            try
            {
                var state = new WorldState();
                state.Set("waypoint_count", waypoints);
                return new Planner(source.Domain, new DepthFirstStrategy()).Plan(new ITask[] { source.FindCompoundTask("patrol") }, state);
            }
            finally
            {
                Object.DestroyImmediate(source);
            }
        }
    }
}
