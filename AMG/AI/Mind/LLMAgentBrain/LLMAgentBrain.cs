using System;
using System.Collections.Generic;
using System.Linq;
using AMG.AI.Control.AgentController;
using AMG.AI.Navigation;
using AMG.AI.Tools;
using AMG.Interfaces;
using AMG.Models.LLMAssistence;
using AMG.Utilities;
using AMG.Utilities.MapUtils.TasksUtils;

namespace AMG.AI.Mind.LLMAgentBrain
{
    public partial class LLMAgentBrain(IntPtr ptr) : AgentController(ptr)
    {
        public ArtificialTask CurrentTask;
        public ILLMAssistence Assistence { get; private set; }
        public SabotageStep CurrentSabotageStep = null;

        private bool _doingTask = false;
        private bool _wasEvading = false;

        private const float TIME_TO_WAKE_UP = 14f;
        private const float TIME_TO_WAKE_UP_DISTURB = 3.2f;

        private float? _wakeUpTime = null;
        private bool _alreadyWokeUp = false;

        protected override void Awake()
        {
            base.Awake();

            Assistence = LLMDefaultAssistence.GetAssistenceByRole(this);
            OnStuckedInPath += () => AddTemporaryNameTag(DefaultTags.LLMDebugTags.StuckOnPath, 4f);
        }

        private readonly CooldownTimer sabotageTimer = new();
        private SabotageStep _timerSabotageStep;

        private bool _frozenForMeeting;

        void Update()
        {
            if (Data.GlobalVariables.IsStopped) return;
            if (Utils.IsLobby)
            {
                OnLobbyUpdate();
                return;
            }

            RemoveExpiredNameTags();
            Assistence ??= LLMDefaultAssistence.GetAssistenceByRole(this);

            if (Utils.IsShip && !_alreadyWokeUp)
            {
                if (!Utils.SecondsSinceShipStart.HasValue) return;

                _wakeUpTime ??= Utils.SecondsSinceShipStart.Value + Utils.GetDisturbTime(TIME_TO_WAKE_UP, TIME_TO_WAKE_UP_DISTURB);

                if (Utils.SecondsSinceShipStart.Value < _wakeUpTime.Value)
                    return;

                _alreadyWokeUp = true;
            }

            if (Utils.IsMeeting || Utils.IsExiling)
            {
                if (!_frozenForMeeting)
                {
                    _frozenForMeeting = true;
                    CancelCurrentTask();
                    StopSabotageFix();
                    ResetPath(true);
                }
                if (_chatService == null) InstanceLlmChatService();
                _chatService.PumpSummaries();
                if (Utils.IsMeeting) _chatService.Update();
                return;
            }
            _frozenForMeeting = false;

            CheckCurrentTask();
            if (HasPath && !_doingTask)
            {
                sabotageTimer.Stop(); // mudou de ideia e está andando: não mantém timer correndo
                RemoveNameTag(DefaultTags.States.DoingTask);
                var lastWaypoint = CurrentPath.Last();
                ReplaceNameTag(DefaultTags.LLMDebugTags.WalkingTo(lastWaypoint.Room));
                ProcessPath();
            }
            else
            {
                RemoveNameTag(Enums.IdentifierEnum.LLMWalking);
                if (CurrentTask != null)
                {
                    ReplaceNameTag(DefaultTags.States.DoingTask);
                    _doingTask = true;
                    if (TryExecuteTask(CurrentTask))
                    {
                        AddTemporaryNameTag(DefaultTags.LLMDebugTags.TaskCompleted(GetTaskLabel(CurrentTask)), 3f);
                        CurrentTask = null;
                        _doingTask = false;
                        RemoveNameTag(DefaultTags.States.DoingTask);
                    }
                }

                UpdateSabotageFix();
            }

            if (_chatService == null) InstanceLlmChatService();
            _chatService.PumpSummaries();

            Assistence?.Update();
        }

        private void UpdateSabotageFix()
        {
            if (CurrentSabotageStep == null)
            {
                if (sabotageTimer.IsStarted || _timerSabotageStep != null)
                    StopSabotageFix();
                return;
            }

            if (IsDead || !Utils.IsAnySabotageActive)
            {
                StopSabotageFix();
                return;
            }

            if (!Equals(_timerSabotageStep, CurrentSabotageStep))
            {
                sabotageTimer.Stop();
                _timerSabotageStep = CurrentSabotageStep;
            }

            if (!Utils.IsCloseToAnyLocation(CurrentSabotageStep.Locations, WaypointPosition, 1.5f))
            {
                sabotageTimer.Stop();
                return;
            }

            bool isBothSides = CurrentSabotageStep is AMG.AI.Mind.StructuredAgentBrain.Decisions.Sabotages.GenericSabotageStepBothSides;
            if (CurrentSabotageStep.IsCompleted && isBothSides)
            {
                sabotageTimer.Stop();
                return;
            }

            if (!sabotageTimer.IsStarted)
            {
                sabotageTimer.StartDelay(CurrentSabotageStep.TimeToFix + Utils.GetDisturbTime(2f, 2.5f));
                return;
            }

            if (sabotageTimer.Consume())
            {
                CurrentSabotageStep.CompleteStep(this);

                if (isBothSides && Utils.IsAnySabotageActive)
                {
                    sabotageTimer.Stop();
                    return;
                }

                StopSabotageFix();
            }
        }

        public void StopSabotageFix()
        {
            CurrentSabotageStep = null;
            _timerSabotageStep = null;
            sabotageTimer.Stop();
        }

        public void CancelCurrentTask()
        {
            if (CurrentTask != null)
            {
                AddTemporaryNameTag(DefaultTags.LLMDebugTags.TaskCancelled(GetTaskLabel(CurrentTask)), 3f);
                if (AITasks.TryGetValue(CurrentTask, out var aiTask))
                {
                    aiTask.Cancel();
                }
            }
            CurrentTask = null;
            _doingTask = false;
        }

        private void CheckCurrentTask()
        {
            if (CurrentTask == null)
            {
                _doingTask = false;
                return;
            }

            if (CurrentTask.IsCompleted ||
                Agent?.myTasks == null ||
                !Agent.myTasks.ToArray().Any(p => p.Id == CurrentTask.Id))
            {
                AddTemporaryNameTag(DefaultTags.LLMDebugTags.TaskCompleted(GetTaskLabel(CurrentTask)), 3f);
                AITasks.Remove(CurrentTask);
                CurrentTask = null;
                _doingTask = false;
            }
        }

        public Func<bool> StartTask(ArtificialTask task)
        {
            StopSabotageFix();
            CurrentTask = task;
            _doingTask = true;
            ResetPath();
            AddTemporaryNameTag(DefaultTags.LLMDebugTags.TaskStarted(GetTaskLabel(task)), 3f);
            return () => CurrentTask == null;
        }

        public bool IsDoingTask => _doingTask;

        public bool IsInTaskRange(ArtificialTask task) => CanExecuteTask(task);

        private static string GetTaskLabel(ArtificialTask task) =>
            task?.Task != null ? task.Task.TaskType.ToString() : $"#{task?.Id}";

        public override void CommandGoToPath(List<Waypoint> path)
        {
            base.CommandGoToPath(path);
            if (path != null && path.Count > 0)
            {
                AddTemporaryNameTag(DefaultTags.LLMDebugTags.PathSet(path.Last().Room, path.Count), 2.5f);
            }
        }

        public override void ResetPath(bool isForced = false)
        {
            bool hadPath = CurrentPath != null;
            if (isForced) StopSabotageFix();
            base.ResetPath(isForced);
            _wasEvading = false;
            if (hadPath)
            {
                AddTemporaryNameTag(DefaultTags.LLMDebugTags.PathReset(isForced ? "Forced" : "Cleared"), 3f);
            }
        }

        private void ProcessPath()
        {
            bool? hasReachedDestination = ProcessPathMovement();

            if (IsEvading && !_wasEvading)
            {
                AddTemporaryNameTag(DefaultTags.LLMDebugTags.EvadingObstacle, 2.5f);
            }
            _wasEvading = IsEvading;

            if (hasReachedDestination == true)
            {
                AddTemporaryNameTag(DefaultTags.LLMDebugTags.PathCompleted, 2f);
                ResetPath();
            }
            else if (hasReachedDestination == null)
            {
                ResetPath();
            }
        }
    }
}