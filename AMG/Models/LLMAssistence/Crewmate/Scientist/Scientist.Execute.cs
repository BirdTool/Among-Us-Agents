using System;
using AMG.Utilities;
using UnityEngine;

namespace AMG.Models.LLMAssistence.Crewmate
{
    public sealed partial class ScientistAssistence
    {
        private float _lastDecisionCheck;

        protected override void RoleUpdate()
        {
            if (Time.time - _lastDecisionCheck < DECISION_CHECK_RATE) return;
            _lastDecisionCheck = Time.time;

            if (Utils.SecondsSinceShipStart is not float shipTime)
            {
                _lastVitalsCheck = 0f;
                return;
            }

            if (shipTime < _lastVitalsCheck)
                _lastVitalsCheck = 0f;

            if (PostMeetingGrace.IsUnreliable)
            {
                _lastVitalsCheck = shipTime;
                return;
            }

            if (Brain.IsDead || Brain.HasOverrideUpdate()) return;

            var role = GetScientistRole();
            if (role == null) return;

            float ratePerSecond = CalculateScientistVitalsRate(role, shipTime);
            if (ratePerSecond <= 0f) return;

            float chance = 1f - MathF.Exp(-ratePerSecond * DECISION_CHECK_RATE);
            if (RandomizerExtensions.GetSecureNextSingle() < chance)
            {
                OpenVitals(role);

                if (IsVitalsOpen(role))
                {
                    _lastVitalsCheck = shipTime;
                    StartVitalsHoldOverride(role);
                }
            }
        }
    }
}