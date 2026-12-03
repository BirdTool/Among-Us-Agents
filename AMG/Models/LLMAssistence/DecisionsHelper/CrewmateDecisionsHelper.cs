using System.Linq;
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

        public override float CalculateAvoidPlayerDecision(LLMAgentBrain brain, LLMDefaultAssistence context, AMGPlayerData threat)
        {
            float score = 0f;
            var peopleNearby = brain.NearbyPlayersInVision;

            int safeBystanders = peopleNearby.Count(p =>
                p.PlayerId != threat.PlayerId &&
                !context.AvoidPlayers.Contains(p.PlayerId) &&
                !context.SuspectPlayers.Contains(p.PlayerId));

            if (safeBystanders == 0)
            {
                score += 0.25f;
            }
            else if (safeBystanders >= 2)
            {
                score -= 0.2f;
            }

            return score;
        }

        public override float CalculateAvoidRoomDecision(LLMAgentBrain brain, LLMDefaultAssistence context, SystemTypes currentRoom)
        {
            float score = 0f;

            if (brain.NearbyPlayersInVision.Count == 0)
            {
                score += 0.15f;
            }

            return score;
        }

        public override float CalculateFollowPlayerDecision(LLMAgentBrain brain, LLMDefaultAssistence context, AMGPlayerData target)
        {
            float score = 0f;

            bool threatNearby = brain.NearbyPlayersInVision.Any(p =>
                context.AvoidPlayers.Contains(p.PlayerId) || context.SuspectPlayers.Contains(p.PlayerId));

            if (threatNearby && context.TrustPlayers.Contains(target.PlayerId))
            {
                score += 0.25f;
            }

            bool allTasksDone = brain.ArtificialTasks != null && brain.ArtificialTasks.All(t => t.IsCompleted);
            if (allTasksDone)
            {
                score += 0.15f;
            }

            return score;
        }

        public override float CalculatePatrolRoomsDecision(LLMAgentBrain brain, LLMDefaultAssistence context, SystemTypes targetRoom)
        {
            float score = 0f;

            bool allTasksDone = brain.ArtificialTasks != null && brain.ArtificialTasks.All(t => t.IsCompleted);
            if (allTasksDone)
            {
                score += 0.30f;
            }

            return score;
        }

        public override float CalculateObserveDecision(LLMAgentBrain brain, LLMDefaultAssistence context, ObserveTarget target)
        {
            float score = 0f;

            switch (target.Kind)
            {
                case ObserveKind.Player:
                    if (context.SuspectPlayers.Contains(target.Player.PlayerId))
                        score += 0.15f;
                    else if (context.TrustPlayers.Contains(target.Player.PlayerId))
                        score -= 0.10f;
                    break;

                case ObserveKind.VisualTask:
                    if (brain.NearbyPlayersInVision.Any(p => context.SuspectPlayers.Contains(p.PlayerId)))
                        score += 0.15f;
                    if (target.Task == TaskTypes.VentCleaning)
                        score += 0.10f;
                    break;

                case ObserveKind.Crowd:
                    if (context.RiskTolerance < 0.4f)
                        score += 0.10f;
                    break;
            }

            return score;
        }
    }
}