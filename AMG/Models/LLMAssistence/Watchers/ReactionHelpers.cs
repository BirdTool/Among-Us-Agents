using System.Linq;
using AMG.AI.Navigation;
using AMG.Enums.SafeRpcEnums;
using AMG.Utilities;
using UnityEngine;

namespace AMG.Models.LLMAssistence
{
    public partial class LLMDefaultAssistence
    {
        protected const float APPROACH_BODY_DISTANCE = 2.6f; // report range is 3.4
        protected const float FOLLOW_LOST_SECONDS = 3f;

        protected class MoveState
        {
            public float NextRepath;
        }

        protected class FollowState
        {
            public PlayerControl Control;
            public Vector2? LastPos;
            public float? LostSince;
            public float Started = Time.time;
            public float Until;
        }

        protected void StopMoving()
        {
            if (Brain.HasPath) Brain.ResetPath();
        }

        protected void GoTowards(Vector2 target, float stopDistance, MoveState mv)
        {
            if (Vector2.Distance(Brain.Vector2Position, target) <= stopDistance)
            {
                StopMoving();
                return;
            }
            if (Brain.HasPath && Time.time < mv.NextRepath) return;
            mv.NextRepath = Time.time + FOLLOW_REPATH_INTERVAL;

            var path = Pathfinder.FindPath(Brain.WaypointPosition, target.GetClosestNode(), out _);
            if (path != null && path.Count > 0) Brain.CommandGoToPath(path);
        }

        protected void WalkAwayFrom(Vector2 position)
        {
            var candidates = WaypointManager.AllWaypoints
                .Where(w => w != null && Vector2.Distance(w.Position, position) > 10f &&
                            (AvoidRooms == null || !AvoidRooms.Contains(w.Room)))
                .ToList();

            for (int i = 0; i < 5 && candidates.Count > 0; i++)
            {
                var target = candidates.GetRandomItemSecureOrDefault();
                candidates.Remove(target);
                var path = Pathfinder.FindPath(Brain.WaypointPosition, target, out _);
                if (path == null || path.Count == 0) continue;
                Brain.CommandGoToPath(path);
                return;
            }
        }

        protected bool ReportBodyStep(RoundDeadBody body, MoveState mv, float deadline)
        {
            if (Time.time >= deadline) return true;

            if (Vector2.Distance(Brain.Vector2Position, body.Position) <= APPROACH_BODY_DISTANCE)
            {
                StopMoving();
                var result = Brain.SafeReportBody(body);
                if (result == ReportDeadBodyRpcEnums.SUCCESS)
                {
                    body.ReportedByPlayerId ??= Brain.AgentId; // the ReportDeadBody patch also sets it
                    Brain.AddObservation($"You reported the dead body of {LookOf(body.PlayerId)}", body.Position, true);
                }
                if (result != ReportDeadBodyRpcEnums.ERROR_BodyTooFar)
                {
                    if (result != ReportDeadBodyRpcEnums.SUCCESS)
                        LogManager.LogWarning($"[LLM-Assistence] SafeReportBody({LookOf(body.PlayerId)}) -> {result}");
                    return true;
                }
                GoTowards(body.Position, 1.2f, mv);
                return false;
            }

            GoTowards(body.Position, APPROACH_BODY_DISTANCE * 0.8f, mv);
            return false;
        }

        protected bool FollowStep(FollowState f, MoveState mv)
        {
            var control = f.Control;
            if (control == null || control.Data == null || control.Data.IsDead) return true;
            if (Time.time >= f.Until) return true;
            if (SawTransform(control, f.Started)) return true;
            if (VentsSeen.Any(v => v.Control != null && v.Control.PlayerId == control.PlayerId && v.Time >= f.Started)) return true;

            bool onScreen = (Brain.NearbyPlayersInVision ?? []).Any(p => p != null && p.PlayerId == control.PlayerId);
            if (onScreen)
            {
                f.LostSince = null;
                f.LastPos = control.GetTruePosition();
                GoTowards(f.LastPos.Value, FOLLOW_STOP_DISTANCE, mv);
                return false;
            }

            f.LostSince ??= Time.time;
            if (Time.time - f.LostSince.Value > FOLLOW_LOST_SECONDS || !f.LastPos.HasValue) return true;
            GoTowards(f.LastPos.Value, 0.8f, mv); // where he was last seen
            return false;
        }
    }
}
