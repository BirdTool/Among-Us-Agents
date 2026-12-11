using System;
using System.Linq;
using AMG.AI.Navigation;
using AMG.Utilities;
using AMG.Utilities.MapUtils.TasksUtils;
using UnityEngine;

namespace AMG.Models.LLMAssistence
{
    public partial class LLMDefaultAssistence
    {
        protected const float DISTANCE_CLOSE_TO_TASK = 0.5f;
        protected const float PATH_INTERVAL_CHECK = 2f;

        // ---- Anti back-and-forth near the task ----
        protected const float TASK_APPROACH_ZONE = 4f;     // only watches the last few meters
        protected const float TASK_DIRECTION_EPSILON = 0.15f; // ignores jitter smaller than this
        protected const int TASK_MAX_REVERSALS = 2;        // closer, farther, closer, farther... -> stop
        protected const float TASK_MAX_TIME_IN_ZONE = 4f;  // in range for this long without starting -> stop

        protected float _nextPathCheck = 0f;
        protected Func<bool> _taskFunction;
        protected ArtificialTask _activeTask;

        private ArtificialTask _approachTask;
        private float _approachLastDist = float.MaxValue;
        private int _approachDirection;  // -1 getting closer, +1 getting farther, 0 unknown
        private int _approachReversals;
        private float? _approachInRangeSince;

        protected void ResetTaskActionState()
        {
            _taskFunction = null;
            _activeTask = null;
            _nextPathCheck = 0f;
            Brain.CancelCurrentTask();
        }

        private void ResetTaskApproach(ArtificialTask task)
        {
            _approachTask = task;
            _approachLastDist = float.MaxValue;
            _approachDirection = 0;
            _approachReversals = 0;
            _approachInRangeSince = null;
        }

        protected float DistanceToTask(ArtificialTask task)
        {
            Vector2 pos = Brain.Vector2Position;
            if (task.IsImpostorTask)
            {
                var step = task.GetCurrentStepTaskPosition();
                return step == null ? float.MaxValue : Vector2.Distance(pos, step.Position);
            }

            float best = float.MaxValue;
            foreach (var loc in task.GetSafeTaskLocations())
                best = Mathf.Min(best, Vector2.Distance(pos, loc));
            return best;
        }

        protected virtual bool IsStuckApproachingTask(ArtificialTask task)
        {
            if (_approachTask != task) ResetTaskApproach(task);

            float dist = DistanceToTask(task);
            if (dist > TASK_APPROACH_ZONE)
            {
                ResetTaskApproach(task);
                return false;
            }

            if (_approachLastDist != float.MaxValue && Mathf.Abs(dist - _approachLastDist) >= TASK_DIRECTION_EPSILON)
            {
                int direction = dist < _approachLastDist ? -1 : 1;
                if (_approachDirection != 0 && direction != _approachDirection) _approachReversals++;
                _approachDirection = direction;
                _approachLastDist = dist;
            }
            else if (_approachLastDist == float.MaxValue)
            {
                _approachLastDist = dist;
            }

            if (Brain.IsInTaskRange(task)) _approachInRangeSince ??= Time.time;
            else _approachInRangeSince = null;

            bool loitering = _approachInRangeSince.HasValue && Time.time - _approachInRangeSince.Value >= TASK_MAX_TIME_IN_ZONE;
            return _approachReversals >= TASK_MAX_REVERSALS || loitering;
        }

        private bool StartTaskHere(ArtificialTask task, string why)
        {
            LogManager.LogDebug($"[LLM-Assistence] [Task] {why}: stopping and doing {task.Task?.TaskType} from here " +
                                $"(dist {DistanceToTask(task):F2}, reversals {_approachReversals})");
            Brain.ResetPath();
            _activeTask = task;
            _taskFunction = Brain.StartTask(task);
            ResetTaskApproach(task);
            return false;
        }

        protected virtual bool DoTaskAction(ArtificialTask task)
        {
            if (task == null || task.IsCompleted)
            {
                ResetTaskActionState();
                return true;
            }

            if (_activeTask != null && _activeTask != task)
            {
                ResetTaskActionState();
            }

            if (_taskFunction != null)
            {
                if (_taskFunction())
                {
                    ResetTaskActionState();
                    return true;
                }
                return false;
            }

            static bool IsClose(Waypoint p1, Waypoint p2) =>
                p1 != null && p2 != null && Utils.IsCloseToLocation(p1, p2, DISTANCE_CLOSE_TO_TASK);

            var taskPosition = task.GetCurrentStepTaskPosition();
            Waypoint wayPosition = taskPosition.Position.GetClosestNode();

            if (task.IsNearCurrentStep(Brain.Vector2Position, DISTANCE_CLOSE_TO_TASK))
            {
                _activeTask = task;
                _taskFunction = Brain.StartTask(task);
                return false;
            }


            if (IsStuckApproachingTask(task) && Brain.IsInTaskRange(task))
                return StartTaskHere(task, _approachReversals >= TASK_MAX_REVERSALS ? "back and forth" : "loitering");

            if (!Brain.HasPath)
            {
                if (Brain.IsInTaskRange(task)) return StartTaskHere(task, "path ended in range");

                var path = Pathfinder.FindPath(Brain.WaypointPosition, wayPosition, out float _);
                if (path == null || !path.Any()) return true;
                Brain.CommandGoToPath(path);
                _nextPathCheck = Time.time + PATH_INTERVAL_CHECK;
                return false;
            }

            if (_nextPathCheck < Time.time)
            {
                if (!IsClose(Brain.CurrentPath.Last(), wayPosition))
                {
                    var path = Pathfinder.FindPath(Brain.WaypointPosition, wayPosition, out float _);
                    if (path == null || !path.Any()) return true;
                    Brain.CommandGoToPath(path);
                }
                _nextPathCheck = Time.time + PATH_INTERVAL_CHECK;
            }

            return false;
        }
    }
}