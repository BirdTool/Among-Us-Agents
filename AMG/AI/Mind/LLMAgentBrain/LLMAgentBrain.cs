using System;
using System.Linq;
using AMG.AI.Control.AgentController;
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

        private bool _doingTask = false;

        protected override void Awake()
        {
            base.Awake();

            Assistence = LLMDefaultAssistence.GetAssistenceByRole(this);
        }

        void Update()
        {
            if (Data.GlobalVariables.IsStopped) return;
            Assistence ??= LLMDefaultAssistence.GetAssistenceByRole(this);
            CheckCurrentTask();
            if (HasPath && !_doingTask)
            {
                ProcessPath();
            }
            else
            {
                if (CurrentTask != null)
                {
                    _doingTask = true;
                    if (TryExecuteTask(CurrentTask))
                    {
                        CurrentTask = null;
                        _doingTask = false;
                    }
                }
            }

            if (_chatService == null) InstanceLlmChatService();

            if (Utils.IsMeeting) _chatService.Update();

            Assistence?.Update();
        }

        public void CancelCurrentTask()
        {
            if (CurrentTask != null && AITasks.TryGetValue(CurrentTask, out var aiTask))
            {
                aiTask.Cancel();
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
                AITasks.Remove(CurrentTask);
                CurrentTask = null;
                _doingTask = false;
            }
        }

        public Func<bool> StartTask(ArtificialTask task)
        {
            CurrentTask = task;
            _doingTask = true;
            ResetPath();
            return () => CurrentTask == null;
        }

        public bool IsDoingTask => _doingTask;

        private void ProcessPath()
        {
            bool? hasReachedDestination = ProcessPathMovement();

            if (hasReachedDestination == true || hasReachedDestination == null) ResetPath();
        }
    }
}