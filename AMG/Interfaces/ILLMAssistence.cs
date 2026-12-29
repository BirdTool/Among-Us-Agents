using System;
using System.Collections.Generic;
using AMG.AI.Mind.LLMAgentBrain;
using AMG.Enums.LLMEnums;

namespace AMG.Interfaces
{
    public interface ILLMAssistence
    {
        // ---- Any role ----
        float TaskFocus { get; set; } // 0..1, how much the agent prioritizes doing tasks
        float FixSabotageDrive { get; set; } // 0..1, how much the agent goes to fix sabotages
        float RiskTolerance { get; set; } // 0..1, low = stays in groups, avoids being alone / dead ends
        float ExploreFocus { get; set; } // 0..1, prefers rooms it has not seen recently
        float ButtonFocus { get; set; } // 0..1, chance to go press the emergency button when suspicious
        List<byte> AvoidPlayers { get; set; }
        List<(byte playerId, float priority)> FollowPlayers { get; set; } // stays close to the player
        List<(byte playerId, float priority)> ObservePlayers { get; set; } // keeps the player in sight without sticking to him
        List<byte> SuspectPlayers { get; set; } // opinion carried over from meetings
        List<byte> TrustPlayers { get; set; }
        List<SystemTypes> AvoidRooms { get; set; }
        List<SystemTypes> PatrolRooms { get; set; } // goes there and stays around
        List<(SystemTypes room, float priority)> TaskRoomPriority { get; set; }
        List<TaskTypes> ObserveVisualTasks { get; set; } // visual tasks (scan, asteroids, trash, shields, vent cleaning) to go and watch

        // ---- Impostor only ----
        float KillFocus { get; set; }
        List<(byte playerId, float priority)> KillTargets { get; set; }
        int KillWitnessTolerance { get; set; } // 0 = only kills without any witness
        float FakeTaskFocus { get; set; } // 0..1, how much time it pretends to do tasks
        float SabotageFocus { get; set; } // 0..1
        List<SystemTypes> AllowedSabotages { get; set; }
        LLMVentUsage VentUsage { get; set; } // also used by the Engineer
        float StickWithPartner { get; set; } // 0 = stays away from fellow impostors, 1 = stays close

        // ---- Specific roles ----
        List<(byte playerId, float priority)> TrackPlayers { get; set; } // Tracker
        List<(byte playerId, float priority)> InvestigatePlayers { get; set; } // Detective
        List<(byte playerId, float priority)> InvestigateBodies { get; set; } // Detective, playerId of the dead player
        List<string> DetectiveNotes { get; set; } // Detective, bodyId:Room:ImpostorType:in|by|maybe
        List<(byte playerId, float priority)> ProtectPlayers { get; set; } // Guardian Angel
        float VitalsCheckInterval { get; set; } // Scientist, seconds between tablet checks
        byte? ShiftTarget { get; set; }
        float ShiftFocus { get; set; }

        LLMAgentBrain Brain { get; }

        void Update();
        void ClampValues();
        void ResetRoundSettings();
        void OnMeetingStarted(); // expires the settings that outlived their number of meetings
        void OnSawKill(AMG.Models.Signals.KillSignal signal); // only signals the agent could see
        void OnSawVent(AMG.Models.Signals.VentSignal signal);
        string Guidance(IGuidance guidance);
    }
}