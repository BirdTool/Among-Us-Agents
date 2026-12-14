using AMG.AI.Navigation;
using AMG.AI.Services.ChatService;
using AMG.AI.Services.ChatService.Local;
using AMG.AI.Services.MeetingService;
using AMG.AI.Tools;
using AMG.Utilities;
using HarmonyLib;
using System.Linq;
using UnityEngine;

namespace AMG.Patches.RoundPatches
{
    [HarmonyPatch]
    public static class RoundPatches
    {
        public static float ShipStartedAt { get; private set; }

        [HarmonyPatch(typeof(ShipStatus), nameof(ShipStatus.Start))]
        [HarmonyPostfix]
        public static void ShipStatus_Start_Postfix()
        {
            Utils.Round.ClearRounds();
            Utils.Round.AddRound();
            PostMeetingGrace.Reset();
            TaskAssignment.SetCommonTask();
            ShipStartedAt = Time.time;
            AMG.Patches.Gameplay.Signals.VentSignals.Reset();
            AMG.AI.Navigation.WaypointManager.LoadWaypoints();
            // the HUD can start before the ship: its Initialize found no console. The consoles exist now.
            AMG.Utilities.MapUtils.TasksUtils.TaskConsoleRegistry.Initialize();
            Pathfinder.Initialize();
            MeetingTranscriptService.Reset();

            // the LLM agents forget the previous match (notes, team messages, what they saw)
            foreach (var brain in Utils.GetAllLlmAgentBrain())
            {
                brain._chatService?.ResetMatch();
                brain.ClearTimeline();
            }

            // roster of everybody who started this match (kept after they die / get ejected / leave)
            AMGPlayers.SetAllPlayers();
            AMG.AI.Mind.StructuredAgentBrain.VentRoleCheck.Reset();

            // new match: forget the previous one's players, then remember everybody who started this one
            if (!ChatMode.IsLlm)
            {
                ChatRoster.Reset();
                ChatParser.RememberPlayers();
            }
        }

        // developer directives only live for the match they were given in
        [HarmonyPatch(typeof(EndGameManager), nameof(EndGameManager.Start))]
        [HarmonyPostfix]
        public static void EndGameManager_Start_Postfix()
        {
            /*
            foreach (var brain in Utils.GetAllStructuredAgentBrain())
            {
                brain.LlmMeeting?.ClearDirectives();
                brain.LlmMeeting?.ClearMemory();
            }
            LlmMeetingTranscript.NewMatch();
            */
        }

        [HarmonyPatch(typeof(MeetingHud), nameof(MeetingHud.Start))]
        [HarmonyPostfix]
        public static void MeetingHud_Start_Postfix()
        {
            AMG.Patches.Gameplay.Signals.VentSignals.Reset();
            PostMeetingGrace.OnMeetingStart();
            Utils.Round.AddRound();
            AMGPlayers.BeginMeeting();
            var allStructuredBrains = Utils.GetAllStructuredAgentBrain();
            foreach (var brain in allStructuredBrains)
            {
                brain.sawABody = false;
                brain.ResetPath();
                brain.SetState(Enums.AgentEnums.AgentState.OnMeeting);
            }

            // the behaviour the LLM chose fades out as the meetings go by
            foreach (var brain in Utils.GetAllLlmAgentBrain())
                brain.Assistence?.OnMeetingStarted();

            MeetingTranscriptService.AddNewMeetingData();
        }

        // The teleport of the meeting is about to happen: from here until the positions settle, nothing seen counts.
        [HarmonyPatch(typeof(PlayerControl), nameof(PlayerControl.ReportDeadBody))]
        [HarmonyPrefix]
        public static void PlayerControl_ReportDeadBody_Prefix(NetworkedPlayerInfo target)
        {
            PostMeetingGrace.MarkReport();

            // a kill right before the report (another body was reported at the same time): that body is glitched
            var bodies = Utils.Round.CurrentRoundDeadBodies;
            if (bodies == null) return;
            foreach (var b in bodies)
                if (b != null && (target == null || b.PlayerId != target.PlayerId) && b.TimeSinceDeath <= PostMeetingGrace.SimultaneousKillSeconds)
                    b.DiedDuringMeeting = true;
        }

        [HarmonyPatch(typeof(PlayerControl), nameof(PlayerControl.ReportDeadBody))]
        [HarmonyPostfix]
        public static void PlayerControl_ReportDeadBody_Postfix(PlayerControl __instance, NetworkedPlayerInfo target)
        {
            AMG.Patches.Gameplay.Signals.VentSignals.Reset();
            // LlmMeetingContext.Capture(__instance, target);
            Utils.Round.CurrentRound?.MeetingCalledBy ??= __instance.PlayerId;
            if (target == null) return;   // emergency button: there is no body

            var body = Utils.Round.CurrentRoundDeadBodies.FirstOrDefault(x => x.PlayerId == target.PlayerId);
            if (body == null) return;
            body.TimeOfReport = Time.time;
            body.ReportedByPlayerId ??= __instance.PlayerId; // nothing set this before: every meeting looked like the button
        }
    }
}
