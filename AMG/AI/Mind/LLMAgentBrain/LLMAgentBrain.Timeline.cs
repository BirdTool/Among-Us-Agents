using System;
using System.Collections.Generic;
using System.Linq;
using AMG.Models.LLMAgentBrainModels;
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