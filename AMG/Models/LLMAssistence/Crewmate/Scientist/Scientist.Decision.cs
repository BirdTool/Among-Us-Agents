using System;
using AMG.Utilities;

namespace AMG.Models.LLMAssistence.Crewmate
{
    public sealed partial class ScientistAssistence
    {
        private float _lastVitalsCheck; // ShipTime
        // private float _lastVitalsRollTime = -999f; // Time.time

        private const float MIN_INTERVAL = 3f;
        private const float TIME_MULTIPLIER = 0.032f;
        private const float VITALS_CHECK_DURATION = 1f;

        private const float FOLLOW_PLAYER_MULTIPLIER = 0.35f;
        private const float AVOID_PLAYER_MULTIPLIER = 0.15f;

        private const float DECISION_CHECK_RATE = 1f;

        private float CalculateScientistVitalsRate(ScientistRole role, float shipTime)
        {
            if (Brain.IsDead || Brain.IsDoingTask || Brain.CurrentSabotageStep != null)
                return 0f;

            if (Utils.Sabotages.IsCommsSabotaged(ShipStatus.Instance))
                return 0f;

            if (_currentDecisionType == AgentDecisionType.FixSabotage)
                return 0f;

            if (role == null || IsVitalsOpen(role) || !CanOpenVitals(role))
                return 0f;

            float priority = Brain.Assistence.VitalsCheckPriority;
            if (priority <= 0f) return 0f;

            float elapsed = shipTime - _lastVitalsCheck;
            if (elapsed <= MIN_INTERVAL) return 0f;

            float baseRate = Math.Clamp((elapsed - MIN_INTERVAL) * TIME_MULTIPLIER * priority, 0f, 1f);

            float contextMultiplier = _currentDecisionType switch
            {
                AgentDecisionType.FollowPlayer => FOLLOW_PLAYER_MULTIPLIER,
                AgentDecisionType.AvoidPlayer => AVOID_PLAYER_MULTIPLIER,
                _ => 1f
            };

            return baseRate * contextMultiplier;
        }
    }
}