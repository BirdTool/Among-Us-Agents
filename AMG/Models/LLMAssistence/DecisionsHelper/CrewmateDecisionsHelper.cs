using AMG.AI.Mind.LLMAgentBrain;
using AMG.Utilities;
using UnityEngine;

namespace AMG.Models.LLMAssistence.DecisionsHelper
{
    public class CrewmateDecisionsHelper : DefaultDecisionsHelper
    {
        public override float CalculateDoTaskDecision(LLMAgentBrain brain, LLMDefaultAssistence context)
        {
            float score = 0f;
            var peopleNearby = brain.NearbyPlayersInVision;

            int trustedCount = 0;
            int threatCount = 0;

            foreach (var player in peopleNearby)
            {
                byte id = player.PlayerId;
                if (context.AvoidPlayers.Contains(id) || context.SuspectPlayers.Contains(id))
                    threatCount++;
                else if (context.TrustPlayers.Contains(id))
                    trustedCount++;
            }

            if (threatCount > 0)
            {
                score -= threatCount * Mathf.Lerp(0.45f, 0.15f, context.RiskTolerance);
            }

            if (trustedCount > 0)
            {
                score += Mathf.Min(trustedCount * 0.15f, 0.3f);
            }

            int neutralOrSafePeople = peopleNearby.Count - threatCount;

            if (neutralOrSafePeople == 0)
            {
                if (context.RiskTolerance < 0.4f)
                    score -= (0.4f - context.RiskTolerance) * 0.5f;
            }
            else if (neutralOrSafePeople >= 2 && threatCount == 0)
            {
                score += 0.2f;
            }
            
            return score;
        }
    }
}