using System.Linq;
using AMG.AI.Mind.LLMAgentBrain;
using AMG.Utilities;
using UnityEngine;

namespace AMG.Models.LLMAssistence.DecisionsHelper
{
    public abstract class DefaultDecisionsHelper
    {
        public virtual float CalculateDoTaskDecision(LLMAgentBrain brain, LLMDefaultAssistence context)
        {
            return 0f;
        }
    }
}