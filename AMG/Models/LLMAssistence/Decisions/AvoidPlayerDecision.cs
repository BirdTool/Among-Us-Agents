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
        private LlmCalculatedDecision CalculateAvoidPlayerDecision()
        {
            var visiblePlayers = Brain.NearbyPlayersInVision;
            if (visiblePlayers == null || visiblePlayers.Count == 0)
            {
                CurrentAvoidPlayer = null;
                return null;
            }

            Vector2 myPos = Brain.Vector2Position;
            AMGPlayerData worstThreat = null;
            float highestThreatScore = 0f;

            foreach (var visible in visiblePlayers)
            {
                if (visible == null)
                    continue;

                byte id = visible.PlayerId;
                var playerData = AMGPlayers.GetPlayer(id);
                if (playerData == null || !playerData.IsAlive)
                    continue;

                var playerControl = playerData.Player;
                if (playerControl == null)
                    continue;

                bool isExplicitAvoid = AvoidPlayers != null && AvoidPlayers.Contains(id);
                bool isSuspect = SuspectPlayers != null && SuspectPlayers.Contains(id);

                if (!isExplicitAvoid && !(isSuspect && RiskTolerance < 0.45f))
                    continue;

                float dist = Vector2.Distance(myPos, playerControl.GetTruePosition());

                float score = isExplicitAvoid ? 0.55f : 0.30f;

                float proximityFactor = Mathf.Clamp01(1f - (dist / 6.5f));
                score += proximityFactor * 0.35f;

                score += (1f - RiskTolerance) * 0.20f;

                if (score > highestThreatScore)
                {
                    highestThreatScore = score;
                    worstThreat = playerData;
                }
            }

            if (worstThreat == null)
            {
                CurrentAvoidPlayer = null;
                return null;
            }

            highestThreatScore += DecisionsHelper.CalculateAvoidPlayerDecision(Brain, this, worstThreat);

            if (_currentDecisionType == AgentDecisionType.AvoidPlayer)
            {
                highestThreatScore += CurrentDecisionWeigh * 0.8f;

                if (Time.time - _lastDecisionChangeTime < CurrentDecisionMinimumTime &&
                    CurrentAvoidPlayer?.PlayerId == worstThreat.PlayerId)
                {
                    highestThreatScore += CurrentDecisionWeigh * 0.5f;
                }
            }

            CurrentAvoidPlayer = worstThreat;

            float finalScore = Mathf.Clamp(highestThreatScore, 0f, 1f);
            return new LlmCalculatedDecision(() => true, finalScore);
        }
    }
}
