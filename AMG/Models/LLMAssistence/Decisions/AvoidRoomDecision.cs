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
        private LlmCalculatedDecision CalculateAvoidRoomDecision()
        {
            if (AvoidRooms == null || AvoidRooms.Count == 0)
            {
                CurrentAvoidRoom = null;
                return null;
            }

            var currentRoom = Brain.WaypointPosition.Room;
            if (!AvoidRooms.Contains(currentRoom))
            {
                CurrentAvoidRoom = null;
                return null;
            }

            float score = Mathf.Lerp(0.90f, 0.65f, RiskTolerance);

            score += DecisionsHelper.CalculateAvoidRoomDecision(Brain, this, currentRoom);

            if (_currentDecisionType == AgentDecisionType.AvoidRoom)
            {
                score += CurrentDecisionWeigh;
            }

            CurrentAvoidRoom = currentRoom;

            float finalScore = Mathf.Clamp(score, 0f, 1f);
            return new LlmCalculatedDecision(() => true, finalScore);
        }
    }
}
