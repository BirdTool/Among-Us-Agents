using System;
using System.Collections.Generic;
using System.Linq;
using AMG.Models.LLMAgentBrainModels;
using AMG.Models.LLMAssistence.Crewmate;
using AMG.Models.Signals;
using AMG.Utilities;
using UnityEngine;

namespace AMG.AI.Mind.LLMAgentBrain
{
    public partial class LLMAgentBrain
    {
        private readonly List<(int round, LlmTimeline timeline)> _timeline = [];

        public IReadOnlyList<(int round, LlmTimeline timeline)> Timeline => _timeline;

        public string AllTranscript
            => string.Join("\n", _timeline.Select(t => $"Round {t.round}: {t.timeline.Transcript}"));

        // In a meeting this is the round that just ended (see Utils.Round.DiscussedRound).
        public string GetCurrentRoundTranscript(bool importantOnly = false)
        {
            int currentRound = Utils.Round.DiscussedRoundNumber;
            return string.Join("\n",
                _timeline
                    .Where(t => t.round == currentRound && (!importantOnly || t.timeline.Important))
                    .Select(t => t.timeline.Transcript));
        }

        public List<LlmTimeline> GetCurrentTimelineRound()
        {
            int currentRound = Utils.Round.DiscussedRoundNumber;
            return [.. _timeline
                .Where(t => t.round == currentRound)
                .Select(t => t.timeline)];
        }

        public void ClearTimeline() => _timeline.Clear();

        public void AddSawKiling(AMGPlayerData killer, AMGPlayerData victim)
        {
            if (killer == null) throw new ArgumentNullException(nameof(killer));
            if (victim == null) throw new ArgumentNullException(nameof(victim));

            string killerName = killer.PlayerName;
            string victimName = victim.PlayerName;
            string killerColour = killer.PlayerColour;
            string victimColour = victim.PlayerColour;
            RegisterTimelineEvent(
                $"Saw {killerName} ({killerColour}) killing {victimName} ({victimColour})",
                victim.Player.GetTruePosition(), true);
        }

        public void AddSawPlayerVenting(VentSignal signal, AMGPlayerData apparentPlayer)
        {
            if (signal == null) throw new ArgumentNullException(nameof(signal));

            string action = signal.IsLeaving ? "leaving" : "entering";
            string text = apparentPlayer != null
                ? $"Saw {apparentPlayer.PlayerName} ({apparentPlayer.PlayerColour}) {action} the vent"
                : signal.IsInvisible
                    ? $"Saw someone invisible {action} the vent (the vent moved, but nobody was visible)"
                    : $"Saw a disguised player {action} the vent, but could not tell who he looked like";
            RegisterTimelineEvent(text, signal.Position, true);
        }

        public void AddObservation(string text, Vector2 position, bool important = false) => RegisterTimelineEvent(text, position, important);

        public void AddVitalsCheck(ScientistChecks check, ScientistChecks previousCheck = null)
        {
            if (check == null) throw new ArgumentNullException(nameof(check));

            bool isFirstCheck = previousCheck == null;
            if (!isFirstCheck)
            {
                bool statusUnchanged =
                    SamePlayerIds(check.AlivePlayers, previousCheck.AlivePlayers) &&
                    SamePlayerIds(check.DeadPlayers, previousCheck.DeadPlayers) &&
                    SamePlayerIds(check.LeftPlayers, previousCheck.LeftPlayers);

                if (statusUnchanged)
                {
                    bool seenChanged = !SamePlayerIds(check.PlayersSeenDuringCheck, previousCheck.PlayersSeenDuringCheck);
                    string text = seenChanged && check.PlayersSeenDuringCheck.Count > 0
                        ? $"Vitals check #{check.Id}: nothing changed ({check.CheckedAt - previousCheck.CheckedAt:F0}s since last check) | Seen nearby: {FormatPlayers(check.PlayersSeenDuringCheck)}"
                        : $"Vitals check #{check.Id}: nothing changed";

                    RegisterTimelineEvent(text, Vector2Position, important: false);
                    return;
                }
            }

            List<string> parts = [];
            bool newDeath = false;

            if (isFirstCheck)
            {
                newDeath = check.DeadPlayers.Count > 0;
                parts.Add(check.DeadPlayers.Count > 0
                    ? $"Dead this round: {FormatPlayers(check.DeadPlayers)}"
                    : "Dead this round: none");
                parts.Add($"Alive: {FormatPlayers(check.AlivePlayers)}");
                if (check.LeftPlayers.Count > 0)
                    parts.Add($"Left/prior dead: {FormatPlayers(check.LeftPlayers)}");
            }
            else
            {
                var prevDeadIds = previousCheck.DeadPlayers.Select(p => p.PlayerId).ToHashSet();
                var prevLeftIds = previousCheck.LeftPlayers.Select(p => p.PlayerId).ToHashSet();

                var newDead = check.DeadPlayers.Where(p => !prevDeadIds.Contains(p.PlayerId)).ToList();
                var newLeft = check.LeftPlayers.Where(p => !prevLeftIds.Contains(p.PlayerId)).ToList();

                newDeath = newDead.Count > 0;
                if (newDead.Count > 0)
                {
                    float window = check.CheckedAt - previousCheck.CheckedAt;
                    parts.Add($"New deaths ({window:F0}s window since last check): {FormatPlayers(newDead)}");
                }
                if (newLeft.Count > 0)
                    parts.Add($"New left: {FormatPlayers(newLeft)}");
                parts.Add($"Alive: {FormatPlayers(check.AlivePlayers)}");
            }

            if (check.PlayersSeenDuringCheck.Count > 0)
                parts.Add(FormatSeenDuringCheck(check, previousCheck));

            RegisterTimelineEvent($"Vitals check #{check.Id} | {string.Join(" | ", parts)}", Vector2Position, important: newDeath);
        }

        private const float ShortAlibiWindowSeconds = 6f;

        private static string FormatSeenDuringCheck(ScientistChecks check, ScientistChecks previousCheck)
        {
            string players = FormatPlayers(check.PlayersSeenDuringCheck);
            if (previousCheck == null)
            {
                return check.DeadPlayers.Count > 0
                    ? $"Seen nearby during check (NOT cleared: deaths could have happened anytime since round start): {players}"
                    : $"Seen nearby during check: {players}";
            }

            float elapsed = check.CheckedAt - previousCheck.CheckedAt;
            if (elapsed <= ShortAlibiWindowSeconds)
            {
                return $"Seen nearby during check (strong alibi: only {elapsed:F0}s since last check): {players}";
            }

            return $"Seen nearby during check (NOT cleared: {elapsed:F0}s since last check is enough time to kill and walk over): {players}";
        }

        private static bool SamePlayerIds(List<AMGPlayerData> a, List<AMGPlayerData> b)
        {
            if (a.Count != b.Count) return false;
            var aIds = a.Select(p => p.PlayerId).ToHashSet();
            return b.All(p => aIds.Contains(p.PlayerId));
        }

        private static string FormatPlayers(IEnumerable<AMGPlayerData> players)
            => string.Join(", ", players.Select(p => $"P{p.PlayerId}: {p.PlayerName}"));

        // Where the agent really was the last time the game was being played (not teleported by a meeting).
        private Vector2? _lastGameplayPosition;
        public Vector2 LastGameplayPosition
        {
            get => _lastGameplayPosition ?? Vector2Position;
            set => _lastGameplayPosition = value;
        }

        // An event written while the meeting teleport happens would say the agent was in the cafeteria.
        private void RegisterTimelineEvent(string txt, Vector2 position, bool important = false)
        {
            Vector2 self = PostMeetingGrace.IsUnreliable ? LastGameplayPosition : Vector2Position;
            _timeline.Add((Utils.Round.CurrentRoundNumber, new LlmTimeline(txt, position, self) { Important = important }));
        }
    }
}