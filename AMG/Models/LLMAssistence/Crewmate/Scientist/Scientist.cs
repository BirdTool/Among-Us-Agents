using System.Collections.Generic;
using System.Linq;
using AMG.AI.Mind.LLMAgentBrain;
using AMG.Utilities;
using UnityEngine;

namespace AMG.Models.LLMAssistence.Crewmate
{
    public class ScientistChecks(
        int id,
        List<AMGPlayerData> AlivePlayers,
        List<AMGPlayerData> deadPlayers,
        List<AMGPlayerData> leftPlayers,
        List<AMGPlayerData> playersSeenDuringCheck)
    {
        public int Id { get; } = id;
        public float CheckedAt { get; } = Utils.SecondsSinceShipStart.Value;
        public List<AMGPlayerData> AlivePlayers { get; } = AlivePlayers;
        public List<AMGPlayerData> DeadPlayers { get; } = deadPlayers;
        public List<AMGPlayerData> LeftPlayers { get; } = leftPlayers; // Left the game or died before this round
        public List<AMGPlayerData> PlayersSeenDuringCheck { get; } = playersSeenDuringCheck;
    }

    public sealed partial class ScientistAssistence(LLMAgentBrain brain) : LLMDefaultAssistence(brain)
    {
        public readonly List<ScientistChecks> LastChecks = [];

        public override void Update()
        {
            if (!Brain.IsDead && !Brain.HasOverrideUpdate())
            {
                var role = GetScientistRole();
                if (role != null && IsVitalsOpen(role))
                {
                    if (Utils.SecondsSinceShipStart is float shipTime)
                        _lastVitalsCheck = shipTime;

                    StartVitalsHoldOverride(role);
                    return;
                }
            }

            base.Update();
        }

        private void StartVitalsHoldOverride(ScientistRole role)
        {
            var closeIn = Time.time + VITALS_CHECK_DURATION;
            HashSet<byte> seenDuringCheckIds = [];
            CollectVisiblePlayers(seenDuringCheckIds);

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

                CollectVisiblePlayers(seenDuringCheckIds);

                if (Time.time >= closeIn)
                {
                    LastChecks.Add(CreateCheck(seenDuringCheckIds));
                    CloseVitals(role);
                    if (Utils.SecondsSinceShipStart is float checkedAt)
                        _lastVitalsCheck = checkedAt;
                    return true;
                }

                return false;
            });
        }

        private void CollectVisiblePlayers(HashSet<byte> seenIds)
        {
            foreach (var player in Brain.NearbyPlayersInVision ?? [])
            {
                if (player == null) continue;
                seenIds.Add(ApparentId(player));
            }
        }

        private ScientistChecks CreateCheck(HashSet<byte> seenDuringCheckIds)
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

            List<AMGPlayerData> playersSeenDuringCheck = [.. seenDuringCheckIds
                .Select(AMGPlayers.GetPlayer)
                .Where(p => p != null)];

            return new ScientistChecks(LastChecks.Count + 1, alivePlayers, deadPlayers, leftPlayers, playersSeenDuringCheck);
        }
    }
}