using System.Linq;
using UnityEngine;

namespace AMG.Models.LLMAssistence
{
    public partial class LLMDefaultAssistence
    {
        protected virtual LlmCalculatedDecision CalculateAvoidRoomDecision()
        {
            if (AvoidRooms == null || AvoidRooms.Count == 0)
            {
                CurrentAvoidRoom = null;
                return null;
            }

            var currentRoom = Brain.WaypointPosition.Room;

            if (AvoidRooms.Contains(currentRoom))
            {
                float score = Mathf.Lerp(0.90f, 0.65f, RiskTolerance);
                score += DecisionsHelper.CalculateAvoidRoomDecision(Brain, this, currentRoom);

                if (_currentDecisionType == AgentDecisionType.AvoidRoom)
                    score += CurrentDecisionWeigh;

                CurrentAvoidRoom = currentRoom;
                return new LlmCalculatedDecision(AgentDecisionType.AvoidRoom, () => AvoidRoomAction(currentRoom), Mathf.Clamp(score, 0f, 1f));
            }

            if (Brain.HasPath && Brain.CurrentPath != null)
            {
                var pathList = Brain.CurrentPath.ToList();
                var dest = pathList.LastOrDefault();

                if (dest != null && dest != _unavoidablePathDestination)
                {
                    var roomInPath = pathList
                        .Select(w => w.Room)
                        .FirstOrDefault(r => r != SystemTypes.Hallway && AvoidRooms.Contains(r));

                    if (roomInPath != default && AvoidRooms.Contains(roomInPath))
                    {
                        float score = Mathf.Lerp(0.80f, 0.55f, RiskTolerance);
                        score += DecisionsHelper.CalculateAvoidRoomDecision(Brain, this, roomInPath);

                        CurrentAvoidRoom = roomInPath;
                        return new LlmCalculatedDecision(AgentDecisionType.AvoidRoom, () => AvoidRoomAction(roomInPath), Mathf.Clamp(score, 0f, 1f));
                    }
                }
            }

            CurrentAvoidRoom = null;
            return null;
        }
    }
}
