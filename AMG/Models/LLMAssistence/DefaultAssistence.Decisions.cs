using System;
using System.Collections.Generic;
using System.Linq;
using AMG.Models.LLMAssistence.DecisionsHelper;
using AMG.Utilities;
using AMG.Utilities.MapUtils.TasksUtils;
using UnityEngine;

namespace AMG.Models.LLMAssistence
{
    public enum AgentDecisionType
    {
        None,
        DoTask,
        AvoidPlayer,
        AvoidRoom,
        FollowPlayer,
        PatrolRooms,
        Observe
    }

    public partial class LLMDefaultAssistence
    {
        public float IntervalTime = 0.3f;
        public float CurrentDecisionMinimumTime = 3f;
        public float CurrentDecisionWeigh = 0.25f;

        private DefaultDecisionsHelper _decisionsHelper;
        public DefaultDecisionsHelper DecisionsHelper =>
            _decisionsHelper ??= Brain.IsImpostor ? new ImpostorDecisionsHelper() : new CrewmateDecisionsHelper();

        private AgentDecisionType _currentDecisionType = AgentDecisionType.None;
        private float _lastDecisionChangeTime = -999f;

        public ArtificialTask CurrentTargetTask { get; private set; }
        public AMGPlayerData CurrentAvoidPlayer { get; private set; }
        public SystemTypes? CurrentAvoidRoom { get; private set; }
        public AMGPlayerData CurrentFollowPlayer { get; private set; }
        public SystemTypes? CurrentPatrolRoom { get; private set; }

        private float _patrolRoomSelectedTime = -999f;

        public LlmCalculatedDecision CalculateDecision()
        {
            var candidates = new List<(AgentDecisionType type, LlmCalculatedDecision decision)>();

            var taskDecision = CalculateDoTaskDecision();
            if (taskDecision != null)
                candidates.Add((AgentDecisionType.DoTask, taskDecision));

            var avoidPlayerDecision = CalculateAvoidPlayerDecision();
            if (avoidPlayerDecision != null)
                candidates.Add((AgentDecisionType.AvoidPlayer, avoidPlayerDecision));

            var avoidRoomDecision = CalculateAvoidRoomDecision();
            if (avoidRoomDecision != null)
                candidates.Add((AgentDecisionType.AvoidRoom, avoidRoomDecision));

            var followPlayerDecision = CalculateFollowPlayerDecision();
            if (followPlayerDecision != null)
                candidates.Add((AgentDecisionType.FollowPlayer, followPlayerDecision));

            var patrolRoomsDecision = CalculatePatrolRoomsDecision();
            if (patrolRoomsDecision != null)
                candidates.Add((AgentDecisionType.PatrolRooms, patrolRoomsDecision));

            var observeDecision = CalculateObserveDecision();
            if (observeDecision != null)
                candidates.Add((AgentDecisionType.Observe, observeDecision));

            if (candidates.Count == 0)
                return null;

            var (type, decision) = candidates.OrderByDescending(c => c.decision.Score).First();

            if (type != _currentDecisionType)
            {
                _currentDecisionType = type;
                _lastDecisionChangeTime = Time.time;
            }

            return decision;
        }

        private LlmCalculatedDecision CalculateDoTaskDecision()
        {
            var uncompletedTasks = Brain.ArtificialTasks?.Where(t => !t.IsCompleted).ToList();
            if (uncompletedTasks == null || uncompletedTasks.Count == 0)
            {
                CurrentTargetTask = null;
                return null;
            }

            float baseFocus = Brain.IsImpostor ? FakeTaskFocus : TaskFocus;
            if (baseFocus <= 0.01f)
                return null;

            Vector2 pos = Brain.Vector2Position;
            var currentRoom = Brain.WaypointPosition.Room;

            ArtificialTask bestTask = null;
            float bestTaskScore = float.MinValue;

            foreach (var task in uncompletedTasks)
            {
                float score = EvaluateSingleTask(task, pos, currentRoom, baseFocus);
                if (score > bestTaskScore)
                {
                    bestTaskScore = score;
                    bestTask = task;
                }
            }

            if (bestTask == null)
                return null;

            bestTaskScore += DecisionsHelper.CalculateDoTaskDecision(Brain, this);

            if (_currentDecisionType == AgentDecisionType.DoTask)
            {
                bestTaskScore += CurrentDecisionWeigh;

                if (Time.time - _lastDecisionChangeTime < CurrentDecisionMinimumTime && CurrentTargetTask == bestTask)
                {
                    bestTaskScore += CurrentDecisionWeigh * 0.5f;
                }
            }

            CurrentTargetTask = bestTask;

            float finalScore = Mathf.Clamp(bestTaskScore, 0f, 1f);
            return new LlmCalculatedDecision(() => true, finalScore);
        }

        private float EvaluateSingleTask(ArtificialTask task, Vector2 pos, SystemTypes currentRoom, float baseFocus)
        {
            var taskPos = task.GetCurrentStepTaskPosition();
            var taskRoom = taskPos.Position.GetClosestNode().Room;
            float dist = Vector2.Distance(pos, taskPos.Position);

            float score = Mathf.Lerp(-0.2f, 0.4f, baseFocus);

            if (AvoidRooms != null && AvoidRooms.Contains(taskRoom))
            {
                score -= Mathf.Lerp(0.6f, 0.25f, RiskTolerance);
            }

            if (TaskRoomPriority != null)
            {
                var (room, priority) = TaskRoomPriority.FirstOrDefault(r => r.room == taskRoom);
                if (room == taskRoom && priority > 0f)
                {
                    score += priority * 0.35f;
                }
            }

            bool isSameRoom = taskRoom == currentRoom;
            bool canSee = Utils.CanSeeTheTarget(pos, taskPos.Position, 5.4f);

            if (isSameRoom || canSee)
                score += 0.25f;

            if (dist <= 3.2f)
                score += 0.3f;
            else
                score -= Mathf.Clamp((dist - 3.2f) * 0.015f, 0f, 0.25f);

            if (CurrentTargetTask == task)
                score += 0.15f;

            return score;
        }

        private LlmCalculatedDecision CalculateAvoidPlayerDecision()
        {
            var visiblePlayers = Brain.NearbyPlayersInVision;
            if (visiblePlayers == null || visiblePlayers.Count == 0)
            {
                CurrentAvoidPlayer = null;
                return null;
            }

            Vector2 myPos = Brain.Vector2Position;
            AMGPlayerData worstThreat = null;
            float highestThreatScore = 0f;

            foreach (var visible in visiblePlayers)
            {
                if (visible == null)
                    continue;

                byte id = visible.PlayerId;
                var playerData = AMGPlayers.GetPlayer(id);
                if (playerData == null || !playerData.IsAlive)
                    continue;

                var playerControl = playerData.Player;
                if (playerControl == null)
                    continue;

                bool isExplicitAvoid = AvoidPlayers != null && AvoidPlayers.Contains(id);
                bool isSuspect = SuspectPlayers != null && SuspectPlayers.Contains(id);

                if (!isExplicitAvoid && !(isSuspect && RiskTolerance < 0.45f))
                    continue;

                float dist = Vector2.Distance(myPos, playerControl.GetTruePosition());

                float score = isExplicitAvoid ? 0.55f : 0.30f;

                float proximityFactor = Mathf.Clamp01(1f - (dist / 6.5f));
                score += proximityFactor * 0.35f;

                score += (1f - RiskTolerance) * 0.20f;

                if (score > highestThreatScore)
                {
                    highestThreatScore = score;
                    worstThreat = playerData;
                }
            }

            if (worstThreat == null)
            {
                CurrentAvoidPlayer = null;
                return null;
            }

            highestThreatScore += DecisionsHelper.CalculateAvoidPlayerDecision(Brain, this, worstThreat);

            if (_currentDecisionType == AgentDecisionType.AvoidPlayer)
            {
                highestThreatScore += CurrentDecisionWeigh * 0.8f;

                if (Time.time - _lastDecisionChangeTime < CurrentDecisionMinimumTime &&
                    CurrentAvoidPlayer?.PlayerId == worstThreat.PlayerId)
                {
                    highestThreatScore += CurrentDecisionWeigh * 0.5f;
                }
            }

            CurrentAvoidPlayer = worstThreat;

            float finalScore = Mathf.Clamp(highestThreatScore, 0f, 1f);
            return new LlmCalculatedDecision(() => true, finalScore);
        }

        private LlmCalculatedDecision CalculateAvoidRoomDecision()
        {
            if (AvoidRooms == null || AvoidRooms.Count == 0)
            {
                CurrentAvoidRoom = null;
                return null;
            }

            var currentRoom = Brain.WaypointPosition.Room;
            if (!AvoidRooms.Contains(currentRoom))
            {
                CurrentAvoidRoom = null;
                return null;
            }

            float score = Mathf.Lerp(0.90f, 0.65f, RiskTolerance);

            score += DecisionsHelper.CalculateAvoidRoomDecision(Brain, this, currentRoom);

            if (_currentDecisionType == AgentDecisionType.AvoidRoom)
            {
                score += CurrentDecisionWeigh;
            }

            CurrentAvoidRoom = currentRoom;

            float finalScore = Mathf.Clamp(score, 0f, 1f);
            return new LlmCalculatedDecision(() => true, finalScore);
        }

        private LlmCalculatedDecision CalculateFollowPlayerDecision()
        {
            var alivePlayers = AMGPlayers.AlivePlayers;
            if (alivePlayers == null || alivePlayers.Count == 0)
            {
                CurrentFollowPlayer = null;
                return null;
            }

            Vector2 myPos = Brain.Vector2Position;
            var visiblePlayers = Brain.NearbyPlayersInVision;

            AMGPlayerData bestTarget = null;
            float bestScore = float.MinValue;

            var candidates = new Dictionary<byte, float>();

            if (FollowPlayers != null)
            {
                foreach (var (playerId, priority) in FollowPlayers)
                {
                    if (priority > 0.01f)
                        candidates[playerId] = priority;
                }
            }

            if (!Brain.IsImpostor && RiskTolerance < 0.45f && TrustPlayers != null)
            {
                float trustFollowPriority = (0.45f - RiskTolerance) * 1.1f;
                foreach (byte trustedId in TrustPlayers)
                {
                    if (!candidates.ContainsKey(trustedId))
                        candidates[trustedId] = trustFollowPriority;
                }
            }

            if (Brain.IsImpostor && StickWithPartner > 0.05f)
            {
                foreach (var partner in AMGPlayers.Impostors)
                {
                    if (partner != null && partner.IsAlive && partner.PlayerId != Brain.AgentId)
                    {
                        if (!candidates.TryGetValue(partner.PlayerId, out float existing) || StickWithPartner > existing)
                            candidates[partner.PlayerId] = StickWithPartner;
                    }
                }
            }

            if (candidates.Count == 0)
            {
                CurrentFollowPlayer = null;
                return null;
            }

            foreach (var (targetId, priority) in candidates)
            {
                if (AvoidPlayers != null && AvoidPlayers.Contains(targetId))
                    continue;

                var targetData = AMGPlayers.GetPlayer(targetId);
                if (targetData == null || !targetData.IsAlive)
                    continue;

                var targetControl = targetData.Player;
                if (targetControl == null)
                    continue;

                Vector2 targetPos = targetControl.GetTruePosition();
                var targetRoom = targetPos.GetClosestNode().Room;
                float dist = Vector2.Distance(myPos, targetPos);
                bool isVisible = visiblePlayers != null && visiblePlayers.Any(p => p != null && p.PlayerId == targetId);

                float score = Mathf.Lerp(0.15f, 0.65f, Mathf.Clamp01(priority));

                if (AvoidRooms != null && AvoidRooms.Contains(targetRoom))
                {
                    score -= Mathf.Lerp(0.55f, 0.2f, RiskTolerance);
                }

                if (isVisible)
                {
                    if (dist <= 2.2f)
                        score -= 0.1f;
                    else
                        score += 0.15f;
                }
                else
                {
                    score -= Mathf.Clamp(dist * 0.008f, 0f, 0.18f);
                }

                if (CurrentFollowPlayer?.PlayerId == targetData.PlayerId)
                    score += 0.12f;

                if (score > bestScore)
                {
                    bestScore = score;
                    bestTarget = targetData;
                }
            }

            if (bestTarget == null)
            {
                CurrentFollowPlayer = null;
                return null;
            }

            bestScore += DecisionsHelper.CalculateFollowPlayerDecision(Brain, this, bestTarget);

            if (_currentDecisionType == AgentDecisionType.FollowPlayer)
            {
                bestScore += CurrentDecisionWeigh;

                if (Time.time - _lastDecisionChangeTime < CurrentDecisionMinimumTime &&
                    CurrentFollowPlayer?.PlayerId == bestTarget.PlayerId)
                {
                    bestScore += CurrentDecisionWeigh * 0.5f;
                }
            }

            CurrentFollowPlayer = bestTarget;

            float finalScore = Mathf.Clamp(bestScore, 0f, 1f);
            return new LlmCalculatedDecision(() => true, finalScore);
        }

        private LlmCalculatedDecision CalculatePatrolRoomsDecision()
        {
            bool hasExplicitPatrol = PatrolRooms != null && PatrolRooms.Count > 0;
            if (!hasExplicitPatrol && ExploreFocus <= 0.1f)
            {
                CurrentPatrolRoom = null;
                return null;
            }

            var currentRoom = Brain.WaypointPosition.Room;
            Vector2 myPos = Brain.Vector2Position;

            List<SystemTypes> validRooms;
            if (hasExplicitPatrol)
            {
                validRooms = [.. PatrolRooms
                    .Where(r => r != SystemTypes.Hallway && (AvoidRooms == null || !AvoidRooms.Contains(r)))
                    .Distinct()];
            }
            else
            {
                validRooms = [];
                if (ShipStatus.Instance != null)
                {
                    foreach (var room in ShipStatus.Instance.FastRooms.Keys)
                    {
                        if (room != SystemTypes.Hallway && (AvoidRooms == null || !AvoidRooms.Contains(room)) && !validRooms.Contains(room))
                            validRooms.Add(room);
                    }
                }
            }

            if (validRooms.Count == 0)
            {
                CurrentPatrolRoom = null;
                return null;
            }

            bool shouldRotateFromCurrent = CurrentPatrolRoom.HasValue
                && CurrentPatrolRoom.Value == currentRoom
                && (Time.time - _patrolRoomSelectedTime > 4.0f)
                && validRooms.Count > 1;

            SystemTypes? bestRoom = null;
            float bestScore = float.MinValue;

            foreach (var room in validRooms)
            {
                if (shouldRotateFromCurrent && room == currentRoom)
                    continue;

                float score = hasExplicitPatrol
                    ? Mathf.Lerp(0.35f, 0.65f, ExploreFocus)
                    : Mathf.Lerp(0.15f, 0.45f, ExploreFocus);

                if (TryGetRoomPosition(room, out Vector2 roomPos))
                {
                    float dist = Vector2.Distance(myPos, roomPos);
                    score -= Mathf.Clamp(dist * 0.006f, 0f, 0.18f);
                }

                if (CurrentPatrolRoom == room && room != currentRoom)
                {
                    score += 0.18f;
                }

                if (score > bestScore)
                {
                    bestScore = score;
                    bestRoom = room;
                }
            }

            if (!bestRoom.HasValue)
            {
                CurrentPatrolRoom = null;
                return null;
            }

            if (CurrentPatrolRoom != bestRoom)
            {
                CurrentPatrolRoom = bestRoom;
                _patrolRoomSelectedTime = Time.time;
            }

            bestScore += DecisionsHelper.CalculatePatrolRoomsDecision(Brain, this, bestRoom.Value);

            if (_currentDecisionType == AgentDecisionType.PatrolRooms)
            {
                bestScore += CurrentDecisionWeigh * 0.85f;
            }

            float finalScore = Mathf.Clamp(bestScore, 0f, 1f);
            return new LlmCalculatedDecision(() => true, finalScore);
        }

        private static bool TryGetRoomPosition(SystemTypes room, out Vector2 position)
        {
            position = Vector2.zero;
            if (ShipStatus.Instance == null || !ShipStatus.Instance.FastRooms.TryGetValue(room, out var plainRoom) || plainRoom == null)
                return false;

            position = plainRoom.roomArea != null
                ? (Vector2)plainRoom.roomArea.bounds.center
                : (Vector2)plainRoom.transform.position;
            return true;
        }
    }

    public class LlmCalculatedDecision(Func<bool> decision, float score)
    {
        public Func<bool> Decision { get; } = decision;
        public float Score { get; } = score;
    }
}