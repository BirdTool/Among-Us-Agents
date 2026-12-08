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

        protected float _inRoomUntil = 0f;
        protected SystemTypes? _activePatrolRoom = null;
        protected SystemTypes? _lastCompletedPatrolRoom = null;
        protected float _lastCompletedPatrolTime = -999f;
        protected float _nextPatrolRepathTime = 0f;

        protected virtual void ResetPatrolRoomsState()
        {
            _inRoomUntil = 0f;
            _activePatrolRoom = null;
            _nextPatrolRepathTime = 0f;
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
            var currentRoom = pos.Room;

            if (room == currentRoom)
            {
                if (_inRoomUntil == 0f)
                {
                    _inRoomUntil = Time.time + Utils.GetDisturbTime(TIME_IN_ROOM, DISTURB_TIME_IN_ROOM);

                    if (!Brain.HasPath)
                    {
                        var interiorPath = FindPathToRoom(pos, room);
                        if (interiorPath != null && interiorPath.Count > 0)
                            Brain.CommandGoToPath(interiorPath);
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

                return false;
            }

            _inRoomUntil = 0f;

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
    }
}