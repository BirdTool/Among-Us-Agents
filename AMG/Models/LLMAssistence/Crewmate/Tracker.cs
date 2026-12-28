using System.Collections.Generic;
using System.Linq;
using AMG.AI.Mind.LLMAgentBrain;
using AMG.AI.Navigation;
using AMG.Enums.SafeRpcEnums;
using AMG.Utilities;
using UnityEngine;

namespace AMG.Models.LLMAssistence.Crewmate
{
    public class TrackerAssistence(LLMAgentBrain brain) : LLMDefaultAssistence(brain)
    {
        private byte? _huntTargetId;
        private float _huntStartedAt;
        private float _nextHuntRepathTime;
        private Waypoint _lastSeenHuntWaypoint;
        private readonly HashSet<byte> _gaveUpHuntIds = [];

        private readonly List<(string colour, List<string> route)> _routes = [];
        private byte? _routeTargetId;
        private string _routeTargetColour;
        private string _lastRouteRoom;
        private readonly List<(float time, Vector2 position)> _positionSamples = [];

        public string RoutesText()
        {
            if (_routes.Count == 0) return "";
            var lines = new List<string> { "Routes of players you tracked:" };
            foreach (var (colour, route) in _routes)
                lines.Add($"{colour}: {string.Join(" -> ", route)}");
            return string.Join("\n", lines);
        }

        protected override void RoleUpdate()
        {
            if (Brain.IsTracking && Brain.TrackingTargetId.HasValue)
            {
                byte targetId = Brain.TrackingTargetId.Value;
                var target = AMGPlayers.GetPlayer(targetId);

                if (_routeTargetId != targetId)
                {
                    _routeTargetId = targetId;
                    _routeTargetColour = target?.PlayerColour ?? $"player {targetId}";
                    _lastRouteRoom = null;
                    _positionSamples.Clear();
                    _routes.Add((_routeTargetColour, []));
                    Brain.AddObservation($"Started tracking: {_routeTargetColour}", Brain.Vector2Position, true);
                }

                if (target?.Player != null)
                {
                    _positionSamples.Add((Time.time, target.Player.GetTruePosition()));
                    float shownTime = Time.time - Brain.TrackingDelay;
                    var shown = _positionSamples.LastOrDefault(sample => sample.time <= shownTime);
                    if (shown.position != default)
                    {
                        string room = RoomLabel(shown.position);
                        if (room != _lastRouteRoom)
                        {
                            _lastRouteRoom = room;
                            int second = (int)(Utils.SecondsSinceShipStart ?? 0f);
                            _routes[^1].route.Add($"{second}: {room}");
                        }
                    }
                    _positionSamples.RemoveAll(sample => sample.time < shownTime - 1f);
                }

                string stopReason = null;
                if (target == null || !target.IsAlive) stopReason = "the tracked player was killed";
                else if (Utils.Sabotages.IsCommsSabotaged(ShipStatus.Instance)) stopReason = "comms were sabotaged";
                else if (Utils.IsMeeting) stopReason = "the meeting started";
                else if (Time.time - Brain.TrackingStartedAt >= Brain.TrackingDuration) stopReason = "tracking time ended";

                if (stopReason != null) StopRoute(stopReason);
            }
            else if (_routeTargetId.HasValue)
            {
                StopRoute("you stopped tracking manually");
            }
        }

        private void StopRoute(string reason)
        {
            Brain.AddObservation($"Stopped tracking {_routeTargetColour} because: {reason}", Brain.Vector2Position, true);
            Brain.ClearTrackingMirror(startCooldown: true);
            _routeTargetId = null;
            _routeTargetColour = null;
            _lastRouteRoom = null;
            _positionSamples.Clear();
        }

        private static string RoomLabel(Vector2 position)
        {
            var waypoint = position.GetClosestNode();
            if (waypoint == null) return "unknown";
            if (waypoint.Room == SystemTypes.Hallway)
                return $"Hallway between {string.Join(", ", waypoint.NeighborRooms)}";
            return waypoint.Room.ToString();
        }

        protected override LlmCalculatedDecision CalculateTrackPlayerDecision()
        {
            if (Brain.IsDead || Brain.IsTracking || !Utils.IsShip || Utils.IsMeeting) return null;
            if (Time.time < Brain.TrackingCooldownUntil) return null;
            if (Utils.Sabotages.IsCommsSabotaged(ShipStatus.Instance)) return null;
            if (TrackPlayers == null || TrackPlayers.Count == 0) return null;

            var visible = Brain.NearbyPlayersInVision ?? [];
            var candidates = new List<(AMGPlayerData player, float priority, bool isVisible, float distance)>();

            foreach (var (playerId, priority) in TrackPlayers)
            {
                if (priority <= 0.01f || playerId == Brain.AgentId) continue;
                var player = AMGPlayers.GetPlayer(playerId);
                if (player == null || !player.IsAlive || player.Player == null) continue;

                bool isVisible = visible.Any(p => p != null && p.PlayerId == playerId);
                if (isVisible) _gaveUpHuntIds.Remove(playerId);
                float distance = Vector2.Distance(Brain.Vector2Position, player.Player.GetTruePosition());
                candidates.Add((player, priority, isVisible, distance));
            }

            if (candidates.Count == 0) return null;

            var visibleCandidates = candidates.Where(c => c.isVisible).ToList();
            if (visibleCandidates.Count > 0)
            {
                var chosen = visibleCandidates
                    .OrderByDescending(c => c.priority)
                    .ThenByDescending(c => SuspicionRank(c.player.PlayerId))
                    .ThenBy(c => c.distance)
                    .ThenBy(_ => UnityEngine.Random.value)
                    .First();

                _huntTargetId = null;
                float score = Mathf.Lerp(0.35f, 0.9f, Mathf.Clamp01(chosen.priority));
                var target = chosen.player;
                return new LlmCalculatedDecision(
                    AgentDecisionType.TrackPlayer,
                    () => TrackPlayerAction(target),
                    score);
            }

            var hunt = candidates
                .Where(c => c.priority > 0.85f && !_gaveUpHuntIds.Contains(c.player.PlayerId))
                .OrderByDescending(c => c.priority)
                .ThenByDescending(c => SuspicionRank(c.player.PlayerId))
                .FirstOrDefault();

            if (hunt.player == null) return null;

            var huntTarget = hunt.player;
            return new LlmCalculatedDecision(
                AgentDecisionType.TrackPlayer,
                () => HuntPlayerAction(huntTarget),
                0.92f);
        }

        private int SuspicionRank(byte playerId)
        {
            if (SuspectPlayers == null) return 0;
            int index = SuspectPlayers.IndexOf(playerId);
            return index < 0 ? 0 : SuspectPlayers.Count - index;
        }

        private bool TrackPlayerAction(AMGPlayerData target)
        {
            if (target == null || !target.IsAlive || target.Player == null) return true;
            if (Brain.IsTracking) return true;

            var result = Brain.SafeTrack(target.PlayerId);
            if (result == SafeTrackRpcEnums.SUCCESS)
            {
                LogManager.LogInfo($"[Tracker] Started tracking {target.PlayerColour} ({target.PlayerName})");
                return true;
            }

            if (result == SafeTrackRpcEnums.ERROR_TargetNotClosest ||
                result == SafeTrackRpcEnums.ERROR_TargetTooFar)
            {
                MoveTowards(target.Player.GetTruePosition());
                return false;
            }

            return true;
        }

        private bool HuntPlayerAction(AMGPlayerData target)
        {
            if (target == null || !target.IsAlive || target.Player == null) return true;
            if (Brain.IsTracking) return true;

            bool isVisible = (Brain.NearbyPlayersInVision ?? [])
                .Any(p => p != null && p.PlayerId == target.PlayerId);
            if (isVisible)
            {
                _huntTargetId = null;
                _gaveUpHuntIds.Remove(target.PlayerId);
                return TrackPlayerAction(target);
            }

            if (_huntTargetId != target.PlayerId)
            {
                _huntTargetId = target.PlayerId;
                _huntStartedAt = Time.time;
                _nextHuntRepathTime = 0f;
                _lastSeenHuntWaypoint = _lastSeen.TryGetValue(target.PlayerId, out var seen) ? seen.Position.GetClosestNode() : RandomWaypoint();
            }

            if (Time.time - _huntStartedAt >= 15f)
            {
                _gaveUpHuntIds.Add(target.PlayerId);
                _huntTargetId = null;
                LogManager.LogInfo($"[Tracker] Gave up hunting {target.PlayerColour} after 15s without finding them");
                return true;
            }

            if (_lastSeenHuntWaypoint != null && Time.time >= _nextHuntRepathTime)
            {
                var path = Pathfinder.FindPath(Brain.WaypointPosition, _lastSeenHuntWaypoint, out float _);
                if (path != null && path.Any()) Brain.CommandGoToPath(path);
                _nextHuntRepathTime = Time.time + 1.3f;
            }

            return false;
        }

        private void MoveTowards(Vector2 position)
        {
            if (Time.time < _nextHuntRepathTime) return;
            var waypoint = position.GetClosestNode();
            if (waypoint == null) return;
            var path = Pathfinder.FindPath(Brain.WaypointPosition, waypoint, out float _);
            if (path != null && path.Any()) Brain.CommandGoToPath(path);
            _nextHuntRepathTime = Time.time + 0.7f;
        }

        private Waypoint RandomWaypoint()
        {
            var all = WaypointManager.AllWaypoints;
            return all == null || all.Count == 0 ? null : all[UnityEngine.Random.Range(0, all.Count)];
        }

        protected override void ResetTrackPlayerState()
        {
            _huntTargetId = null;
            _nextHuntRepathTime = 0f;
        }
    }
}
