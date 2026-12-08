using System.Collections.Generic;
using System.Linq;
using AMG.AI.Navigation;
using AMG.Utilities;
using AmongUs.GameOptions;
using UnityEngine;

namespace AMG.AI.Control.AgentController
{
    public partial class AgentController
    {
        public bool IsDead => Agent.Data.IsDead;
        public Vector2 Vector2Position => Agent.transform.position;
        public bool IsCrewmate => !Agent.Data.Role.IsImpostor;
        public bool IsImpostor => Agent.Data.Role.IsImpostor;
        public RoleTypes CurrentRole => Agent.Data.Role.Role;

        // Cache for WaypointPosition — re-computed only when agent moves > 0.3 units
        protected Waypoint _cachedWaypointPosition;
        protected Vector2 _lastWaypointCachePosition = new(float.MinValue, float.MinValue);
        public bool IsAuthorizedToVote { get; set; } = false;
        protected const float WAYPOINT_CACHE_THRESHOLD = 0.3f;

        public byte AgentId => Agent.PlayerId;

        public int TotalTasks => ArtificialTasks.Count;
        public int CompletedTasks => ArtificialTasks.Count(t => t.IsCompleted);
        public int RemainingTasks => TotalTasks - CompletedTasks;

        public bool HasPath => CurrentPath.Count > 0 && CurrentPath != null;

        public Waypoint WaypointPosition
        {
            get
            {
                if (Vector2.Distance(Vector2Position, _lastWaypointCachePosition) > WAYPOINT_CACHE_THRESHOLD)
                {
                    _cachedWaypointPosition = Pathfinder.GetClosestNode(Vector2Position);
                    _lastWaypointCachePosition = Vector2Position;
                }
                return _cachedWaypointPosition;
            }
        }

        public bool CanSee(PlayerControl target) => AgentVision.CanSeePlayer(Agent, target);

        public List<RoundDeadBody> NearbyBodies => AgentVision.GetNearbyDeadBodies(Vector2Position, 6f);
        public List<RoundDeadBody> NearbyBodiesInVision => AgentVision.GetNearbyBodiesInVision(Vector2Position);
        public List<PlayerControl> NearbyPlayers => AgentVision.GetNearbyPlayers(Vector2Position, 6.5f, exclude: Agent);
        public List<PlayerControl> NearbyPlayersInVision => AgentVision.GetNearbyPlayersInVision(Agent);
        public List<PlayerControl> NearbyPlayersOutsideVision => AgentVision.GetNearbyPlayersOutsideVision(Vector2Position, 6.5f, extraDistanceInPath: 1.75f, exclude: Agent);

        public bool IsItTheRealPlayer => AgentControlsRealPlayer && AgentId == PlayerControl.LocalPlayer.PlayerId;

        public List<PlayerControl> GetNearbyPlayersOutsideVision(float visionRadius, float extraDistance) => AgentVision.GetNearbyPlayersOutsideVision(Vector2Position, visionRadius, extraDistanceInPath: extraDistance, exclude: Agent);
    }
}