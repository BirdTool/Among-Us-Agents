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
        protected const float TASK_MAX_TIME_IN_ZONE = 4f;  // close enough for this long without starting -> stop

        // Close enough to start the task. The task is a timer, so this is only about how it looks to the other players.
        protected const float TASK_REACH_DISTANCE = 1.0f;      // the walk ended: start if the console is this close...
        protected const float TASK_NODE_ARRIVAL = 0.5f;        // ...or if it is standing on the console's own waypoint (console in a niche)
        protected const float TASK_STUCK_START_DISTANCE = 1.0f; // back-and-forth / loitering only starts the task this close
        protected const float TASK_MAX_APPROACH_SECONDS = 12f; // in the approach zone this long without starting -> give the task up
        protected const float TASK_GIVE_UP_BLOCK_SECONDS = 25f;
        protected const float TASK_ROOM_NODE_MAX_DISTANCE = 2f;

        protected float _nextPathCheck = 0f;
        protected Func<bool> _taskFunction;
        protected ArtificialTask _activeTask;

        private ArtificialTask _approachTask;
        private float _approachLastDist = float.MaxValue;
        private int _approachDirection;  // -1 getting closer, +1 getting farther, 0 unknown
        private int _approachReversals;
        private float? _approachInRangeSince;
        private float? _approachZoneSince;
        private float _approachLastCallAt;

        private ArtificialTask _nodeForTask;
        private Vector2 _nodeForPosition;
        private Waypoint _nodeForTaskValue;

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
            _approachZoneSince = null;
        }

        protected float DistanceToTask(ArtificialTask task)
        {
            var step = task.GetCurrentStepTaskPosition();
            return step == null ? float.MaxValue : Vector2.Distance(Brain.Vector2Position, step.Position);
        }

        protected Waypoint GetTaskApproachNode(ArtificialTask task, Vector2 consolePosition)
        {
            if (_nodeForTask == task && _nodeForTaskValue != null && Vector2.Distance(_nodeForPosition, consolePosition) < 0.01f)
                return _nodeForTaskValue;

            Waypoint node = consolePosition.GetClosestNode();

            if (!task.IsImpostorTask && node != null && task.Task != null)
            {
                var console = TaskConsoleRegistry.GetConsoles(task.Task.TaskType)
                    .FirstOrDefault(c => Vector2.Distance(c.Position, consolePosition) < 0.1f);

                if (console != null && console.Room != SystemTypes.Hallway && node.Room != console.Room)
                {
                    Waypoint inside = null;
                    float best = TASK_ROOM_NODE_MAX_DISTANCE;
                    foreach (var wp in WaypointManager.AllWaypoints)
                    {
                        if (wp.Room != console.Room) continue;
                        float d = Vector2.Distance(wp.Position, consolePosition);
                        if (d < best) { best = d; inside = wp; }
                    }

                    if (inside != null)
                    {
                        LogManager.LogDebug($"[LLM-Assistence] [Task] {task.Task.TaskType}: closest waypoint is in {node.Room}, walking to the one in {console.Room} instead");
                        node = inside;
                    }
                }
            }

            _nodeForTask = task;
            _nodeForPosition = consolePosition;
            _nodeForTaskValue = node;

            if (node != null)
                LogManager.LogDebug($"[LLM-Assistence] [Task] {task.Task?.TaskType} step {task.CurrentStep}: {task.GetSafeTaskLocations().Count} valid console(s), " +
                                    $"going to the one at {consolePosition}, waypoint in {node.Room} {Vector2.Distance(node.Position, consolePosition):F2} away");
            return node;
        }

        protected virtual bool IsStuckApproachingTask(ArtificialTask task)
        {
            if (_approachTask != task || Time.time - _approachLastCallAt > 1f) ResetTaskApproach(task);
            _approachLastCallAt = Time.time;

            float dist = DistanceToTask(task);
            if (dist > TASK_APPROACH_ZONE)
            {
                ResetTaskApproach(task);
                return false;
            }

            _approachZoneSince ??= Time.time;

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

            if (dist <= TASK_STUCK_START_DISTANCE) _approachInRangeSince ??= Time.time;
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

        // It has been around the console for too long and still cannot get close enough: drop the task for a while
        // (DoTaskDecision skips blocked tasks) instead of walking around it forever.
        private bool GiveUpTask(ArtificialTask task)
        {
            LogManager.LogDebug($"[LLM-Assistence] [Task] gave up {task.Task?.TaskType}: {Time.time - (_approachZoneSince ?? Time.time):F0}s around it, " +
                                $"dist {DistanceToTask(task):F2}, reversals {_approachReversals}. Blocked for {TASK_GIVE_UP_BLOCK_SECONDS:F0}s");
            task.BlockedUntil = Time.time + TASK_GIVE_UP_BLOCK_SECONDS;
            Brain.ResetPath();
            ResetTaskActionState();
            ResetTaskApproach(null);
            return true;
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
            Waypoint wayPosition = GetTaskApproachNode(task, taskPosition.Position);

            if (task.IsNearCurrentStep(Brain.Vector2Position, DISTANCE_CLOSE_TO_TASK))
            {
                _activeTask = task;
                _taskFunction = Brain.StartTask(task);
                return false;
            }


            float distToConsole = DistanceToTask(task);

            bool stuck = IsStuckApproachingTask(task);
            if (stuck && distToConsole <= TASK_STUCK_START_DISTANCE)
                return StartTaskHere(task, _approachReversals >= TASK_MAX_REVERSALS ? "back and forth" : "loitering");

            if (_approachZoneSince.HasValue && Time.time - _approachZoneSince.Value >= TASK_MAX_APPROACH_SECONDS)
                return GiveUpTask(task);

            if (!Brain.HasPath)
            {
                // the walk ended: it is at the console, or standing on the console's own waypoint
                bool onNode = wayPosition != null && Vector2.Distance(Brain.Vector2Position, wayPosition.Position) <= TASK_NODE_ARRIVAL;
                if (distToConsole <= TASK_REACH_DISTANCE || onNode)
                    return StartTaskHere(task, "path ended at the console");

                var path = Pathfinder.FindPath(Brain.WaypointPosition, wayPosition, out float _);
                if (path == null || !path.Any()) return GiveUpTask(task); // no way to it: do something else, do not stand here
                Brain.CommandGoToPath(path);
                _nextPathCheck = Time.time + PATH_INTERVAL_CHECK;
                return false;
            }

            if (_nextPathCheck < Time.time)
            {
                if (!IsClose(Brain.CurrentPath.Last(), wayPosition))
                {
                    var path = Pathfinder.FindPath(Brain.WaypointPosition, wayPosition, out float _);
                    if (path == null || !path.Any()) return GiveUpTask(task);
                    Brain.CommandGoToPath(path);
                }
                _nextPathCheck = Time.time + PATH_INTERVAL_CHECK;
            }

            return false;
        }
    }
}