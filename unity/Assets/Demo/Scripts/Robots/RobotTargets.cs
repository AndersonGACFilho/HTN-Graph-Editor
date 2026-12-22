namespace HtnGraph.Demo.Robots
{
    using System.Collections.Generic;
    using HtnGraph.Demo.Patrol;
    using HtnGraph.Execution;
    using UnityEngine;

    /// <summary>Target delegates of the demo's navigation actions; a missing service logs one error and gives no target.</summary>
    public static class RobotTargets
    {
        /// <summary>The coin the robot reserved, or the nearest free one, which it reserves; called every tick, so the lease is renewed while it walks.</summary>
        /// <param name="context">The agent's context.</param>
        /// <returns>The target, or null.</returns>
        public static Vector3? ClaimedCoin(AgentContext context)
        {
            if (!Services(context, out var services) || services.Coins == null || !context.TryGet<RobotSensor>(out var sensor))
            {
                return Missing(context, "Coins");
            }

            var coin = sensor.NearestFreeCoin(services.Coins, services.transform.position);
            if (coin != null && !services.Coins.TryReserve(coin, services.gameObject, Time.time))
            {
                coin = null;
            }

            if (context.TryGet<RobotSocial>(out var social))
            {
                social.Claim = coin;
            }

            return coin != null ? coin.transform.position : (Vector3?)null;
        }

        /// <summary>Take-off point of the platform route.</summary>
        /// <param name="context">The agent's context.</param>
        /// <returns>The target, or null.</returns>
        public static Vector3? PlatformRouteStart(AgentContext context)
        {
            return Services(context, out var services) && services.JumpRoute.Count > 0 && services.JumpRoute[0] != null
                ? services.JumpRoute[0].Start
                : Missing(context, "JumpRoute");
        }

        /// <summary>Start of the bridge.</summary>
        /// <param name="context">The agent's context.</param>
        /// <returns>The target, or null.</returns>
        public static Vector3? BridgeStart(AgentContext context)
        {
            return Services(context, out var services) && services.BridgeStart != null ? services.BridgeStart.position : Missing(context, "BridgeStart");
        }

        /// <summary>End of the bridge.</summary>
        /// <param name="context">The agent's context.</param>
        /// <returns>The target, or null.</returns>
        public static Vector3? BridgeEnd(AgentContext context)
        {
            return Services(context, out var services) && services.BridgeEnd != null ? services.BridgeEnd.position : Missing(context, "BridgeEnd");
        }

        /// <summary>Safe point farthest from the enemies.</summary>
        /// <param name="context">The agent's context.</param>
        /// <returns>The target, or null.</returns>
        public static Vector3? SafePoint(AgentContext context)
        {
            return Services(context, out var services) && services.SafePoints != null
                ? services.SafePoints.FarthestFromEnemies(services.Enemies, services.transform.position)
                : Missing(context, "SafePoints");
        }

        /// <summary>Where the player was last seen.</summary>
        /// <param name="context">The agent's context.</param>
        /// <returns>The target, or null.</returns>
        public static Vector3? AlarmPoint(AgentContext context)
        {
            return Services(context, out var services) && services.Alarm != null ? services.Alarm.LastSeenPosition : Missing(context, "Alarm");
        }

        /// <summary>Dock point of the recharge station.</summary>
        /// <param name="context">The agent's context.</param>
        /// <returns>The target, or null.</returns>
        public static Vector3? StationDock(AgentContext context)
        {
            return Services(context, out var services) && services.Station != null ? services.Station.DockPoint : Missing(context, "Station");
        }

        /// <summary>The greeting partner.</summary>
        /// <param name="context">The agent's context.</param>
        /// <returns>The target, or null when there is no partner.</returns>
        public static Vector3? Partner(AgentContext context)
        {
            return context.TryGet<RobotSocial>(out var social) && social.Partner != null ? social.Partner.transform.position : (Vector3?)null;
        }

        /// <summary>Picks the partner and tells it, so both walk to each other.</summary>
        /// <param name="context">The agent's context.</param>
        public static void StartGreeting(AgentContext context)
        {
            if (!context.TryGet<RobotSocial>(out var social))
            {
                return;
            }

            var partner = social.FindPartner(new List<RobotSocial>(Object.FindObjectsByType<RobotSocial>()), Time.time);
            if (partner != null)
            {
                social.BeginGreeting(partner, Time.time);
                if (partner.Partner == null)
                {
                    partner.BeginGreeting(social, Time.time);
                }
            }
        }

        /// <summary>Current patrol waypoint.</summary>
        /// <param name="context">The agent's context.</param>
        /// <returns>The target, or null.</returns>
        public static Vector3? CurrentWaypoint(AgentContext context)
        {
            if (!Services(context, out var services) || !context.TryGet<PatrolCursor>(out var cursor)
                || cursor.Index < 0 || cursor.Index >= services.Waypoints.Count || services.Waypoints[cursor.Index] == null)
            {
                return Missing(context, "Waypoints");
            }

            return services.Waypoints[cursor.Index].position;
        }

        /// <summary>Moves the patrol cursor to the next waypoint.</summary>
        /// <param name="context">The agent's context.</param>
        public static void AdvanceWaypoint(AgentContext context)
        {
            if (Services(context, out var services) && context.TryGet<PatrolCursor>(out var cursor))
            {
                cursor.Advance(services.Waypoints.Count);
            }
        }

        private static bool Services(AgentContext context, out RobotServices services)
        {
            return context.TryGet(out services);
        }

        private static Vector3? Missing(AgentContext context, string field)
        {
            Debug.LogError("[HTN] Robot '" + context.AgentId + "' has no " + field + " in RobotServices.");
            return null;
        }
    }
}
