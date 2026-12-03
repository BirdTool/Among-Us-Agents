using System.Linq;
using AMG.AI.Mind.LLMAgentBrain;

namespace AMG.Models.LLMAssistence.DecisionsHelper
{
    public class ImpostorDecisionsHelper : DefaultDecisionsHelper
    {
        public override float CalculateDoTaskDecision(LLMAgentBrain brain, LLMDefaultAssistence context)
        {
            float score = 0f;
            var peopleNearby = brain.NearbyPlayersInVision;

            if (peopleNearby.Count > 0)
            {
                score += 0.25f * context.FakeTaskFocus;

                bool beingWatched = peopleNearby.Any(p => context.ObservePlayers.Any(o => o.playerId == p.PlayerId));
                if (beingWatched)
                    score += 0.2f;
            }
            else
            {
                score -= 0.25f;
            }

            return score;
        }
    }
}