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
        DoTask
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
        private ArtificialTask _currentTargetTask;

        public LlmCalculatedDecision CalculateDecision()
        {
            var candidates = new List<(AgentDecisionType type, LlmCalculatedDecision decision)>();

            var taskDecision = CalculateDoTaskDecision();
            if (taskDecision != null)
                candidates.Add((AgentDecisionType.DoTask, taskDecision));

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
                return null;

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

                if (Time.time - _lastDecisionChangeTime < CurrentDecisionMinimumTime && _currentTargetTask == bestTask)
                {
                    bestTaskScore += CurrentDecisionWeigh * 0.5f;
                }
            }

            _currentTargetTask = bestTask;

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

            if (_currentTargetTask == task)
                score += 0.15f;

            return score;
        }
    }

    public class LlmCalculatedDecision(Func<bool> decision, float score)
    {
        public Func<bool> Decision { get; } = decision;
        public float Score { get; } = score;
    }
}