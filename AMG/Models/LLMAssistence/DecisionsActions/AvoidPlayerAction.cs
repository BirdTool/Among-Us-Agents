using System.Collections.Generic;
using System.Linq;
using AMG.AI.Navigation;
using AMG.Utilities;
using UnityEngine;

namespace AMG.Models.LLMAssistence
{
    public partial class LLMDefaultAssistence
    {
        protected bool _isAvoidingPlayer = false;
        protected byte? _avoidingPlayerId = null;
        protected float _nextAvoidRepathTime = 0f;

        protected void ResetAvoidPlayerState()
        {
            _isAvoidingPlayer = false;
            _avoidingPlayerId = null;
            _nextAvoidRepathTime = 0f;
        }

        protected virtual bool AvoidPlayerAction(AMGPlayerData player)
        {
            if (player == null || !player.IsAlive || player.Player == null)
            {
                ResetAvoidPlayerState();
                return true;
            }

            if (_avoidingPlayerId != player.PlayerId)
            {
                ResetAvoidPlayerState();
                _avoidingPlayerId = player.PlayerId;
            }

            var canSee = Utils.CanSeeTheTarget(Brain.Vector2Position, player.Vector2PosNotNull, 7.5f);
            if (!canSee)
            {
                ResetAvoidPlayerState();
                return true;
            }

            bool needsNewPath = !_isAvoidingPlayer || !Brain.HasPath || Time.time >= _nextAvoidRepathTime;

            if (needsNewPath)
            {
                var playerWaypoint = player.Vector2PosNotNull.GetClosestNode();
                List<Waypoint> waypointsToAvoid = [Brain.WaypointPosition, playerWaypoint];

                var candidateWaypoints = WaypointManager.AllWaypoints
                    .Where(w =>
                        w != null &&
                        (AvoidRooms == null || !AvoidRooms.Contains(w.Room)) &&
                        !Utils.IsCloseToAnyLocation(waypointsToAvoid, w, 8f))
                    .ToList();

                if (candidateWaypoints.Count == 0)
                {
                    ResetAvoidPlayerState();
                    return true;
                }

                List<Waypoint> safePath = null;

                // Choose between 6 path, pick up the first that does not pass close to the threat
                for (int i = 0; i < 6 && candidateWaypoints.Count > 0; i++)
                {
                    var targetWaypoint = candidateWaypoints.GetRandomItemSecureOrDefault();
                    if (targetWaypoint == null) break;

                    candidateWaypoints.Remove(targetWaypoint);

                    var path = Pathfinder.FindPath(Brain.WaypointPosition, targetWaypoint, out float _);
                    if (path == null || !path.Any())
                        continue;

                    bool passesNearThreat = path.Take(6).Any(node => Utils.IsCloseToLocation(node, playerWaypoint, 2f));
                    if (!passesNearThreat)
                    {
                        safePath = path;
                        break;
                    }
                    safePath ??= path;
                }

                if (safePath == null || !safePath.Any())
                {
                    ResetAvoidPlayerState();
                    return true;
                }

                Brain.CommandGoToPath(safePath);
                _isAvoidingPlayer = true;
                _nextAvoidRepathTime = Time.time + 1.5f;
            }

            return false;
        }
    }
}