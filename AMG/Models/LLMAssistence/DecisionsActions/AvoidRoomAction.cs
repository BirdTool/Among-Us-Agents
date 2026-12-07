using System.Collections.Generic;
using System.Linq;
using AMG.AI.Navigation;
using AMG.Utilities;
using UnityEngine;

namespace AMG.Models.LLMAssistence
{
    public partial class LLMDefaultAssistence
    {
        protected bool _isLeavingAvoidedRoom = false;
        protected SystemTypes? _avoidingRoom = null;
        protected float _nextAvoidRoomRepathTime = 0f;
        protected Waypoint _unavoidablePathDestination = null;

        protected void ResetAvoidRoomState()
        {
            _isLeavingAvoidedRoom = false;
            _avoidingRoom = null;
            _nextAvoidRoomRepathTime = 0f;
            _unavoidablePathDestination = null;
        }

        protected virtual bool AvoidRoomAction(SystemTypes room)
        {
            if (room == SystemTypes.Hallway)
            {
                ResetAvoidRoomState();
                return true; // You cannot avoid the Hallway
            }

            if (_avoidingRoom != room)
            {
                ResetAvoidRoomState();
                _avoidingRoom = room;
            }

            var currentRoom = Brain.WaypointPosition.Room;

            if (room == currentRoom)
            {
                bool needsExitPath = !_isLeavingAvoidedRoom || !Brain.HasPath || Time.time >= _nextAvoidRoomRepathTime;
                if (needsExitPath)
                {
                    var exitPath = FindBestExitPath(room);
                    if (exitPath == null || !exitPath.Any())
                    {
                        ResetAvoidRoomState();
                        return true;
                    }

                    Brain.CommandGoToPath(exitPath);
                    _isLeavingAvoidedRoom = true;
                    _nextAvoidRoomRepathTime = Time.time + 1.5f;
                }

                return false;
            }

            _isLeavingAvoidedRoom = false;

            if (!Brain.HasPath || Brain.CurrentPath == null)
            {
                ResetAvoidRoomState();
                return true;
            }

            var currentPathList = Brain.CurrentPath.ToList();
            if (currentPathList.Count == 0 || !currentPathList.Any(w => w != null && w.Room == room))
            {
                ResetAvoidRoomState();
                return true;
            }

            var destination = currentPathList.LastOrDefault();
            if (destination == null)
            {
                ResetAvoidRoomState();
                return true;
            }

            if (_unavoidablePathDestination == destination)
                return true;

            if (destination.Room == room || IsRoomAvoided(destination.Room))
            {
                _unavoidablePathDestination = destination;
                return true;
            }

            var detourPath = FindDetourPathAvoidingRoom(Brain.WaypointPosition, destination, room);
            if (detourPath != null && detourPath.Count > 0)
            {
                Brain.CommandGoToPath(detourPath);
                _unavoidablePathDestination = null;
                return true;
            }

            _unavoidablePathDestination = destination;
            return true;
        }

        private bool IsRoomAvoided(SystemTypes r) =>
            AvoidRooms != null && AvoidRooms.Contains(r);

        private List<Waypoint> FindBestExitPath(SystemTypes roomToLeave)
        {
            var hallwayCandidates = WaypointManager.AllWaypoints
                .Where(w => w != null && w.Room == SystemTypes.Hallway)
                .ToList();

            var safeRoomCandidates = WaypointManager.AllWaypoints
                .Where(w => w != null && w.Room != roomToLeave && w.Room != SystemTypes.Hallway && !IsRoomAvoided(w.Room))
                .ToList();

            var pool = hallwayCandidates.Count > 0 ? hallwayCandidates : safeRoomCandidates;
            if (pool.Count == 0)
                return null;

            List<Waypoint> bestPath = null;
            float bestCost = float.MaxValue;

            int samples = Mathf.Min(8, pool.Count);
            for (int i = 0; i < samples; i++)
            {
                var candidate = pool.GetRandomItemSecureOrDefault();
                if (candidate == null) break;
                pool.Remove(candidate);

                var rawPath = Pathfinder.FindPath(Brain.WaypointPosition, candidate, out float cost);
                if (rawPath == null) continue;

                var path = rawPath.ToList();
                if (path.Count == 0) continue;

                bool entersOtherAvoidedRoom = path.Any(w => w != null && w.Room != roomToLeave && IsRoomAvoided(w.Room));
                float adjustedCost = entersOtherAvoidedRoom ? cost + 50f : cost;

                if (adjustedCost < bestCost)
                {
                    bestCost = adjustedCost;
                    bestPath = path;
                }
            }

            return bestPath;
        }

        private List<Waypoint> FindDetourPathAvoidingRoom(Waypoint start, Waypoint destination, SystemTypes avoidedRoom)
        {
            var safeWaypoints = WaypointManager.AllWaypoints
                .Where(w => w != null && w.Room != avoidedRoom && !IsRoomAvoided(w.Room))
                .ToList();

            if (safeWaypoints.Count == 0)
                return null;

            List<Waypoint> bestDetour = null;
            float bestTotalCost = float.MaxValue;

            int samples = Mathf.Min(12, safeWaypoints.Count);
            for (int i = 0; i < samples; i++)
            {
                var mid = safeWaypoints.GetRandomItemSecureOrDefault();
                if (mid == null) break;
                safeWaypoints.Remove(mid);

                var firstLegRaw = Pathfinder.FindPath(start, mid, out float cost1);
                if (firstLegRaw == null) continue;

                var firstLeg = firstLegRaw.ToList();
                if (firstLeg.Count == 0 || firstLeg.Any(w => w != null && (w.Room == avoidedRoom || IsRoomAvoided(w.Room))))
                    continue;

                var secondLegRaw = Pathfinder.FindPath(mid, destination, out float cost2);
                if (secondLegRaw == null) continue;

                var secondLeg = secondLegRaw.ToList();
                if (secondLeg.Count == 0 || secondLeg.Any(w => w != null && (w.Room == avoidedRoom || IsRoomAvoided(w.Room))))
                    continue;

                float totalCost = cost1 + cost2;
                if (totalCost < bestTotalCost)
                {
                    bestTotalCost = totalCost;
                    bestDetour = [.. firstLeg, .. secondLeg.Skip(1)];
                }
            }

            return bestDetour;
        }
    }
}