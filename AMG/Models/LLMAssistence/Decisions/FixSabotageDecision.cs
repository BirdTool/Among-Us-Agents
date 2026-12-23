using System.Collections.Generic;
using System.Linq;
using AMG.AI.Navigation;
using AMG.Interfaces;
using AMG.Utilities;
using UnityEngine;

namespace AMG.Models.LLMAssistence
{
    public partial class LLMDefaultAssistence
    {
        private SabotageStep _targetSabotageStep;
        private Waypoint _targetSabotageWaypoint;
        private float _fixSabotageStartTime = -1f;

        private ISabotage _trackedSabotage;
        private float _sabotageDetectedTime;

        private List<Waypoint> _cachedSabotagePath;
        private Waypoint _cachedSabotagePathTarget;
        private float _cachedSabotagePathExpiresAt;
        private readonly Dictionary<Waypoint, float> _unreachableSabotageWaypoints = [];

        protected virtual bool HandleFixCompletionInAction => false;

        protected virtual float CriticalBaseScore => 0.80f;
        protected virtual float CriticalDriveWeight => 0.14f;
        protected virtual float CriticalUrgencyWeight => 0.22f;
        protected virtual float CriticalMinFloor => 0.85f;

        protected virtual float NonCriticalBaseScore => 0.28f;
        protected virtual float NonCriticalDriveWeight => 0.50f;
        protected virtual float MaxSabotageProximityBonus => 0.14f;
        protected virtual float SabotageCrowdPenaltyPerPlayer => 0.08f;

        private const float CriticalUrgencyStartAtSeconds = 30f;
        private const float CriticalUrgencyFullAtSeconds = 5f;
        private const float FallbackCriticalDuration = 30f;

        private const float OccupiedConsolePenaltyTwoPlayer = 40f;
        private const float OccupiedConsolePenaltySinglePlayer = 20f;
        private const float AvoidedRoomCostCritical = 12f;
        private const float AvoidedRoomCostNonCritical = 18f;
        private const float KeepCurrentTargetBonusDist = 2.5f;
        private const float NearSabotageRange = 1.5f;
        private const float CachedPathLifetime = 1.5f;
        private const float UnreachableRetryCooldown = 1.0f;

        protected virtual LlmCalculatedDecision CalculateFixSabotageDecision()
        {
            var activeSabotage = Utils.CurrentSabotage;
            var ship = ShipStatus.Instance;
            if (activeSabotage == null || ship == null || Brain.IsDead || Brain.IsImpostor)
            {
                ResetFixSabotageState();
                ResetSabotageTracking();
                return null;
            }

            if (!Equals(_trackedSabotage, activeSabotage))
            {
                ResetFixSabotageState();
                ResetSabotageTracking();
                _trackedSabotage = activeSabotage;
                _sabotageDetectedTime = Time.time;
            }

            var steps = activeSabotage.GetSteps();
            if (steps == null) return null;

            bool isCritical = IsCriticalSabotage(ship);
            float fixDrive = Clamp01(FixSabotageDrive);
            float riskAversion = 1f - Clamp01(RiskTolerance);

            Vector2 myPos = Brain.Vector2Position;
            var startNode = Pathfinder.GetClosestNode(myPos);
            if (startNode == null) return null;

            var visiblePlayers = Brain.NearbyPlayersInVision;
            int nearbyCount = 0;
            bool hasThreatNearby = false;
            bool hasTrustNearby = false;

            if (visiblePlayers != null)
            {
                foreach (var player in visiblePlayers)
                {
                    if (player == null || player.Data == null || player.Data.IsDead) continue;
                    if (player.PlayerId == Brain.AgentId) continue;

                    nearbyCount++;
                    byte pid = player.PlayerId;
                    if (AvoidPlayers.Contains(pid) || SuspectPlayers.Contains(pid))
                        hasThreatNearby = true;
                    else if (TrustPlayers.Contains(pid))
                        hasTrustNearby = true;
                }
            }

            var candidates = new List<SabotageCandidate>();

            foreach (var step in steps)
            {
                if (step == null) continue;

                bool isHoldingThisBothSides =
                    step is AMG.AI.Mind.StructuredAgentBrain.Decisions.Sabotages.GenericSabotageStepBothSides &&
                    Equals(step, _targetSabotageStep) &&
                    Utils.IsAnySabotageActive;

                if (step.IsCompleted && !isHoldingThisBothSides) continue;
                if (step.Locations == null || step.Locations.Count == 0) continue;

                foreach (var target in step.Locations)
                {
                    if (target == null) continue;

                    float myDist = Vector2.Distance(myPos, target.Position);
                    bool occupiedByHuman = Utils.Sabotages.IsPlayerOccupyingLocation(target.Position);
                    bool isAvoidedRoom = IsSabotageWaypointInAvoidedRoom(target);

                    float selectionCost = myDist;

                    if (occupiedByHuman)
                    {
                        selectionCost += activeSabotage.StepComplete
                            ? OccupiedConsolePenaltyTwoPlayer
                            : OccupiedConsolePenaltySinglePlayer;
                    }

                    if (isAvoidedRoom)
                    {
                        selectionCost += (isCritical ? AvoidedRoomCostCritical : AvoidedRoomCostNonCritical) * riskAversion;
                    }

                    if (Equals(step, _targetSabotageStep) && Equals(target, _targetSabotageWaypoint))
                        selectionCost -= KeepCurrentTargetBonusDist;

                    candidates.Add(new SabotageCandidate(
                        step,
                        target,
                        myDist,
                        isAvoidedRoom,
                        occupiedByHuman,
                        selectionCost));
                }
            }

            if (candidates.Count == 0) return null;

            SabotageCandidate? chosen = null;
            List<Waypoint> pathToCommand = null;

            foreach (var candidate in candidates.OrderBy(c => c.SelectionCost))
            {
                if (candidate.Distance < NearSabotageRange)
                {
                    chosen = candidate;
                    pathToCommand = null;
                    break;
                }

                if (Equals(candidate.Waypoint, _targetSabotageWaypoint) && Brain.HasPath)
                {
                    chosen = candidate;
                    pathToCommand = null;
                    break;
                }

                if (_cachedSabotagePath != null &&
                    _cachedSabotagePath.Count > 0 &&
                    Equals(candidate.Waypoint, _cachedSabotagePathTarget) &&
                    Time.time < _cachedSabotagePathExpiresAt)
                {
                    chosen = candidate;
                    pathToCommand = _cachedSabotagePath;
                    break;
                }

                if (_unreachableSabotageWaypoints.TryGetValue(candidate.Waypoint, out float retryAt) && Time.time < retryAt)
                    continue;

                var path = Pathfinder.FindPath(startNode, candidate.Waypoint, out _);
                if (path == null || path.Count == 0)
                {
                    _unreachableSabotageWaypoints[candidate.Waypoint] = Time.time + UnreachableRetryCooldown;
                    continue;
                }

                _cachedSabotagePath = path;
                _cachedSabotagePathTarget = candidate.Waypoint;
                _cachedSabotagePathExpiresAt = Time.time + CachedPathLifetime;

                chosen = candidate;
                pathToCommand = path;
                break;
            }

            if (chosen == null) return null;

            var pick = chosen.Value;
            float score = isCritical
                ? ComputeCriticalSabotageScore(ship, fixDrive, nearbyCount)
                : ComputeNonCriticalSabotageScore(fixDrive, riskAversion, pick, nearbyCount, hasThreatNearby, hasTrustNearby);

            return new LlmCalculatedDecision(
                AgentDecisionType.FixSabotage,
                () => FixSabotageAction(pick.Step, pick.Waypoint, pathToCommand, pick.Distance),
                score);
        }

        protected virtual bool FixSabotageAction(SabotageStep step, Waypoint waypoint, List<Waypoint> pathToCommand, float distance)
        {
            bool isHoldingThisBothSides =
                step is AMG.AI.Mind.StructuredAgentBrain.Decisions.Sabotages.GenericSabotageStepBothSides &&
                Equals(step, _targetSabotageStep) &&
                Utils.IsAnySabotageActive;

            if (Utils.CurrentSabotage == null || Brain.IsDead || Brain.IsImpostor || step == null || (step.IsCompleted && !isHoldingThisBothSides))
            {
                ResetFixSabotageState();
                return true;
            }
            
            bool changedTarget = !Equals(_targetSabotageWaypoint, waypoint) || !Equals(_targetSabotageStep, step);

            _targetSabotageStep = step;
            _targetSabotageWaypoint = waypoint;
            Brain.CurrentSabotageStep = step;

            if (distance < NearSabotageRange)
            {
                if (changedTarget)
                {
                    _fixSabotageStartTime = -1f;
                    Brain.CommandGoToPath([waypoint]);
                    ClearCachedSabotagePath();
                }

                if (HandleFixCompletionInAction)
                {
                    if (_fixSabotageStartTime < 0f)
                        _fixSabotageStartTime = Time.time;

                    if (Time.time - _fixSabotageStartTime >= step.TimeToFix)
                    {
                        step.CompleteStep(Brain);
                        ResetFixSabotageState();
                        return true;
                    }
                }

                return false;
            }

            _fixSabotageStartTime = -1f;

            if (pathToCommand != null && pathToCommand.Count > 0 && (changedTarget || !Brain.HasPath))
            {
                Brain.CommandGoToPath(pathToCommand);
                ClearCachedSabotagePath();
            }

            return false;
        }

        protected virtual float ComputeCriticalSabotageScore(ShipStatus ship, float fixDrive, int nearbyCount)
        {
            float urgency = GetCriticalSabotageUrgency(ship);
            float score = CriticalBaseScore
                        + (fixDrive * CriticalDriveWeight)
                        + (urgency * CriticalUrgencyWeight);

            if (nearbyCount == 0)
                score += 0.06f;
            else if (nearbyCount >= 2 && urgency < 0.6f)
                score -= 0.06f;

            if (Brain.AITasks.Count == 0)
                score += 0.06f;

            float floor = CriticalMinFloor + (urgency * 0.15f);
            return Mathf.Max(score, floor);
        }

        protected virtual float ComputeNonCriticalSabotageScore(
            float fixDrive,
            float riskAversion,
            in SabotageCandidate pick,
            int nearbyCount,
            bool hasThreatNearby,
            bool hasTrustNearby)
        {
            float score = NonCriticalBaseScore + (fixDrive * NonCriticalDriveWeight);

            float proximity = 1f - Mathf.InverseLerp(2f, 20f, pick.Distance);
            score += proximity * MaxSabotageProximityBonus;

            if (nearbyCount == 0)
                score += 0.08f;
            else
                score -= Mathf.Min(nearbyCount * SabotageCrowdPenaltyPerPlayer, 0.24f);

            if (Brain.AITasks.Count == 0)
                score += 0.15f;
            else if (Brain.AITasks.Count == 1)
                score += 0.05f;

            if (pick.IsAvoidedRoom)
                score -= 0.22f * riskAversion;

            if (hasThreatNearby)
                score -= 0.20f * riskAversion;

            if (hasTrustNearby)
                score += 0.05f;

            return Clamp01(score);
        }

        protected virtual void ResetFixSabotageState()
        {
            _targetSabotageStep = null;
            _targetSabotageWaypoint = null;
            _fixSabotageStartTime = -1f;
            ClearCachedSabotagePath();
            Brain.CurrentSabotageStep = null;
        }

        protected virtual void ResetSabotageTracking()
        {
            _trackedSabotage = null;
            _sabotageDetectedTime = 0f;
            _unreachableSabotageWaypoints.Clear();
        }

        private void ClearCachedSabotagePath()
        {
            _cachedSabotagePath = null;
            _cachedSabotagePathTarget = null;
            _cachedSabotagePathExpiresAt = 0f;
        }

        protected virtual bool IsCriticalSabotage(ShipStatus ship)
        {
            return Utils.Sabotages.IsReactorSabotaged(ship) || Utils.Sabotages.IsOxygenSabotaged(ship);
        }

        protected virtual float GetCriticalSabotageUrgency(ShipStatus ship)
        {
            float? remaining = GetCriticalRemainingSeconds(ship);
            if (remaining.HasValue)
            {
                return 1f - Clamp01(
                    (remaining.Value - CriticalUrgencyFullAtSeconds) /
                    (CriticalUrgencyStartAtSeconds - CriticalUrgencyFullAtSeconds));
            }

            float elapsed = Time.time - _sabotageDetectedTime;
            return Clamp01(elapsed / FallbackCriticalDuration);
        }

        private static float? GetCriticalRemainingSeconds(ShipStatus ship)
        {
            if (ship == null) return null;

            float remaining = float.MaxValue;

            if (Utils.Sabotages.IsReactorSabotaged(ship))
            {
                float r = ship.Systems[SystemTypes.Reactor].Cast<ReactorSystemType>().Countdown;
                if (r >= 0f && !float.IsNaN(r))
                    remaining = Mathf.Min(remaining, r);
            }

            if (Utils.Sabotages.IsOxygenSabotaged(ship))
            {
                float o = ship.Systems[SystemTypes.LifeSupp].Cast<LifeSuppSystemType>().Countdown;
                if (o >= 0f && !float.IsNaN(o))
                    remaining = Mathf.Min(remaining, o);
            }

            return remaining < float.MaxValue ? remaining : null;
        }

        protected virtual bool IsSabotageWaypointInAvoidedRoom(Waypoint target)
        {
            if (AvoidRooms.Count == 0 || target == null) return false;

            if (AvoidRooms.Contains(target.Room))
                return true;

            return target.Room == SystemTypes.Hallway &&
                   target.ClosestNeighborRoom.HasValue &&
                   AvoidRooms.Contains(target.ClosestNeighborRoom.Value);
        }

        protected readonly struct SabotageCandidate(
            SabotageStep step,
            Waypoint waypoint,
            float distance,
            bool isAvoidedRoom,
            bool occupiedByHuman,
            float selectionCost)
        {
            public readonly SabotageStep Step = step;
            public readonly Waypoint Waypoint = waypoint;
            public readonly float Distance = distance;
            public readonly bool IsAvoidedRoom = isAvoidedRoom;
            public readonly bool OccupiedByHuman = occupiedByHuman;
            public readonly float SelectionCost = selectionCost;
        }
    }
}