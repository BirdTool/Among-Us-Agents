using System;
using System.Collections.Generic;
using AMG.AI.Mind.LLMAgentBrain;
using AMG.Enums.LLMEnums;
using AMG.Interfaces;
using AMG.Models.LLMAssistence.Crewmate;
using AMG.Models.LLMAssistence.Impostor;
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
        public List<byte> AvoidPlayers { get; set; } = [];
        public List<(byte playerId, float priority)> FollowPlayers { get; set; } = [];
        public List<(byte playerId, float priority)> ObservePlayers { get; set; } = [];
        public List<byte> SuspectPlayers { get; set; } = [];
        public List<byte> TrustPlayers { get; set; } = [];
        public List<SystemTypes> AvoidRooms { get; set; } = [];
        public List<SystemTypes> PatrolRooms { get; set; } = [];
        public List<(SystemTypes room, float priority)> TaskRoomPriority { get; set; } = [];

        // ---- Impostor only ----
        public float KillFocus { get; set; } = 0.5f;
        public List<(byte playerId, float priority)> KillTargets { get; set; } = [];
        public int KillWitnessTolerance { get; set; } = 0;
        public float FakeTaskFocus { get; set; } = 0.5f;
        public float SabotageFocus { get; set; } = 0.3f;
        public List<SystemTypes> AllowedSabotages { get; set; } = [];
        public LLMVentUsage VentUsage { get; set; } = LLMVentUsage.EscapeOnly;
        public float StickWithPartner { get; set; } = 0.3f;

        // ---- Specific roles ----
        public List<(byte playerId, float priority)> TrackPlayers { get; set; } = [];
        public List<(byte playerId, float priority)> ProtectPlayers { get; set; } = [];
        public float VitalsCheckInterval { get; set; } = 30f;
        public byte? ShiftTarget { get; set; } = null;
        public float ShiftFocus { get; set; } = 0.3f;

        // ---- Actions ----
        public Func<bool> CurrentAction;

        public virtual void Update()
        {
            if (CurrentAction != null)
                if (CurrentAction.Invoke())
                    CurrentAction = null;
            RoleUpdate();
        }

        protected virtual void RoleUpdate() {  }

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