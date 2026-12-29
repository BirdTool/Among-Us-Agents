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
        private float _nextTrackLogTime;
        private Waypoint _lastSeenHuntWaypoint;
        private readonly HashSet<byte> _gaveUpHuntIds = [];

        private readonly List<(string colour, List<string> route)> _routes = [];
        private byte? _routeTargetId;
        private string _routeTargetColour;
        private string _lastRouteRoom;
        private readonly List<(float time, Vector2 position)> _positionSamples = [];
        private byte? _routeApparentId;
        private Vector2? _lastShownPosition;
        private float _lastShownTime;
        private bool _notedLookChange;
        private bool _notedInvisible;
        private bool _notedVentJump;
        private float _invisibleSince = -1f;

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
                    _routeApparentId = target?.Player != null ? ApparentId(target.Player) : targetId;
                    _routeTargetColour = AMGPlayers.GetPlayer(_routeApparentId.Value)?.PlayerColour ?? target?.PlayerColour ?? $"player {targetId}";
                    _lastShownPosition = null;
                    _notedLookChange = false;
                    _notedInvisible = false;
                    _notedVentJump = false;
                    _invisibleSince = -1f;
                    _lastRouteRoom = null;
                    _positionSamples.Clear();
                    _routes.Add((_routeTargetColour, []));
                    Brain.AddObservation($"Started tracking: {_routeTargetColour}", Brain.Vector2Position, true);
                }

                if (target?.Player != null && !Utils.IsMeeting && !Utils.IsExiling)
                {
                    _positionSamples.Add((Time.time, target.Player.GetTruePosition()));
                    float shownTime = Time.time - Brain.TrackingDelay;
                    var shown = _positionSamples.LastOrDefault(sample => sample.time <= shownTime);
                    if (shown.position != default)
                    {
                        CheckTrackerJumps(shown.position);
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

                CheckLookChange(target);
                CheckInvisible(target);

                string stopReason = null;
                var vanilla = Brain.Agent?.Data?.Role?.TryCast<TrackerRole>();
                if (Brain.IsDead) stopReason = "you died";
                if (vanilla != null && !vanilla.isTrackingActive &&
                    Time.time - Brain.TrackingStartedAt < Brain.TrackingDuration - 0.5f &&
                    !Utils.Sabotages.IsCommsSabotaged(ShipStatus.Instance) &&
                    target != null && target.IsAlive && !Utils.IsMeeting)
                    stopReason = "you stopped tracking manually";
                else if (target == null || target.Left) stopReason = "the tracked player left the game";
                else if (target.HasBeenEjected) stopReason = "the tracked player was ejected";
                else if (!target.IsAlive) stopReason = "the tracked player was killed";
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

        private void CheckTrackerJumps(Vector2 shownPosition)
        {
            if (_lastShownPosition.HasValue)
            {
                float dt = Mathf.Max(Time.time - _lastShownTime, 0.001f);
                float jump = Vector2.Distance(_lastShownPosition.Value, shownPosition) - 5f * dt;
                if (jump > 3f && !_notedVentJump)
                {
                    _notedVentJump = true;
                    Brain.AddObservation(
                        $"Your tracker shows {_routeTargetColour} moving impossibly fast from {RoomLabel(_lastShownPosition.Value)} to {RoomLabel(shownPosition)}: he used a vent",
                        shownPosition, true);
                }
                else if (jump > 1.2f && jump <= 3f && Brain.TrackingDelay <= 0f)
                {
                    Brain.AddObservation(
                        $"Your tracker shows {_routeTargetColour} snapping forward in {RoomLabel(shownPosition)}: that snap is what a kill looks like on the map",
                        shownPosition, true);
                }
            }
            _lastShownPosition = shownPosition;
            _lastShownTime = Time.time;
        }

        private void CheckLookChange(AMGPlayerData target)
        {
            if (_notedLookChange || target?.Player == null || !_routeApparentId.HasValue) return;
            bool visible = (Brain.NearbyPlayersInVision ?? []).Any(p => p != null && p.PlayerId == target.PlayerId);
            if (!visible) return;

            byte apparentNow = ApparentId(target.Player);
            if (apparentNow == _routeApparentId.Value) return;

            _notedLookChange = true;
            string nowColour = AMGPlayers.GetPlayer(apparentNow)?.PlayerColour ?? "someone else";
            Brain.AddObservation(
                $"The player you are tracking as {_routeTargetColour} now looks like {nowColour}: a Shapeshifter is involved, but be careful who exactly it is",
                target.Player.GetTruePosition(), true);
        }

        private void CheckInvisible(AMGPlayerData target)
        {
            if (_notedInvisible || target?.Player == null) return;
            Vector2 targetPos = target.Player.GetTruePosition();
            bool near = Vector2.Distance(Brain.Vector2Position, targetPos) < 4f;
            bool invisible = target.Player.Data?.Role is PhantomRole phantom && phantom.isInvisible;
            bool lineOfSight = Utils.CanSeeTheTarget(Brain.Vector2Position, targetPos, 7.5f);

            if (near && lineOfSight && invisible)
            {
                if (_invisibleSince < 0f) _invisibleSince = Time.time;
                if (Time.time - _invisibleSince >= 1f)
                {
                    _notedInvisible = true;
                    Brain.AddObservation(
                        $"Your tracker shows {_routeTargetColour} right here, but you cannot see him: he is invisible, a Phantom",
                        targetPos, true);
                }
            }
            else
            {
                _invisibleSince = -1f;
            }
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
            if (Brain.Agent?.Data?.Role?.TryCast<TrackerRole>()?.cooldownSecondsRemaining > 0f) return null;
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

            var urgentHunt = candidates
                .Where(c => !c.isVisible && c.priority > 0.85f && !_gaveUpHuntIds.Contains(c.player.PlayerId))
                .OrderByDescending(c => c.priority)
                .FirstOrDefault();
            bool visibleBeatsHunt = urgentHunt.player == null ||
                candidates.Any(c => c.isVisible && c.priority >= urgentHunt.priority);

            var visibleCandidates = candidates.Where(c => c.isVisible).ToList();
            if (visibleCandidates.Count > 0 && visibleBeatsHunt)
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
                if (Time.time >= _nextTrackLogTime)
                {
                    _nextTrackLogTime = Time.time + 2f;
                    LogManager.LogInfo($"[Tracker] SafeTrack {result} for {target.PlayerColour}, distance {Vector2.Distance(Brain.Vector2Position, target.Player.GetTruePosition()):F2}, moving closer");
                }
                MoveTowards(target.Player.GetTruePosition());
                return false;
            }

            LogManager.LogWarning($"[Tracker] SafeTrack failed: {result} for {target.PlayerColour}");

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
            if (path != null && path.Any())
            {
                path.Add(new AMG.AI.Navigation.Waypoint { Position = position, Room = waypoint.Room });
                Brain.CommandGoToPath(path);
            }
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
