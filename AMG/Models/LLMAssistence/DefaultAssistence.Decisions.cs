using System;
using AMG.Models.LLMAssistence.DecisionsHelper;

namespace AMG.Models.LLMAssistence
{
    public partial class LLMDefaultAssistence
    {
        public float IntervalTime = 0.3f;
        public float CurrentDecisionMinimumTime = 3f;
        public float CurrentDecisionWeigh = 0.25f;

        public DefaultDecisionsHelper DecisionsHelper { get; private set; } = brain.IsImpostor ? new ImpostorDecisionsHelper() : new CrewmateDecisionsHelper();
    
        public LlmCalculatedDecision CalculateDecision()
        {
            return null;
        }
    }

    public class LlmCalculatedDecision(Func<bool> decision, float score)
    {
        public Func<bool> Decision { get; } = decision;
        public float Score { get; } = score;
    }
}