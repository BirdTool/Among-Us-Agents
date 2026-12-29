using System;
using AMG.Enums.SafeRpcEnums;
using AMG.Utilities;
using AmongUs.GameOptions;
using UnityEngine;

namespace AMG.AI.Control.AgentController
{
    public partial class AgentController
    {
        public byte? TrackingTargetId { get; private set; }
        public float TrackingStartedAt { get; private set; }
        public float TrackingCooldownUntil { get; private set; }

        private TrackerRole TrackerRoleOrNull =>
            CurrentRole == RoleTypes.Tracker ? Agent.Data.Role.Cast<TrackerRole>() : null;

        private static float TrackerOption(FloatOptionNames option, float fallback)
        {
            var options = GameOptionsManager.Instance?.CurrentGameOptions;
            return options?.GetFloat(option) ?? fallback;
        }

        public bool IsTracking => TrackingTargetId.HasValue;

        public SafeTrackRpcEnums SafeTrackNotExecute(byte targetId)
        {
            if (IsDead) return SafeTrackRpcEnums.ERROR_AgentIsDead;
            if (!Utils.IsShip || Utils.IsMeeting) return SafeTrackRpcEnums.ERROR_NotInGame;
            if (CurrentRole != RoleTypes.Tracker) return SafeTrackRpcEnums.ERROR_AgentNotTracker;
            if (targetId == AgentId) return SafeTrackRpcEnums.ERROR_CantTrackYourself;
            if (IsTracking) return SafeTrackRpcEnums.ERROR_AlreadyTracking;
            if (Time.time < TrackingCooldownUntil) return SafeTrackRpcEnums.ERROR_InCooldown;
            if (TrackerRoleOrNull?.cooldownSecondsRemaining > 0f) return SafeTrackRpcEnums.ERROR_InCooldown;
            if (Utils.Sabotages.IsCommsSabotaged(ShipStatus.Instance)) return SafeTrackRpcEnums.ERROR_CommsSabotaged;

            var target = Utils.Players.GetPlayerByPlayerId(targetId);
            if (target == null) return SafeTrackRpcEnums.ERROR_TargetDoesNotExist;
            if (target.Data?.IsDead == true) return SafeTrackRpcEnums.ERROR_TargetIsDead;

            var tracker = TrackerRoleOrNull;
            if (tracker == null) return SafeTrackRpcEnums.ERROR_AgentNotTracker;

            float distance = Vector2.Distance(Agent.GetTruePosition(), target.GetTruePosition());
            if (distance > 1.5f)
            {
                var closest = tracker.FindClosestTarget();
                if (closest == null) return SafeTrackRpcEnums.ERROR_TargetTooFar;
                if (closest.PlayerId != targetId) return SafeTrackRpcEnums.ERROR_TargetNotClosest;
            }

            return SafeTrackRpcEnums.SUCCESS;
        }

        public SafeTrackRpcEnums SafeTrack(byte targetId)
        {
            var result = SafeTrackNotExecute(targetId);
            if (result != SafeTrackRpcEnums.SUCCESS) return result;

            try
            {
                var target = Utils.Players.GetPlayerByPlayerId(targetId);
                if (target != null) TrackerRoleOrNull.SetPlayerTarget(target);
                TrackerRoleOrNull.UseAbility();
            }
            catch (Exception ex)
            {
                LogManager.LogError($"[Tracker] UseAbility failed (targetId={targetId}): {ex}");
                return SafeTrackRpcEnums.FAILED_UnknownError;
            }

            if (TrackerRoleOrNull?.isTrackingActive != true)
            {
                LogManager.LogError($"[Tracker] UseAbility did not start tracking (targetId={targetId})");
                return SafeTrackRpcEnums.FAILED_UnknownError;
            }

            TrackingTargetId = targetId;
            TrackingStartedAt = Time.time;
            return SafeTrackRpcEnums.SUCCESS;
        }

        public SafeTrackRpcEnums SafeUntrackNotExecute()
        {
            if (CurrentRole != RoleTypes.Tracker) return SafeTrackRpcEnums.ERROR_AgentNotTracker;
            if (!IsTracking) return SafeTrackRpcEnums.ERROR_NotTracking;
            return SafeTrackRpcEnums.SUCCESS;
        }

        public SafeTrackRpcEnums SafeUntrack()
        {
            var result = SafeUntrackNotExecute();
            if (result != SafeTrackRpcEnums.SUCCESS) return result;

            try
            {
                TrackerRoleOrNull.UseAbility();
            }
            catch (Exception ex)
            {
                LogManager.LogError($"[Tracker] UseAbility (untrack) failed: {ex}");
                return SafeTrackRpcEnums.FAILED_UnknownError;
            }

            ClearTrackingMirror(startCooldown: true);
            return SafeTrackRpcEnums.SUCCESS;
        }

        public void ClearTrackingMirror(bool startCooldown)
        {
            TrackingTargetId = null;
            if (startCooldown)
                TrackingCooldownUntil = Time.time + TrackerOption(FloatOptionNames.TrackerCooldown, 15f);
        }

        public float TrackingDuration => TrackerOption(FloatOptionNames.TrackerDuration, 30f);
        public float TrackingDelay => TrackerOption(FloatOptionNames.TrackerDelay, 1f);
    }
}
