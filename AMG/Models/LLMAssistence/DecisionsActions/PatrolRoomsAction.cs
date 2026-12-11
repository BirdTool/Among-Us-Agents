using System.Collections.Generic;
using System.Linq;
using AMG.AI.Navigation;
using AMG.Utilities;
using UnityEngine;

namespace AMG.Models.LLMAssistence
{
    public partial class LLMDefaultAssistence
    {
        protected const float TIME_IN_ROOM = 5f;
        protected const float DISTURB_TIME_IN_ROOM = 3f;
        protected const float PATROL_REPATH_INTERVAL = 1.5f;
        protected const float PATROL_WALK_SPEED_MULTIPLIER = 0.55f;
        protected const float STRAIGHT_PATROL_MIN_DIST = 2.0f;
        protected const float STRAIGHT_PATROL_MAX_DIST = 5.5f;
        protected const int STRAIGHT_PATROL_ATTEMPTS = 12;

        protected float _inRoomUntil = 0f;
        protected SystemTypes? _activePatrolRoom = null;
        protected SystemTypes? _lastCompletedPatrolRoom = null;
        protected float _lastCompletedPatrolTime = -999f;
        protected float _nextPatrolRepathTime = 0f;

        protected virtual void ResetPatrolRoomsState()
        {
            if (_inRoomUntil > 0f && _activePatrolRoom.HasValue)
            {
                _lastCompletedPatrolRoom = _activePatrolRoom.Value;
                _lastCompletedPatrolTime = Time.time;
            }

            _inRoomUntil = 0f;
            _activePatrolRoom = null;
            _nextPatrolRepathTime = 0f;
            if (Brain != null) Brain.SpeedMultiplier = 1f;
        }

        protected virtual bool PatrolRoomsAction(SystemTypes room)
        {
            if (room == SystemTypes.Hallway)
            {
                ResetPatrolRoomsState();
                return true;
            }

            if (_activePatrolRoom != room)
            {
                ResetPatrolRoomsState();
                _activePatrolRoom = room;
            }

            var pos = Brain.WaypointPosition;
            Vector2 myPos = Brain.Vector2Position;

            if (IsInsideRoom(myPos, room))
            {
                Brain.SpeedMultiplier = PATROL_WALK_SPEED_MULTIPLIER;

                if (_inRoomUntil == 0f)
                {
                    _inRoomUntil = Time.time + Utils.GetDisturbTime(TIME_IN_ROOM, DISTURB_TIME_IN_ROOM);

                    var straightPath = FindStraightPathInRoom(myPos, room);
                    if (straightPath != null && straightPath.Count > 0)
                    {
                        Brain.CommandGoToPath(straightPath);
                    }

                    return false;
                }

                if (Time.time >= _inRoomUntil)
                {
                    _lastCompletedPatrolRoom = room;
                    _lastCompletedPatrolTime = Time.time;
                    ResetPatrolRoomsState();
                    return true;
                }

                if (!Brain.HasPath && Time.time >= _nextPatrolRepathTime)
                {
                    var straightPath = FindStraightPathInRoom(myPos, room);
                    if (straightPath != null && straightPath.Count > 0)
                    {
                        Brain.CommandGoToPath(straightPath);
                    }
                    else
                    {
                        _nextPatrolRepathTime = Time.time + 0.5f;
                    }
                }

                return false;
            }

            _inRoomUntil = 0f;
            Brain.SpeedMultiplier = 1f;

            if (Brain.HasPath)
            {
                if (Brain.CurrentPath.Last().Room == room)
                    return false;
            }

            if (Time.time >= _nextPatrolRepathTime)
            {
                var path = FindPathToRoom(pos, room);
                if (path == null || path.Count == 0)
                {
                    ResetPatrolRoomsState();
                    return true;
                }

                Brain.CommandGoToPath(path);
                _nextPatrolRepathTime = Time.time + PATROL_REPATH_INTERVAL;
            }

            return false;
        }

        protected virtual List<Waypoint> FindPathToRoom(Waypoint from, SystemTypes targetRoom)
        {
            var candidates = WaypointManager.AllWaypoints
                .Where(w => w != null && w.Room == targetRoom)
                .ToList();

            var candidate = candidates.GetRandomItemSecureOrDefault();
            if (candidate == null)
                return null;

            var path = Pathfinder.FindPath(from, candidate, out float _);
            return path?.ToList();
        }

        protected virtual List<Waypoint> FindStraightPathInRoom(Vector2 origin, SystemTypes room)
        {
            List<Waypoint> bestPath = null;

            for (int i = 0; i < STRAIGHT_PATROL_ATTEMPTS; i++)
            {
                float angleRad = UnityEngine.Random.Range(0f, Mathf.PI * 2f);
                Vector2 dir = new(Mathf.Cos(angleRad), Mathf.Sin(angleRad));
                float dist = UnityEngine.Random.Range(STRAIGHT_PATROL_MIN_DIST, STRAIGHT_PATROL_MAX_DIST);
                Vector2 target = origin + dir * dist;

                var straight = Pathfinder.FindStraightPath(origin, target, out _);
                if (straight == null || straight.Count == 0)
                    continue;

                var inRoom = straight.TakeWhile(w => w.Room == room).ToList();
                if (inRoom.Count == 0 || Vector2.Distance(origin, inRoom[^1].Position) <= 0.25f)
                    continue;

                if (bestPath == null || inRoom.Count > bestPath.Count)
                    bestPath = inRoom;

                if (inRoom.Count >= 3)
                    return inRoom;
            }

            return bestPath;
        }

        protected static bool IsInsideRoom(Vector2 pos, SystemTypes room)
        {
            if (ShipStatus.Instance != null &&
                ShipStatus.Instance.FastRooms.TryGetValue(room, out var plainRoom) &&
                plainRoom != null &&
                plainRoom.roomArea != null)
            {
                return plainRoom.roomArea.OverlapPoint(pos);
            }

            return pos.GetClosestNode()?.Room == room;
        }
    }
}