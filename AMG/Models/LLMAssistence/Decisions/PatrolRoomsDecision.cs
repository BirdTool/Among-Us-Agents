using System;
using System.Collections.Generic;
using System.Linq;
using AMG.Utilities;
using AMG.Utilities.MapUtils.TasksUtils;
using UnityEngine;

namespace AMG.Models.LLMAssistence
{
    public partial class LLMDefaultAssistence
    {
        private LlmCalculatedDecision CalculatePatrolRoomsDecision()
        {
            bool hasExplicitPatrol = PatrolRooms != null && PatrolRooms.Count > 0;
            if (!hasExplicitPatrol && ExploreFocus <= 0.1f)
            {
                CurrentPatrolRoom = null;
                return null;
            }

            var currentRoom = Brain.WaypointPosition.Room;
            Vector2 myPos = Brain.Vector2Position;

            List<SystemTypes> validRooms;
            if (hasExplicitPatrol)
            {
                validRooms = [.. PatrolRooms
                    .Where(r => r != SystemTypes.Hallway && (AvoidRooms == null || !AvoidRooms.Contains(r)))
                    .Distinct()];
            }
            else
            {
                validRooms = [];
                if (ShipStatus.Instance != null)
                {
                    foreach (var room in ShipStatus.Instance.FastRooms.Keys)
                    {
                        if (room != SystemTypes.Hallway && (AvoidRooms == null || !AvoidRooms.Contains(room)) && !validRooms.Contains(room))
                            validRooms.Add(room);
                    }
                }
            }

            if (validRooms.Count == 0)
            {
                CurrentPatrolRoom = null;
                return null;
            }

            bool shouldRotateFromCurrent = CurrentPatrolRoom.HasValue
                && CurrentPatrolRoom.Value == currentRoom
                && (Time.time - _patrolRoomSelectedTime > 4.0f)
                && validRooms.Count > 1;

            SystemTypes? bestRoom = null;
            float bestScore = float.MinValue;

            foreach (var room in validRooms)
            {
                if (shouldRotateFromCurrent && room == currentRoom)
                    continue;

                float score = hasExplicitPatrol
                    ? Mathf.Lerp(0.35f, 0.65f, ExploreFocus)
                    : Mathf.Lerp(0.15f, 0.45f, ExploreFocus);

                if (TryGetRoomPosition(room, out Vector2 roomPos))
                {
                    float dist = Vector2.Distance(myPos, roomPos);
                    score -= Mathf.Clamp(dist * 0.006f, 0f, 0.18f);
                }

                if (CurrentPatrolRoom == room && room != currentRoom)
                {
                    score += 0.18f;
                }

                if (score > bestScore)
                {
                    bestScore = score;
                    bestRoom = room;
                }
            }

            if (!bestRoom.HasValue)
            {
                CurrentPatrolRoom = null;
                return null;
            }

            if (CurrentPatrolRoom != bestRoom)
            {
                CurrentPatrolRoom = bestRoom;
                _patrolRoomSelectedTime = Time.time;
            }

            bestScore += DecisionsHelper.CalculatePatrolRoomsDecision(Brain, this, bestRoom.Value);

            if (_currentDecisionType == AgentDecisionType.PatrolRooms)
            {
                bestScore += CurrentDecisionWeigh * 0.85f;
            }

            float finalScore = Mathf.Clamp(bestScore, 0f, 1f);
            return new LlmCalculatedDecision(() => true, finalScore);
        }

        private static bool TryGetRoomPosition(SystemTypes room, out Vector2 position)
        {
            position = Vector2.zero;
            if (ShipStatus.Instance == null || !ShipStatus.Instance.FastRooms.TryGetValue(room, out var plainRoom) || plainRoom == null)
                return false;

            position = plainRoom.roomArea != null
                ? (Vector2)plainRoom.roomArea.bounds.center
                : (Vector2)plainRoom.transform.position;
            return true;
        }
    }
}
