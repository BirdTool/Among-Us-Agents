using System;
using AMG.Utilities;

namespace AMG.Models.LLMAssistence.Crewmate
{
    public sealed partial class ScientistAssistence
    {
        private float _lastVitalsCheck; // ShipTime da última abertura/fechamento
        private float _lastVitalsRollTime = -999f; // Time.time da última rolagem

        private const float MIN_INTERVAL = 3f;
        private const float TIME_MULTIPLIER = 0.14f;
        private const float VITALS_CHECK_DURATION = 1f;

        private const float FOLLOW_PLAYER_MULTIPLIER = 0.35f;
        private const float AVOID_PLAYER_MULTIPLIER = 0.15f;

        private float CalculateScientistCheckVitalsDecision(ScientistRole role, float shipTime)
        {
            if (Brain.IsDead || Brain.IsDoingTask || Brain.CurrentSabotageStep != null)
                return 0f;

            if (_currentDecisionType is AgentDecisionType.DoTask or AgentDecisionType.FixSabotage)
                return 0f;

            if (role == null || IsVitalsOpen(role) || !CanOpenVitals(role))
                return 0f;

            float priority = Brain.Assistence.VitalsCheckPriority;
            if (priority <= 0f) return 0f;

            float elapsed = shipTime - _lastVitalsCheck;
            if (elapsed <= MIN_INTERVAL) return 0f;

            float baseScore = Math.Clamp((elapsed - MIN_INTERVAL) * TIME_MULTIPLIER * priority, 0f, 1f);

            float contextMultiplier = _currentDecisionType switch
            {
                AgentDecisionType.FollowPlayer => FOLLOW_PLAYER_MULTIPLIER,
                AgentDecisionType.AvoidPlayer => AVOID_PLAYER_MULTIPLIER,
                _ => 1f
            };

            return Math.Clamp(baseScore * contextMultiplier, 0f, 1f);
        }
    }
}