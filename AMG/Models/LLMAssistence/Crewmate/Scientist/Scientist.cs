using System.Collections.Generic;
using System.Linq;
using AMG.AI.Mind.LLMAgentBrain;
using AMG.Utilities;
using UnityEngine;

namespace AMG.Models.LLMAssistence.Crewmate
{
    public class ScientistChecks(int id, List<AMGPlayerData> AlivePlayers, List<AMGPlayerData> deadPlayers, List<AMGPlayerData> leftPlayers)
    {
        public int Id { get; } = id;
        public float CheckedAt { get; } = Utils.SecondsSinceShipStart.Value;
        public List<AMGPlayerData> AlivePlayers { get; } = AlivePlayers;
        public List<AMGPlayerData> DeadPlayers { get; } = deadPlayers;
        public List<AMGPlayerData> LeftPlayers { get; } = leftPlayers; // Left the game or died before this round
    }

    public sealed partial class ScientistAssistence(LLMAgentBrain brain) : LLMDefaultAssistence(brain)
    {
        public readonly List<ScientistChecks> LastChecks = [];

        public override void Update()
        {
            if (Utils.SecondsSinceShipStart is not float shipTime)
            {
                _lastVitalsCheck = 0f;
                _lastVitalsRollTime = -999f;
                base.Update();
                return;
            }

            if (shipTime < _lastVitalsCheck) _lastVitalsCheck = 0f;

            if (!Brain.IsDead)
            {
                var role = GetScientistRole();
                if (role != null && !Brain.HasOverrideUpdate())
                {
                    if (IsVitalsOpen(role))
                    {
                        _lastVitalsCheck = shipTime;
                        StartVitalsHoldOverride(role);
                        return;
                    }

                    if (Time.time - _lastVitalsRollTime >= IntervalTime)
                    {
                        _lastVitalsRollTime = Time.time;
                        float trigger = CalculateScientistCheckVitalsDecision(role, shipTime);

                        if (trigger > 0f && (trigger >= 1f || RandomizerExtensions.GetSecureNextSingle() < trigger))
                        {
                            OpenVitals(role);
                            _lastVitalsCheck = shipTime;

                            if (IsVitalsOpen(role))
                            {
                                StartVitalsHoldOverride(role);
                                return;
                            }
                        }
                    }
                }
            }

            base.Update();
        }

        private void StartVitalsHoldOverride(ScientistRole role)
        {
            var closeIn = Time.time + VITALS_CHECK_DURATION;

            Brain.SetOverrideUpdate(VITALS_CHECK_DURATION + 1f, () =>
            {
                if (Brain.IsDead || Utils.IsMeeting || Utils.IsExiling || !Utils.SecondsSinceShipStart.HasValue)
                {
                    CloseVitals(role);
                    return true;
                }

                if (!IsVitalsOpen(role))
                {
                    if (Utils.SecondsSinceShipStart is float closedAt)
                        _lastVitalsCheck = closedAt;
                    return true;
                }

                if (Time.time >= closeIn)
                {
                    LastChecks.Add(CreateCheck());
                    CloseVitals(role);
                    if (Utils.SecondsSinceShipStart is float checkedAt)
                        _lastVitalsCheck = checkedAt;
                    return true;
                }

                return false;
            });
        }

        private ScientistChecks CreateCheck()
        {
            var currentRoundDeadIds = (Utils.Round.CurrentRoundDeadBodies ?? [])
                .Select(b => b.PlayerId)
                .ToHashSet();

            List<AMGPlayerData> alivePlayers = [];
            List<AMGPlayerData> deadPlayers = [];
            List<AMGPlayerData> leftPlayers = [];

            foreach (var p in AMGPlayers.AllPlayers)
            {
                if (p.IsAlive)
                    alivePlayers.Add(p);
                else if (currentRoundDeadIds.Contains(p.PlayerId))
                    deadPlayers.Add(p);
                else
                    leftPlayers.Add(p);
            }

            return new ScientistChecks(LastChecks.Count + 1, alivePlayers, deadPlayers, leftPlayers);
        }
    }
}