using System.Collections.Generic;
using System.Linq;
using System.Text;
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

        public string ToPrompt()
        {
            StringBuilder sb = new();
            sb.AppendLine($"CHECK #{Id}");
            sb.AppendLine($"TIME: {CheckedAt:F2}");
            sb.AppendLine();

            sb.AppendLine("ALIVE (alive during check):");
            foreach (var p in AlivePlayers)
            {
                sb.AppendLine($"  - P{p.PlayerId}: {p.PlayerName}");
            }
            sb.AppendLine();

            sb.AppendLine("DEAD (died this round):");
            foreach (var p in DeadPlayers)
            {
                sb.AppendLine($"  - P{p.PlayerId}: {p.PlayerName}");
            }
            sb.AppendLine();

            sb.AppendLine("LEFT (died before this round or left the game):");
            foreach (var p in LeftPlayers)
            {
                sb.AppendLine($"  - P{p.PlayerId}: {p.PlayerName}");
            }
            sb.AppendLine();

            sb.AppendLine("SEEN NEARBY DURING CHECK (only an alibi if the previous check was very recent):");
            foreach (var p in PlayersSeenDuringCheck)
            {
                sb.AppendLine($"  - P{p.PlayerId}: {p.PlayerName}");
            }
            sb.AppendLine();

            return sb.ToString();
        }
    }

    public sealed partial class ScientistAssistence(LLMAgentBrain brain) : LLMDefaultAssistence(brain)
    {
        public readonly List<ScientistChecks> LastChecks = [];

        public override void OnMeetingStarted()
        {
            base.OnMeetingStarted();
            LastChecks.Clear();
        }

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
                    var previousCheck = LastChecks.Count > 0 ? LastChecks[^1] : null;
                    var check = CreateCheck(seenDuringCheckIds);
                    LastChecks.Add(check);
                    Brain.AddVitalsCheck(check, previousCheck);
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