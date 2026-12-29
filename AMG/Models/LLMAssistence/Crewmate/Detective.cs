using System.Collections.Generic;
using System.Linq;
using AMG.AI.Mind.LLMAgentBrain;
using AMG.Utilities;
using UnityEngine;

namespace AMG.Models.LLMAssistence.Crewmate
{
    public class DetectiveAssistence(LLMAgentBrain brain) : LLMDefaultAssistence(brain)
    {
        private const float InvestigateCooldownSeconds = 10f;
        private const float InvestigateIntervalSeconds = 2f;

        private readonly List<RoundDeadBody> _knownBodies = [];
        private readonly List<string> _notes = [];
        private readonly HashSet<(byte playerId, byte bodyId)> _investigated = [];

        private int _readyRound = -1;
        private float _investigateReadyAt = float.MaxValue;
        private float _nextInvestigateAt;

        public string NotesText()
        {
            if (_notes.Count == 0) return "";
            return "Detective notes:\n" + string.Join("\n", _notes);
        }

        public override void OnMeetingStarted()
        {
            base.OnMeetingStarted();
            var bodies = Utils.Round.DiscussedRound?.Bodies ?? [];
            foreach (var body in bodies)
            {
                if (_knownBodies.All(known => known.PlayerId != body.PlayerId))
                    _knownBodies.Add(body);
            }
        }

        protected override void RoleUpdate()
        {
            if (Brain.IsDead || !Utils.IsShip || Utils.IsMeeting || Utils.IsExiling) return;
            if (_knownBodies.Count == 0) return;
            if (InvestigatePlayers == null || InvestigatePlayers.Count == 0) return;
            if (InvestigateBodies == null || InvestigateBodies.Count == 0) return;

            int round = Utils.Round.CurrentRoundNumber;
            if (_readyRound != round)
            {
                _readyRound = round;
                _investigateReadyAt = Time.time + InvestigateCooldownSeconds;
            }
            if (Time.time < _investigateReadyAt || Time.time < _nextInvestigateAt) return;

            var visible = Brain.NearbyPlayersInVision ?? [];

            var players = InvestigatePlayers
                .Where(p => p.priority > 0.01f && p.playerId != Brain.AgentId)
                .OrderByDescending(p => p.priority);
            var bodies = InvestigateBodies
                .Where(b => b.priority > 0.01f)
                .OrderByDescending(b => b.priority)
                .Select(b => _knownBodies.FirstOrDefault(known => known.PlayerId == b.playerId))
                .Where(body => body != null)
                .ToList();
            if (bodies.Count == 0) return;

            foreach (var (playerId, _) in players)
            {
                var player = AMGPlayers.GetPlayer(playerId);
                if (player == null || !player.IsAlive || player.Player == null) continue;
                if (!visible.Any(p => p != null && p.PlayerId == playerId)) continue;

                foreach (var body in bodies)
                {
                    if (_investigated.Contains((playerId, body.PlayerId))) continue;
                    Investigate(player, body);
                    _nextInvestigateAt = Time.time + InvestigateIntervalSeconds;
                    return;
                }
            }
        }

        private void Investigate(AMGPlayerData player, RoundDeadBody body)
        {
            _investigated.Add((player.PlayerId, body.PlayerId));

            byte apparentId = ApparentId(player.Player);
            string apparentColour = AMGPlayers.GetPlayer(apparentId)?.PlayerColour ?? player.PlayerColour;
            string victimColour = AMGPlayers.GetPlayer(body.PlayerId)?.PlayerColour ?? $"player {body.PlayerId}";
            string room = RoomAtDeath(player, body);

            string note = $"Investigated {apparentColour} about {victimColour}'s death: {apparentColour} was in {room} at the moment {victimColour} died";
            _notes.Add(note);
            Brain.AddObservation(note, Brain.Vector2Position, true);
            LogManager.LogInfo($"[Detective] {note}");
        }

        private static string RoomAtDeath(AMGPlayerData player, RoundDeadBody body)
        {
            float deathShipSecond = body.TimeOfDeath - AMG.Patches.RoundPatches.RoundPatches.ShipStartedAt;
            var entry = player.PlayerRoomHistory
                .Where(history => history.Time <= deathShipSecond)
                .OrderByDescending(history => history.Time)
                .FirstOrDefault()
                ?? player.PlayerRoomHistory.FirstOrDefault();
            if (entry == null) return "an unknown place";

            if (entry.Room == SystemTypes.Hallway)
            {
                var waypoint = entry.Position.GetClosestNode();
                if (waypoint != null && waypoint.NeighborRooms != null && waypoint.NeighborRooms.Any())
                    return $"the hallway between {string.Join(", ", waypoint.NeighborRooms)}";
                return "a hallway";
            }
            return entry.Room.ToString();
        }
    }
}
