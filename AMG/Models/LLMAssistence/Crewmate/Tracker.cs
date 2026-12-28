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
