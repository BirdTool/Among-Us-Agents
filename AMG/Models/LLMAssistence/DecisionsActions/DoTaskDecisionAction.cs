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
        private const float DISTANCE_CLOSE_TO_TASK = 1.6f;
        private const float PATH_INTERVAL_CHECK = 2f;
        private float _nextPathCheck = 0f;
        private Func<bool> _taskFunction;
        private ArtificialTask _activeTask;

        private void ResetTaskActionState()
        {
            _taskFunction = null;
            _activeTask = null;
            _nextPathCheck = 0f;
            Brain.CancelCurrentTask();
        }

        private bool DoTaskAction(ArtificialTask task)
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

            if (IsClose(wayPosition, Brain.WaypointPosition))
            {
                _activeTask = task;
                _taskFunction = Brain.StartTask(task);
                return false;
            }

            if (!Brain.HasPath)
            {
                var path = Pathfinder.FindPath(Brain.WaypointPosition, wayPosition, out float _);
                if (path == null || !path.Any()) return true;
                Brain.CommandGoToPath(path);
                _nextPathCheck = Time.time + PATH_INTERVAL_CHECK;
                return false;
            }

            if (_nextPathCheck < Time.time)
            {
                var lastPosition = Brain.CurrentPath?.LastOrDefault();
                if (!IsClose(lastPosition, wayPosition))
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