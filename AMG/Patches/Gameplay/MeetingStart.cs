using AMG.AI.Services.ChatService;
using AMG.AI.Services.ChatService.Local;
using AMG.AI.Services.ChatService.Local.Corpus;
using HarmonyLib;
using AMG.Utilities;
using AMG.Utilities.MapUtils;

namespace AMG.Patches.Gameplay
{
    [HarmonyPatch(typeof(MeetingHud), nameof(MeetingHud.Start))]
    public static class MeetingStart
    {
        public static void Prefix()
        {
            // LLM brains don't depend on ChatMode (the N key attaches one while the mode is still Local)
            foreach (var brain in Utils.GetAllLlmAgentBrain())
                brain._chatService?.StartMeeting();

            if (!ChatMode.IsLlm)
            {
                ClaimStore.Reset();
                ReplicatedChat.Clear();
                ChatOutbox.Clear();
                ChatCorpus.OnMeetingStart();
            }

            if (!Utils.IsFreePlay) return;
            TableSpawnLocations.MakeAllAgentsSpawnAtTable();
        }
    }
}