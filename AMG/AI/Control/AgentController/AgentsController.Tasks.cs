using System.Collections.Generic;
using AMG.AI.Navigation;
using AMG.AI.TasksWork;
using AMG.AI.Tools;
using AMG.Interfaces;
using AMG.Utilities;
using AMG.Utilities.MapUtils.SkeldTasks;
using AMG.Utilities.MapUtils.TasksUtils;
using AmongUs.GameOptions;
using UnityEngine;

namespace AMG.AI.Control.AgentController
{
    public partial class AgentController
    {
        public List<ArtificialTask> ArtificialTasks = [];
        protected CooldownTimer taskTimer = new();
        public Dictionary<ArtificialTask, ITaskWork> AITasks = [];

        private ArtificialTask _specialTask;
        private int _specialStep = -1;
        private bool _scannerActive;
        private int _cleaningVentId = -1;
        private float _nextAsteroidAnimation;

        private static bool VisualTasksEnabled
            => GameOptionsManager.Instance?.CurrentGameOptions?.GetBool(BoolOptionNames.VisualTasks) ?? false;

        public void MapGameTasksToAILogic()
        {
            AITasks.Clear();
            foreach (var at in ArtificialTasks)
                AITasks[at] = TasksGroup.GetTaskOrGeneric(at.Task.TaskType);
        }

        public bool TryExecuteTask(ArtificialTask artificialTask)
        {
            if (!taskTimer.IsOver()) return false;
            if (!AITasks.TryGetValue(artificialTask, out var aiTask)) return false;
            if (!BeginSpecialTask(artificialTask)) return false;

            bool stepFinished = aiTask.Execute();
            if (stepFinished)
            {
                EndSpecialTask(artificialTask, true);
                artificialTask.NextStep();
                if (artificialTask.IsCompleted) AITasks.Remove(artificialTask);
                else AITasks[artificialTask] = TasksGroup.GetTaskOrGeneric(artificialTask.Task.TaskType);
            }
            else if (CanExecuteTask(artificialTask))
            {
                taskTimer.StartDelay(RandomizerExtensions.GetSecureRandomFloat(0.02f, 0.10f));
            }
            return stepFinished;
        }

        private bool BeginSpecialTask(ArtificialTask artificialTask)
        {
            if (artificialTask.IsImpostorTask || artificialTask.Task == null) return true;
            if (_specialTask == artificialTask && _specialStep == artificialTask.CurrentStep)
            {
                if (artificialTask.Task.TaskType == TaskTypes.SubmitScan && !MoveToScanPad())
                    return false;
                if (artificialTask.Task.TaskType == TaskTypes.SubmitScan && !_scannerActive)
                {
                    RequestScanner();
                }
                if (artificialTask.Task.TaskType == TaskTypes.SubmitScan && !IsScannerTurn())
                    return false;
                TickSpecialTask(artificialTask);
                return true;
            }

            CancelSpecialTaskSession();
            _specialTask = artificialTask;
            _specialStep = artificialTask.CurrentStep;

            if (artificialTask.Task.TaskType == TaskTypes.SubmitScan)
            {
                if (!MoveToScanPad()) return false;
                RequestScanner();
                if (!IsScannerTurn()) return false;
            }
            else if (artificialTask.Task.TaskType == TaskTypes.VentCleaning)
            {
                StartVentCleaning(artificialTask);
            }

            TickSpecialTask(artificialTask);
            return true;
        }

        private void TickSpecialTask(ArtificialTask artificialTask)
        {
            if (artificialTask.Task.TaskType != TaskTypes.ClearAsteroids) return;
            if (!VisualTasksEnabled || Time.time < _nextAsteroidAnimation) return;
            if (!Utils.IsSkeldMap && !Utils.IsDleksMap && !Utils.IsPolusMap) return;
            Agent.RpcPlayAnimation((byte)TaskTypes.ClearAsteroids);
            _nextAsteroidAnimation = Time.time + RandomizerExtensions.GetSecureRandomFloat(0.5f, 1.4f);
        }

        private void EndSpecialTask(ArtificialTask artificialTask, bool stepFinished)
        {
            if (stepFinished && !artificialTask.IsImpostorTask && artificialTask.Task != null && VisualTasksEnabled)
            {
                var type = artificialTask.Task.TaskType;
                bool lastStep = artificialTask.CurrentStep >= artificialTask.MaxSteps - 1;
                if ((type == TaskTypes.EmptyGarbage || type == TaskTypes.EmptyChute) && lastStep
                    && (Utils.IsSkeldMap || Utils.IsDleksMap))
                    Agent.RpcPlayAnimation((byte)TaskTypes.EmptyGarbage);
                else if (type == TaskTypes.PrimeShields && lastStep
                    && (Utils.IsSkeldMap || Utils.IsDleksMap))
                    Agent.RpcPlayAnimation((byte)TaskTypes.PrimeShields);
            }
            CancelSpecialTaskSession();
        }

        private void StartVentCleaning(ArtificialTask artificialTask)
        {
            var ship = ShipStatus.Instance;
            var step = artificialTask.GetCurrentStepTaskPosition();
            if (ship == null || ship.AllVents == null || step == null) return;
            Vent nearest = null;
            float best = float.MaxValue;
            foreach (var vent in ship.AllVents)
            {
                if (vent == null) continue;
                float distance = Vector2.Distance(step.Position, vent.transform.position);
                if (distance < best)
                {
                    best = distance;
                    nearest = vent;
                }
            }
            if (nearest == null) return;
            _cleaningVentId = nearest.Id;
            VentilationSystem.Update(VentilationSystem.Operation.StartCleaning, _cleaningVentId);
        }

        public void CancelSpecialTaskSession()
        {
            if (_scannerActive && Agent != null)
            {
                Agent.RpcSetScanner(false);
                ShipStatus.Instance?.RpcUpdateSystem(SystemTypes.MedBay,
                    (byte)(MedScanSystem.Release | (Agent.PlayerId & MedScanSystem.NumMask)));
            }
            _scannerActive = false;
            if (_cleaningVentId >= 0)
                VentilationSystem.Update(VentilationSystem.Operation.StopCleaning, _cleaningVentId);
            _cleaningVentId = -1;
            _specialTask = null;
            _specialStep = -1;
        }

        private bool MoveToScanPad()
        {
            var scanner = UnityEngine.Object.FindObjectOfType<MedScannerBehaviour>();
            if (scanner == null) return true;
            Vector2 pad = scanner.Position;
            Vector2 current = Agent.GetTruePosition();
            Vector2 delta = pad - current;
            if (delta.magnitude <= 0.05f)
            {
                SetVelocity(Vector2.zero);
                Agent.transform.position = new Vector3(pad.x, pad.y, Agent.transform.position.z);
                Agent.NetTransform?.RpcSnapTo(pad);
                return true;
            }
            SetVelocity(delta.normalized * 2.5f);
            return false;
        }

        private void RequestScanner()
        {
            ShipStatus.Instance?.RpcUpdateSystem(SystemTypes.MedBay,
                (byte)(MedScanSystem.Request | (Agent.PlayerId & MedScanSystem.NumMask)));
            Agent.RpcSetScanner(true);
            _scannerActive = true;
        }

        private bool IsScannerTurn()
        {
            var ship = ShipStatus.Instance;
            if (ship == null || ship.Systems == null) return true;
            if (!ship.Systems.TryGetValue(SystemTypes.MedBay, out var system) || system == null) return true;
            var medScan = system.TryCast<MedScanSystem>();
            if (medScan == null) return true;
            byte current = medScan.CurrentUser;
            bool turn = current == MedScanSystem.NoPlayer || current == Agent.PlayerId;
            if (!turn)
                LogManager.LogDebug($"[Scan] waiting: current={current} agent={Agent.PlayerId} users={medScan.UsersList?.Count}");
            return turn;
        }

        protected bool CanExecuteTask(ArtificialTask artificialTask)
        {
            if (Utils.IsMeeting || Utils.IsExiling) return false;

            if (artificialTask == null) return false;

            var taskPositions = artificialTask.GetTaskPositions();
            if (taskPositions.Count > 0)
            {
                if (artificialTask.HasMappedPositions)
                {
                    var location = artificialTask.GetCurrentStepTaskPosition();
                    if (location == null) return true;
                    return Utils.IsCloseToLocation(location.Position.GetClosestNode(), WaypointPosition, 2f);
                }
                List<Waypoint> tasksLocations = [];
                foreach (var location in taskPositions)
                {
                    tasksLocations.Add(Pathfinder.GetClosestNode(location.Position));
                }
                return Utils.IsCloseToAnyLocation(tasksLocations, WaypointPosition, 2f);
            }

            return true;
        }

        public void MapArtificialTasks()
        {
            ArtificialTasks.Clear();
            var all = SkeldTasksUtilities.GetArtificialTasks(Agent);
            ArtificialTasks.AddRange(SkeldTasksUtilities.ResolveDuplicateIds(all));
        }
    }
}
