using System.Linq;
using AMG.AI.Mind.LLMAgentBrain;
using AMG.Utilities;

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

        public override float CalculateAvoidPlayerDecision(LLMAgentBrain brain, LLMDefaultAssistence context, AMGPlayerData threat)
        {
            float score = -0.25f;

            if (context.SuspectPlayers.Contains(threat.PlayerId) || context.ObservePlayers.Any(o => o.playerId == threat.PlayerId))
            {
                score += 0.15f;
            }

            return score;
        }

        public override float CalculateAvoidRoomDecision(LLMAgentBrain brain, LLMDefaultAssistence context, SystemTypes currentRoom)
        {
            return -0.1f;
        }

        public override float CalculateFollowPlayerDecision(LLMAgentBrain brain, LLMDefaultAssistence context, AMGPlayerData target)
        {
            float score = 0f;

            bool targetIsImpostor = AMGPlayers.Impostors.Any(i => i.PlayerId == target.PlayerId);

            if (targetIsImpostor)
            {
                score += 0.20f * context.StickWithPartner;
            }
            else if (context.KillTargets.Any(k => k.playerId == target.PlayerId))
            {
                score += 0.20f * context.KillFocus;
            }

            return score;
        }

        public override float CalculatePatrolRoomsDecision(LLMAgentBrain brain, LLMDefaultAssistence context, SystemTypes targetRoom)
        {
            float score = 0f;

            if (brain.NearbyPlayersInVision.Count == 0)
            {
                score += 0.20f;
            }

            return score;
        }

        public override float CalculateObserveDecision(LLMAgentBrain brain, LLMDefaultAssistence context, ObserveTarget target)
        {
            float score = 0f;

            switch (target.Kind)
            {
                case ObserveKind.Player:
                    if (context.KillTargets.Any(k => k.playerId == target.Player.PlayerId))
                        score += 0.20f * context.KillFocus;
                    break;

                case ObserveKind.VisualTask:
                    if (!target.Explicit)
                        score -= 0.10f;
                    break;

                case ObserveKind.Crowd:
                    score -= 0.15f; // witnesses
                    break;
            }

            return score;
        }
    }
}