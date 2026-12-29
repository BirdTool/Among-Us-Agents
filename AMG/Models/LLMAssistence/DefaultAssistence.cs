using System;
using System.Collections.Generic;
using AMG.AI.Mind.LLMAgentBrain;
using AMG.Enums.LLMEnums;
using AMG.Interfaces;
using AMG.Models.LLMAssistence.Crewmate;
using AMG.Models.LLMAssistence.Impostor;
using AMG.Utilities;
using AmongUs.GameOptions;

namespace AMG.Models.LLMAssistence
{
    public partial class LLMDefaultAssistence(LLMAgentBrain __brain) : ILLMAssistence
    {
        public LLMAgentBrain Brain { get; } = __brain;

        // ---- Any role ----
        public float TaskFocus { get; set; } = 0.5f;
        public float FixSabotageDrive { get; set; } = 0.3f;
        public float RiskTolerance { get; set; } = 0.5f;
        public float ExploreFocus { get; set; } = 0.3f;
        public float ButtonFocus { get; set; } = 0.2f;
        private List<byte> _avoidPlayers = [];
        public List<byte> AvoidPlayers { get => _avoidPlayers; set => _avoidPlayers = Stamp(TimedSetting.AvoidPlayers, value); }
        private List<(byte playerId, float priority)> _followPlayers = [];
        public List<(byte playerId, float priority)> FollowPlayers { get => _followPlayers; set => _followPlayers = Stamp(TimedSetting.FollowPlayers, value); }
        private List<(byte playerId, float priority)> _observePlayers = [];
        public List<(byte playerId, float priority)> ObservePlayers { get => _observePlayers; set => _observePlayers = Stamp(TimedSetting.ObservePlayers, value); }
        public List<byte> SuspectPlayers { get; set; } = [];
        public List<byte> TrustPlayers { get; set; } = [];
        private List<SystemTypes> _avoidRooms = [];
        public List<SystemTypes> AvoidRooms { get => _avoidRooms; set => _avoidRooms = Stamp(TimedSetting.AvoidRooms, value); }
        private List<SystemTypes> _patrolRooms = [];
        public List<SystemTypes> PatrolRooms { get => _patrolRooms; set => _patrolRooms = Stamp(TimedSetting.PatrolRooms, value); }
        private List<(SystemTypes room, float priority)> _taskRoomPriority = [];
        public List<(SystemTypes room, float priority)> TaskRoomPriority { get => _taskRoomPriority; set => _taskRoomPriority = Stamp(TimedSetting.TaskRoomPriority, value); }
        private List<TaskTypes> _observeVisualTasks = [];
        public List<TaskTypes> ObserveVisualTasks { get => _observeVisualTasks; set => _observeVisualTasks = Stamp(TimedSetting.ObserveVisualTasks, value); }

        // ---- Impostor only ----
        public float KillFocus { get; set; } = 0.5f;
        private List<(byte playerId, float priority)> _killTargets = [];
        public List<(byte playerId, float priority)> KillTargets { get => _killTargets; set => _killTargets = Stamp(TimedSetting.KillTargets, value); }
        public int KillWitnessTolerance { get; set; } = 0;
        public float FakeTaskFocus { get; set; } = 0.5f;
        public float SabotageFocus { get; set; } = 0.3f;
        public List<SystemTypes> AllowedSabotages { get; set; } = [];
        public LLMVentUsage VentUsage { get; set; } = LLMVentUsage.EscapeOnly;
        public float StickWithPartner { get; set; } = 0.3f;

        // ---- Specific roles ----
        private List<(byte playerId, float priority)> _trackPlayers = [];
        public List<(byte playerId, float priority)> TrackPlayers { get => _trackPlayers; set => _trackPlayers = Stamp(TimedSetting.TrackPlayers, value); }
        private List<(byte playerId, float priority)> _investigatePlayers = [];
        public List<(byte playerId, float priority)> InvestigatePlayers { get => _investigatePlayers; set => _investigatePlayers = Stamp(TimedSetting.InvestigatePlayers, value); }
        private List<(byte playerId, float priority)> _investigateBodies = [];
        public List<(byte playerId, float priority)> InvestigateBodies { get => _investigateBodies; set => _investigateBodies = Stamp(TimedSetting.InvestigateBodies, value); }
        public List<string> DetectiveNotes { get; set; } = [];
        private List<(byte playerId, float priority)> _protectPlayers = [];
        public List<(byte playerId, float priority)> ProtectPlayers { get => _protectPlayers; set => _protectPlayers = Stamp(TimedSetting.ProtectPlayers, value); }
        public float VitalsCheckInterval { get; set; } = 30f;
        private byte? _shiftTarget = null;
        public byte? ShiftTarget { get => _shiftTarget; set => _shiftTarget = Stamp(TimedSetting.ShiftTarget, value); }
        public float ShiftFocus { get; set; } = 0.3f;

        public const int ShortLifetimeMeetings = 1;
        public const int LongLifetimeMeetings = 3;

        private enum TimedSetting
        {
            AvoidPlayers, FollowPlayers, ObservePlayers, AvoidRooms, PatrolRooms,
            TaskRoomPriority, KillTargets, TrackPlayers, ProtectPlayers, ShiftTarget, ObserveVisualTasks, InvestigatePlayers, InvestigateBodies
        }

        private static readonly Dictionary<TimedSetting, int> LifetimeInMeetings = new()
        {
            [TimedSetting.FollowPlayers] = ShortLifetimeMeetings,
            [TimedSetting.ObservePlayers] = ShortLifetimeMeetings,
            [TimedSetting.PatrolRooms] = ShortLifetimeMeetings,
            [TimedSetting.KillTargets] = ShortLifetimeMeetings,
            [TimedSetting.ShiftTarget] = ShortLifetimeMeetings,
            [TimedSetting.ObserveVisualTasks] = ShortLifetimeMeetings,

            [TimedSetting.AvoidPlayers] = LongLifetimeMeetings,
            [TimedSetting.AvoidRooms] = LongLifetimeMeetings,
            [TimedSetting.TaskRoomPriority] = LongLifetimeMeetings,
            [TimedSetting.TrackPlayers] = LongLifetimeMeetings,
            [TimedSetting.ProtectPlayers] = LongLifetimeMeetings,
            [TimedSetting.InvestigatePlayers] = LongLifetimeMeetings,
            [TimedSetting.InvestigateBodies] = LongLifetimeMeetings,
        };

        // Round number in which each setting was last set (a new round starts at every meeting).
        private readonly Dictionary<TimedSetting, int> _setAtRound = [];

        private T Stamp<T>(TimedSetting setting, T value)
        {
            _setAtRound[setting] = Utils.Round.CurrentRoundNumber;
            return value;
        }

        // Called right after the new round of a meeting is created.
        public virtual void OnMeetingStarted()
        {
            int round = Utils.Round.CurrentRoundNumber;
            ResetSightingsForMeeting();
            ResetBodyReactions();
            ResetFixSabotageState();
            ResetSabotageTracking();
            _watcherAction = null; // a reaction never continues after a meeting
            CurrentAction = null;

            foreach (var (setting, lifetime) in LifetimeInMeetings)
            {
                if (!_setAtRound.TryGetValue(setting, out int setAt)) continue;

                int age = round - setAt;
                // age < 0: the stamp comes from a previous match (round numbers restart).
                if (age >= 0 && age < lifetime) continue;

                ClearSetting(setting);
                _setAtRound.Remove(setting);
            }
        }

        // Writes the backing fields, not the properties, so clearing does not renew the stamp.
        private void ClearSetting(TimedSetting setting)
        {
            switch (setting)
            {
                case TimedSetting.AvoidPlayers: _avoidPlayers = []; break;
                case TimedSetting.FollowPlayers: _followPlayers = []; break;
                case TimedSetting.ObservePlayers: _observePlayers = []; break;
                case TimedSetting.AvoidRooms: _avoidRooms = []; break;
                case TimedSetting.PatrolRooms: _patrolRooms = []; break;
                case TimedSetting.TaskRoomPriority: _taskRoomPriority = []; break;
                case TimedSetting.KillTargets: _killTargets = []; break;
                case TimedSetting.TrackPlayers: _trackPlayers = []; break;
                case TimedSetting.ProtectPlayers: _protectPlayers = []; break;
                case TimedSetting.InvestigatePlayers: _investigatePlayers = []; break;
                case TimedSetting.InvestigateBodies: _investigateBodies = []; break;
                case TimedSetting.ShiftTarget: _shiftTarget = null; break;
                case TimedSetting.ObserveVisualTasks: _observeVisualTasks = []; break;
            }
        }

        // ---- Actions ----
        public Func<bool> CurrentAction;
        public List<Func<Func<bool>>> Watchers;
        private Func<bool> _watcherAction;
        private bool _watchersRegistered = false;

        public virtual void RegisterWatchers()
        {
            Watchers = [
                KillWitnessWatcher,
                BodyWatcher
            ];
            _watchersRegistered = true;
        }

        public virtual void Update()
        {
            try
            {
                if (!_watchersRegistered) RegisterWatchers();
                PostMeetingGrace.Tick();
                if (PostMeetingGrace.IsUnreliable)
                {
                    // the meeting teleport is still arriving on this client: positions seen now are not movement
                }
                else
                {
                    Brain.LastGameplayPosition = Brain.Vector2Position;
                    SightingsTick();
                    ObserveTick();
                }
                RoleUpdate();

                if (_watcherAction != null && InterruptForKill()) _watcherAction = null;
                if (_watcherAction == null) ExecuteWatchers();
                if (_watcherAction != null)
                {
                    try
                    {
                        if (_watcherAction.Invoke()) _watcherAction = null;
                    }
                    catch (Exception ex)
                    {
                        LogManager.LogError($"[LLM-Assistence] [Watcher Action]: {ex.Message} | StackTrace: {ex.StackTrace}");
                        _watcherAction = null;
                    }
                    return;
                }

                CurrentAction = CalculateDecision()?.Decision;
                if (CurrentAction != null)
                {
                    try
                    {
                        if (CurrentAction.Invoke()) CurrentAction = null;
                    }
                    catch (Exception ex)
                    {
                        LogManager.LogError($"[LLM-Assistence] [CurrentAction Update]: {ex.Message} | StackTrace: {ex.StackTrace}");
                        CurrentAction = null;
                    }
                }
            }
            catch (Exception ex)
            {
                LogManager.LogError($"[LLM-Assistence] [Update]: {ex.Message} | StackTrace: {ex.StackTrace}");
            }
        }

        protected virtual void ExecuteWatchers()
        {
            foreach (var watcher in Watchers)
            {
                try
                {
                    var action = watcher();
                    if (action != null)
                    {
                        _watcherAction = action;
                        return;
                    }
                }
                catch (Exception ex)
                {
                    LogManager.LogError($"[LLM-Assistence] [Watcher]: {ex.Message} | StackTrace: {ex.StackTrace}");
                }
            }
        }

        protected virtual void RoleUpdate() { }

        // Keeps whatever the LLM sent inside valid ranges.
        public virtual void ClampValues()
        {
            TaskFocus = Clamp01(TaskFocus);
            FixSabotageDrive = Clamp01(FixSabotageDrive);
            RiskTolerance = Clamp01(RiskTolerance);
            ExploreFocus = Clamp01(ExploreFocus);
            ButtonFocus = Clamp01(ButtonFocus);
            KillFocus = Clamp01(KillFocus);
            FakeTaskFocus = Clamp01(FakeTaskFocus);
            SabotageFocus = Clamp01(SabotageFocus);
            StickWithPartner = Clamp01(StickWithPartner);
            ShiftFocus = Clamp01(ShiftFocus);

            KillWitnessTolerance = Math.Clamp(KillWitnessTolerance, 0, 3);
            VitalsCheckInterval = Math.Clamp(VitalsCheckInterval, 10f, 120f);

            ClampPriorities(FollowPlayers);
            ClampPriorities(ObservePlayers);
            ClampPriorities(KillTargets);
            ClampPriorities(TrackPlayers);
            ClampPriorities(ProtectPlayers);
            ClampPriorities(InvestigatePlayers);
            ClampPriorities(InvestigateBodies);
            ClampPriorities(TaskRoomPriority);

            // A player cannot be avoided and followed at the same time: avoiding wins.
            FollowPlayers.RemoveAll(f => AvoidPlayers.Contains(f.playerId));
            // Nor suspected and trusted: suspicion wins.
            TrustPlayers.RemoveAll(SuspectPlayers.Contains);
        }

        // Settings that only make sense for one round. The rest stays until the LLM changes it.
        public virtual void ResetRoundSettings()
        {
            FollowPlayers.Clear();
            ObservePlayers.Clear();
            KillTargets.Clear();
            PatrolRooms.Clear();
            ShiftTarget = null;
            ObserveVisualTasks.Clear();
            _setAtRound.Clear();
        }

        public virtual string Guidance(IGuidance guidance)
        {
            return "";
        }

        private static float Clamp01(float value) => float.IsNaN(value) ? 0f : Math.Clamp(value, 0f, 1f);

        private static void ClampPriorities<T>(List<(T key, float priority)> list)
        {
            for (int i = 0; i < list.Count; i++)
                list[i] = (list[i].key, Clamp01(list[i].priority));
        }

        public static ILLMAssistence GetAssistenceByRole(RoleTypes role, LLMAgentBrain brain)
        {
            return role switch
            {
                RoleTypes.Detective => new DetectiveAssistence(brain),
                RoleTypes.Engineer => new EngineerAssistence(brain),
                RoleTypes.Scientist => new ScientistAssistence(brain),
                RoleTypes.Tracker => new TrackerAssistence(brain),

                RoleTypes.Phantom => new PhantomAssistence(brain),
                RoleTypes.Shapeshifter => new ShapeshifterAssistence(brain),
                RoleTypes.Viper => new ViperAssistence(brain),

                _ => new LLMDefaultAssistence(brain)
            };
        }

        public static ILLMAssistence GetAssistenceByRole(LLMAgentBrain brain)
        {
            return GetAssistenceByRole(brain.CurrentRole, brain);
        }
    }
}