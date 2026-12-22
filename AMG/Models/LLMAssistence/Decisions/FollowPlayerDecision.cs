using System.Collections.Generic;
using System.Linq;
using AMG.Utilities;
using UnityEngine;

namespace AMG.Models.LLMAssistence
{
    public partial class LLMDefaultAssistence
    {
        protected virtual LlmCalculatedDecision CalculateFollowPlayerDecision()
        {
            var alivePlayers = AMGPlayers.AlivePlayers;
            if (alivePlayers == null || alivePlayers.Count == 0)
            {
                CurrentFollowPlayer = null;
                return null;
            }

            Vector2 myPos = Brain.Vector2Position;
            var visiblePlayers = Brain.NearbyPlayersInVision;

            AMGPlayerData bestTarget = null;
            float bestScore = float.MinValue;

            var candidates = new Dictionary<byte, float>();

            if (FollowPlayers != null)
            {
                foreach (var (playerId, priority) in FollowPlayers)
                {
                    if (priority > 0.01f)
                        candidates[playerId] = priority;
                }
            }

            if (!Brain.IsImpostor && RiskTolerance < 0.45f && TrustPlayers != null)
            {
                float trustFollowPriority = (0.45f - RiskTolerance) * 1.1f;
                foreach (byte trustedId in TrustPlayers)
                {
                    if (!candidates.ContainsKey(trustedId))
                        candidates[trustedId] = trustFollowPriority;
                }
            }

            if (Brain.IsImpostor && StickWithPartner > 0.05f)
            {
                foreach (var partner in AMGPlayers.Impostors)
                {
                    if (partner != null && partner.IsAlive && partner.PlayerId != Brain.AgentId)
                    {
                        if (!candidates.TryGetValue(partner.PlayerId, out float existing) || StickWithPartner > existing)
                            candidates[partner.PlayerId] = StickWithPartner;
                    }
                }
            }

            if (candidates.Count == 0)
            {
                CurrentFollowPlayer = null;
                return null;
            }

            foreach (var (targetId, priority) in candidates)
            {
                if (AvoidPlayers != null && AvoidPlayers.Contains(targetId))
                    continue;

                var targetData = AMGPlayers.GetPlayer(targetId);
                if (targetData == null || !targetData.IsAlive)
                    continue;

                var targetControl = targetData.Player;
                if (targetControl == null)
                    continue;

                Vector2 targetPos = targetControl.GetTruePosition();
                var targetRoom = targetPos.GetClosestNode().Room;
                float dist = Vector2.Distance(myPos, targetPos);
                bool isVisible = visiblePlayers != null && visiblePlayers.Any(p => p != null && p.PlayerId == targetId);

                float score = Mathf.Lerp(0.15f, 0.65f, Mathf.Clamp01(priority));

                if (AvoidRooms != null && AvoidRooms.Contains(targetRoom))
                {
                    score -= Mathf.Lerp(0.55f, 0.2f, RiskTolerance);
                }

                if (isVisible)
                {
                    if (dist <= 2.2f)
                        score -= 0.1f;
                    else
                        score += 0.15f;
                }
                else
                {
                    score -= Mathf.Clamp(dist * 0.008f, 0f, 0.18f);
                }

                if (CurrentFollowPlayer?.PlayerId == targetData.PlayerId)
                    score += 0.12f;

                if (score > bestScore)
                {
                    bestScore = score;
                    bestTarget = targetData;
                }
            }

            if (bestTarget == null)
            {
                CurrentFollowPlayer = null;
                return null;
            }

            bestScore += DecisionsHelper.CalculateFollowPlayerDecision(Brain, this, bestTarget);

            if (_currentDecisionType == AgentDecisionType.FollowPlayer)
            {
                bestScore += CurrentDecisionWeigh;

                if (Time.time - _lastDecisionChangeTime < CurrentDecisionMinimumTime &&
                    CurrentFollowPlayer?.PlayerId == bestTarget.PlayerId)
                {
                    bestScore += CurrentDecisionWeigh * 0.5f;
                }
            }

            CurrentFollowPlayer = bestTarget;
            float playerPriority = FollowPlayers.First(p => p.playerId == CurrentFollowPlayer.PlayerId).priority;

            float finalScore = Mathf.Clamp(bestScore, 0f, 1f);
            return new LlmCalculatedDecision(AgentDecisionType.FollowPlayer, () => FollowPlayerAction(bestTarget, playerPriority), finalScore);
        }
    }
}
