using System.Collections.Generic;
using System.Linq;
using AMG.AI.Mind.LLMAgentBrain;
using AMG.AI.Navigation;
using AMG.Utilities;
using AmongUs.GameOptions;
using UnityEngine;

namespace AMG.Models.LLMAssistence.Crewmate
{
    public class DetectiveAssistence(LLMAgentBrain brain) : LLMDefaultAssistence(brain)
    {
        private const float InvestigateCooldownSeconds = 10f;
        private const float InvestigateIntervalSeconds = 1.5f;
        private const float InterrogateDistance = 1.2f;

        private readonly List<RoundDeadBody> _knownBodies = [];
        private readonly List<(byte playerId, byte apparentId, byte bodyId, string room)> _notes = [];
        private readonly HashSet<(byte playerId, byte bodyId)> _investigated = [];

        private int _readyRound = -1;
        private float _investigateReadyAt = float.MaxValue;
        private float _nextInvestigateAt;
        private byte? _huntTargetId;
        private float _huntStartedAt;
        private float _nextHuntRepathTime;
        private readonly HashSet<byte> _gaveUpHuntIds = [];

        public string NotesText()
        {
            var lines = new List<string>();
            foreach (var note in DetectiveNotes ?? [])
            {
                var parts = note.Split(':');
                string victim = AMGPlayers.GetPlayer(byte.Parse(parts[0]))?.PlayerColour ?? $"player {parts[0]}";
                lines.Add($"Marked: {victim}'s body was {parts[3]} {parts[1]}, suspected impostor type: {parts[2]}");
            }
            foreach (var (playerId, apparentId, bodyId, room) in _notes)
            {
                string colour = AMGPlayers.GetPlayer(apparentId)?.PlayerColour ?? $"player {apparentId}";
                string victim = AMGPlayers.GetPlayer(bodyId)?.PlayerColour ?? $"player {bodyId}";
                lines.Add($"Investigated {colour} about {victim}'s death: {colour} was in {room} at the moment {victim} died");
            }
            if (lines.Count == 0) return "";
            return "Detective notes:\n" + string.Join("\n", lines);
        }

        public override void OnMeetingStarted()
        {
            base.OnMeetingStarted();
            for (int i = 0; i < _notes.Count; i++)
            {
                var note = _notes[i];
                if (note.apparentId != note.playerId)
                    _notes[i] = (note.playerId, note.playerId, note.bodyId, note.room);
            }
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
                var seen = visible.FirstOrDefault(p => p != null && ApparentId(p) == playerId);
                if (seen == null) continue;
                var player = AMGPlayers.GetPlayer(seen.PlayerId);
                if (player == null || !player.IsAlive || player.Player == null) continue;
                if (Vector2.Distance(Brain.Vector2Position, seen.GetTruePosition()) > InterrogateDistance) continue;

                foreach (var body in bodies)
                {
                    if (_investigated.Contains((player.PlayerId, body.PlayerId))) continue;
                    if (!BodyHasSuspectsLeft(body.PlayerId)) continue;
                    Investigate(player, body);
                    _nextInvestigateAt = Time.time + InvestigateIntervalSeconds;
                    return;
                }
            }
        }

        protected override LlmCalculatedDecision CalculateInvestigatePlayerDecision()
        {
            if (Brain.IsDead || !Utils.IsShip || Utils.IsMeeting || Utils.IsExiling) return null;
            if (_knownBodies.Count == 0) return null;
            if (InvestigatePlayers == null || InvestigateBodies == null) return null;
            if (Time.time < _investigateReadyAt) return null;

            var visible = Brain.NearbyPlayersInVision ?? [];
            foreach (var (playerId, priority) in InvestigatePlayers.OrderByDescending(p => p.priority))
            {
                if (priority <= 0.85f || playerId == Brain.AgentId) continue;
                var player = AMGPlayers.GetPlayer(playerId);
                if (player == null || !player.IsAlive || player.Player == null) continue;
                bool pending = InvestigateBodies.Any(b => b.priority > 0.01f &&
                    _knownBodies.Any(known => known.PlayerId == b.playerId) &&
                    !_investigated.Contains((playerId, b.playerId)) &&
                    BodyHasSuspectsLeft(b.playerId));
                if (!pending) continue;

                bool isVisible = visible.Any(p => p != null && ApparentId(p) == playerId);
                if (isVisible) _gaveUpHuntIds.Remove(playerId);
                if (_gaveUpHuntIds.Contains(playerId)) continue;

                var target = player;
                return new LlmCalculatedDecision(
                    AgentDecisionType.InvestigatePlayer,
                    () => HuntPlayerAction(target),
                    0.92f);
            }
            return null;
        }

        private bool HuntPlayerAction(AMGPlayerData target)
        {
            if (target == null || !target.IsAlive || target.Player == null) return true;
            if (Vector2.Distance(Brain.Vector2Position, target.Player.GetTruePosition()) <= InterrogateDistance)
                return true;

            var seenControl = (Brain.NearbyPlayersInVision ?? [])
                .FirstOrDefault(p => p != null && ApparentId(p) == target.PlayerId);
            bool isVisible = seenControl != null;
            if (_huntTargetId != target.PlayerId)
            {
                _huntTargetId = target.PlayerId;
                _huntStartedAt = Time.time;
                _nextHuntRepathTime = 0f;
            }
            if (!isVisible && Time.time - _huntStartedAt >= 15f)
            {
                _gaveUpHuntIds.Add(target.PlayerId);
                _huntTargetId = null;
                return true;
            }
            if (Time.time >= _nextHuntRepathTime)
            {
                Vector2 destination = isVisible
                    ? seenControl.GetTruePosition()
                    : _lastSeen.TryGetValue(target.PlayerId, out var seen) ? seen.Position : Brain.Vector2Position;
                var waypoint = destination.GetClosestNode();
                if (waypoint != null)
                {
                    var path = Pathfinder.FindPath(Brain.WaypointPosition, waypoint, out float _);
                    if (path != null && path.Any()) Brain.CommandGoToPath(path);
                }
                _nextHuntRepathTime = Time.time + 0.7f;
            }
            return false;
        }

        protected override void ResetInvestigatePlayerState()
        {
            _huntTargetId = null;
            _nextHuntRepathTime = 0f;
        }

        private int SuspectLimit()
        {
            float limit = GameOptionsManager.Instance?.currentNormalGameOptions?.GetFloat(FloatOptionNames.DetectiveSuspectLimit) ?? 0f;
            return (int)limit;
        }

        private bool BodyHasSuspectsLeft(byte bodyId)
        {
            int limit = SuspectLimit();
            if (limit <= 0) return true;
            return _investigated.Count(entry => entry.bodyId == bodyId) < limit;
        }

        private void Investigate(AMGPlayerData player, RoundDeadBody body)
        {
            _investigated.Add((player.PlayerId, body.PlayerId));

            byte apparentId = ApparentId(player.Player);
            string apparentColour = AMGPlayers.GetPlayer(apparentId)?.PlayerColour ?? player.PlayerColour;
            string victimColour = AMGPlayers.GetPlayer(body.PlayerId)?.PlayerColour ?? $"player {body.PlayerId}";
            string room = RoomAtDeath(player, body);

            string note = $"Investigated {apparentColour} about {victimColour}'s death: {apparentColour} was in {room} at the moment {victimColour} died";
            _notes.Add((player.PlayerId, apparentId, body.PlayerId, room));
            Brain.AddObservation(note, Brain.Vector2Position, true);
            LogManager.LogInfo($"[Detective] {note}");
        }

        private static string RoomAtDeath(AMGPlayerData player, RoundDeadBody body)
        {
            float deathShipSecond = body.TimeOfDeath - AMG.Patches.RoundPatches.RoundPatches.ShipStartedAt;
            var entry = player.PlayerRoomHistory
                .Where(history => history.Time <= deathShipSecond)
                .OrderByDescending(history => history.Time)
                .FirstOrDefault();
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
