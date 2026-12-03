using AMG.AI.Mind.LLMAgentBrain;
using AMG.Utilities;

namespace AMG.Models.LLMAssistence.DecisionsHelper
{
    public abstract class DefaultDecisionsHelper
    {
        public virtual float CalculateDoTaskDecision(LLMAgentBrain brain, LLMDefaultAssistence context)
        {
            return 0f;
        }

        public virtual float CalculateAvoidPlayerDecision(LLMAgentBrain brain, LLMDefaultAssistence context, AMGPlayerData threat)
        {
            return 0f;
        }

        public virtual float CalculateAvoidRoomDecision(LLMAgentBrain brain, LLMDefaultAssistence context, SystemTypes currentRoom)
        {
            return 0f;
        }

        public virtual float CalculateFollowPlayerDecision(LLMAgentBrain brain, LLMDefaultAssistence context, AMGPlayerData target)
        {
            return 0f;
        }

        public virtual float CalculatePatrolRoomsDecision(LLMAgentBrain brain, LLMDefaultAssistence context, SystemTypes targetRoom)
        {
            return 0f;
        }

        public virtual float CalculateObserveDecision(LLMAgentBrain brain, LLMDefaultAssistence context, ObserveTarget target)
        {
            return 0f;
        }
    }
}