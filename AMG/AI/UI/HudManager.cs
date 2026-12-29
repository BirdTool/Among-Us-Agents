using HarmonyLib;
using UnityEngine;
using System;
using AMG.Utilities;
using AMG.AI.Mind.StructuredAgentBrain;
using System.Linq;
using AMG.AI.Services.ChatService;

namespace AMG.AI.UI
{
    [HarmonyPatch(typeof(HudManager), nameof(HudManager.Start))]
    public static class HudManagerStartPatch
    {
        public static bool IsActive => Utils.IsFreePlay;

        public static void Postfix(HudManager __instance)
        {
            if (__instance.UseButton == null) return;
            Navigation.WaypointManager.LoadWaypoints();

            GameObject buttonObj = UnityEngine.Object.Instantiate(__instance.UseButton.gameObject, __instance.UseButton.transform.parent);
            buttonObj.name = "SpawnAgentButton";

            buttonObj.transform.position = __instance.UseButton.transform.position + new Vector3(-1.5f, 0, 0);

            var actionButton = buttonObj.GetComponent<ActionButton>();
            if (actionButton != null)
            {
                UnityEngine.Object.Destroy(actionButton);
            }

            var passiveButton = buttonObj.GetComponent<PassiveButton>();
            if (passiveButton != null)
            {
                passiveButton.OnClick = new UnityEngine.UI.Button.ButtonClickedEvent();

                passiveButton.OnClick.AddListener((Action)(() =>
                {
                    LogManager.Log("[AI Agents] Botão visual clicado. Instanciando Agente...");
                    // Control.AgentManager.AddAgent(Control.AgentManager.GenerateUniqueRandomName());

                    var result = Control.AgentManager.GenerateRandomLLMAgent(AmongUs.GameOptions.RoleTypes.Scientist);
                    ChatMode.Current = Enums.ChatServiceEnums.ChatModeEnum.Llm;

                    var playerToTrack = result.brain.NearbyPlayersInVision.FirstOrDefault() ?? Utils.Players.AllAlivePlayerNotMe.FirstOrDefault();
                    result.brain.Assistence.TrackPlayers.Add((playerToTrack.PlayerId, 0.8f));

                    // Control.AgentManager.CreateTrackerAgent();
                }));
            }

            var renderer = buttonObj.GetComponent<SpriteRenderer>();
            if (renderer != null && __instance.ReportButton != null && __instance.ReportButton.graphic != null)
            {
                renderer.sprite = __instance.ReportButton.graphic.sprite;
            }

            buttonObj.SetActive(IsActive);
        }
    }
}