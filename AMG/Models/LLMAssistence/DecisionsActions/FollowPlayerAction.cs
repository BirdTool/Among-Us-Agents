using System.Collections.Generic;
using System.Linq;
using AMG.AI.Navigation;
using AMG.Utilities;
using UnityEngine;

namespace AMG.Models.LLMAssistence
{
    public partial class LLMDefaultAssistence
    {
        protected const float FOLLOW_STOP_DISTANCE = 2.0f;
        protected const float FOLLOW_RESUME_DISTANCE = 2.8f;
        protected const float FOLLOW_REPATH_INTERVAL = 0.7f;
        protected const float SEARCH_REPATH_INTERVAL = 1.3f;
        protected const float FOLLOW_COOLDOWN_MIN = 8f;
        protected const float FOLLOW_COOLDOWN_MAX = 14f;

        protected byte? _followingPlayerId = null;
        protected float _followStartedAt = 0f;
        protected float? _lostTargetSince = null;
        protected float _nextFollowRepathTime = 0f;
        protected Waypoint _lastKnownFollowWaypoint = null;

        protected readonly Dictionary<byte, float> _followTargetCooldowns = [];

        protected void ResetFollowPlayerState()
        {
            _followingPlayerId = null;
            _followStartedAt = 0f;
            _lostTargetSince = null;
            _nextFollowRepathTime = 0f;
            _lastKnownFollowWaypoint = null;
        }

        protected void SetFollowCooldown(byte playerId)
        {
            _followTargetCooldowns[playerId] = Time.time + UnityEngine.Random.Range(FOLLOW_COOLDOWN_MIN, FOLLOW_COOLDOWN_MAX);
        }

        protected virtual bool FollowPlayerAction(AMGPlayerData playerData, float priority)
        {
            if (playerData == null || !playerData.IsAlive || playerData.Player == null)
            {
                ResetFollowPlayerState();
                return true;
            }

            byte targetId = playerData.PlayerId;

            if (_followingPlayerId != targetId)
            {
                ResetFollowPlayerState();
                _followingPlayerId = targetId;
                _followStartedAt = Time.time;
            }

            if (_followTargetCooldowns.TryGetValue(targetId, out float cooldownUntil) && Time.time < cooldownUntil)
            {
                ResetFollowPlayerState();
                return true;
            }

            float clampedPriority = Mathf.Clamp01(priority);

            float maxFollowDuration = Mathf.Lerp(18f, 42f, clampedPriority);
            if (Time.time - _followStartedAt > maxFollowDuration)
            {
                SetFollowCooldown(targetId);
                ResetFollowPlayerState();
                return true;
            }

            Vector2 myPos = Brain.Vector2Position;
            Vector2 targetPos = playerData.Vector2PosNotNull;
            float dist = Vector2.Distance(myPos, targetPos);

            bool inVisionList = Brain.NearbyPlayersInVision != null &&
                                Brain.NearbyPlayersInVision.Any(p => p != null && p.PlayerId == targetId);
            bool canSee = inVisionList || Utils.CanSeeTheTarget(myPos, targetPos, 7.5f);

            Waypoint targetWaypoint = targetPos.GetClosestNode();

            if (canSee)
            {
                _lostTargetSince = null;
                if (targetWaypoint != null)
                    _lastKnownFollowWaypoint = targetWaypoint;

                bool targetInAvoidedRoom = targetWaypoint != null
                    && AvoidRooms != null
                    && AvoidRooms.Contains(targetWaypoint.Room)
                    && RiskTolerance < 0.55f;

                if (targetInAvoidedRoom && (AvoidRooms == null || !AvoidRooms.Contains(Brain.WaypointPosition.Room)))
                {
                    if (Brain.HasPath)
                        Brain.CommandGoToPath([Brain.WaypointPosition]);

                    return false;
                }

                if (dist <= FOLLOW_STOP_DISTANCE)
                {
                    if (Brain.HasPath)
                        Brain.CommandGoToPath([Brain.WaypointPosition]);

                    return false;
                }

                if (dist <= FOLLOW_RESUME_DISTANCE && !Brain.HasPath)
                {
                    return false;
                }

                if (targetWaypoint == null)
                    return false;

                if (!Brain.HasPath || Time.time >= _nextFollowRepathTime)
                {
                    var currentDest = Brain.CurrentPath?.LastOrDefault();
                    bool alreadyHeadingNearTarget = Brain.HasPath
                        && currentDest != null
                        && Utils.IsCloseToLocation(currentDest, targetWaypoint, 1.8f);

                    if (!alreadyHeadingNearTarget)
                    {
                        var path = Pathfinder.FindPath(Brain.WaypointPosition, targetWaypoint, out float _);
                        if (path == null || !path.Any())
                        {
                            ResetFollowPlayerState();
                            return true;
                        }

                        Brain.CommandGoToPath(path);
                    }

                    _nextFollowRepathTime = Time.time + FOLLOW_REPATH_INTERVAL;
                }

                return false;
            }

            _lostTargetSince ??= Time.time;
            float maxLostTime = Mathf.Lerp(7f, 14f, clampedPriority);

            if (Time.time - _lostTargetSince.Value > maxLostTime || _lastKnownFollowWaypoint == null)
            {
                SetFollowCooldown(targetId);
                ResetFollowPlayerState();
                return true;
            }

            if (Utils.IsCloseToLocation(Brain.WaypointPosition, _lastKnownFollowWaypoint, 1.5f))
            {
                if (Time.time - _lostTargetSince.Value > 2f)
                {
                    SetFollowCooldown(targetId);
                    ResetFollowPlayerState();
                    return true;
                }

                return false;
            }

            if (!Brain.HasPath || Time.time >= _nextFollowRepathTime)
            {
                var searchPath = Pathfinder.FindPath(Brain.WaypointPosition, _lastKnownFollowWaypoint, out float _);
                if (searchPath == null || !searchPath.Any())
                {
                    SetFollowCooldown(targetId);
                    ResetFollowPlayerState();
                    return true;
                }

                Brain.CommandGoToPath(searchPath);
                _nextFollowRepathTime = Time.time + SEARCH_REPATH_INTERVAL;
            }

            return false;
        }
    }
}