using System.Collections.Generic;
using System.Linq;
using AMG.AI.Mind;
using AMG.AI.Mind.LLMAgentBrain;
using AMG.AI.Mind.MapTrackerBrain;
using AMG.AI.Mind.StructuredAgentBrain;
using AMG.AI.Tools;
using AMG.Utilities;
using AmongUs.GameOptions;
using InnerNet;
using UnityEngine;

namespace AMG.AI.Control
{
    public static class AgentManager
    {
        public static readonly List<AgentListData> Agents = [];
        public static bool RecycleDummies = true;
        public static bool WillBeImpostor = false;

        private static readonly List<string> FirstNames =
        [
            "James", "John", "Robert", "Michael", "William", "David", "Richard", "Joseph",
            "Charles", "Thomas", "Mary", "Patricia", "Jennifer", "Linda", "Elizabeth",
            "Barbara", "Susan", "Jessica", "Sarah", "Karen", "Crewmate", "Impostor",
            "Cristiano", "Luna", "Luar", "Lua", "Léo", "Leonardo", "Cassilhas"
        ];

        private static readonly List<string> Surnames =
        [
            "Smith", "Johnson", "Williams", "Brown", "Jones", "Garcia", "Miller", "Davis",
            "Rodriguez", "Martinez", "Carsion", "Doe", "Silva", "Santos", "Oliveira", "Toretto",
            "Santos", "Máfia", "Giuseppe", "Morteiro", "Besta", "Gigante", "Giant", "Sol"
        ];

        public static void AddAgent(PlayerControl agent, AgentData data)
        {
            if (Agents.Any(x => x.Control == agent)) return;
            Agents.Add(new AgentListData
            {
                Control = agent,
                Data = data
            });
        }

        public static void AddAgent(string name)
        {
            CreateAgentInternalOld(name, false);
        }

        public static (PlayerControl player, StructuredAgentBrain brain) GenerateRandomAgent()
        {
            string randomName = GenerateUniqueRandomName();
            return CreateAgentInternalOld(randomName, true);
        }

        public static (PlayerControl player, LLMAgentBrain brain) GenerateRandomLLMAgent()
        {
            string randomName = GenerateUniqueRandomName();
            return CreateLLMAgentBrainInternal(randomName, true);
        }

        private static PlayerControl CreateAgentInternalComponent(string name, bool randomizeCosmetics)
        {
            if (AmongUsClient.Instance == null || AmongUsClient.Instance.PlayerPrefab == null) return null;

            PlayerControl agentComponent = null;

            if (RecycleDummies)
            {
                foreach (PlayerControl player in PlayerControl.AllPlayerControls)
                {
                    if (!player.isDummy) continue;

                    if (Agents.Any(a => a.Control == player)) continue;

                    agentComponent = player;
                    break;
                }
            }

            bool isRecycled = agentComponent != null;
            if (!isRecycled)
            {
                agentComponent = Object.Instantiate(AmongUsClient.Instance.PlayerPrefab);
                agentComponent.PlayerId = (byte)(100 + Agents.Count);
                agentComponent.NetId = (uint)(100 + Agents.Count);

                ClientData localClient = AmongUsClient.Instance.GetClient(AmongUsClient.Instance.ClientId);
                if (localClient != null)
                    GameData.Instance.AddPlayer(agentComponent, localClient);
            }

            agentComponent.isDummy = false;

            if (agentComponent.myTasks == null)
                agentComponent.myTasks = new Il2CppSystem.Collections.Generic.List<PlayerTask>();

            var playerInfo = GameData.Instance.GetPlayerById(agentComponent.PlayerId);

            if (playerInfo != null)
            {
                playerInfo.PlayerName = name;

                if (randomizeCosmetics)
                {
                    byte randomColor = (byte)Utils.GetRandomInt(0, 17);
                    playerInfo.DefaultOutfit.ColorId = randomColor;

                    playerInfo.Object.RpcSetColor(randomColor);

                    string randomHat = GetRandomHat();
                    playerInfo.DefaultOutfit.HatId = randomHat;
                    playerInfo.Object.RpcSetHat(randomHat);

                    string randomSkin = GetRandomSkin();
                    playerInfo.DefaultOutfit.SkinId = randomSkin;
                    playerInfo.Object.RpcSetSkin(randomSkin);

                    string randomVisor = GetRandomVisor();
                    playerInfo.DefaultOutfit.VisorId = randomVisor;
                    playerInfo.Object.RpcSetVisor(randomVisor);
                }
                else
                {
                    playerInfo.DefaultOutfit.ColorId = 1;
                    playerInfo.Object.RpcSetColor(1);
                }
            }

            if (WillBeImpostor)
                agentComponent.RpcSetRole(RoleTypes.Impostor);
            else
                agentComponent.RpcSetRole(RoleTypes.Crewmate);

            AMGPlayers.Register(agentComponent);

            var pInfo = GameData.Instance?.GetPlayerById(agentComponent.PlayerId);
            LogManager.LogDebug($"[AgentCreate] Bot PlayerId={agentComponent.PlayerId}, IsRecycled={isRecycled}, IsImpostor={pInfo?.Role?.IsImpostor}");

            if (PlayerControl.LocalPlayer != null)
            {
                Vector3 currentPos = PlayerControl.LocalPlayer.transform.position;
                agentComponent.transform.position = currentPos;
                agentComponent.NetTransform?.SnapTo(currentPos);
            }

            agentComponent.SetColor(playerInfo.DefaultOutfit.ColorId);

            return agentComponent;
        }

        private static (PlayerControl player, StructuredAgentBrain brain) CreateAgentInternalOld(string name, bool randomizeCosmetics)
        {
            PlayerControl agentComponent = CreateAgentInternalComponent(name, randomizeCosmetics);

            AgentData agentData = new() { Name = name };
            AddAgent(agentComponent, agentData);
            agentComponent.gameObject.AddComponent<StructuredAgentBrain>();
            var brain = agentComponent.gameObject.GetComponent<StructuredAgentBrain>();

            TaskAssignment.AssignTasks(agentComponent);
            brain.MapArtificialTasks();
            brain.MapGameTasksToAILogic();
            brain.Level = 4;

            LogManager.Log($"[AI Agents] Agent '{name}' is ready!");
            return (agentComponent, brain);
        }

        private static (PlayerControl player, LLMAgentBrain brain) CreateLLMAgentBrainInternal(string name, bool randomizeCosmetics)
        {
            PlayerControl agentComponent = CreateAgentInternalComponent(name, randomizeCosmetics);

            AgentData agentData = new() { Name = name };
            AddAgent(agentComponent, agentData);
            agentComponent.gameObject.AddComponent<LLMAgentBrain>();
            var brain = agentComponent.gameObject.GetComponent<LLMAgentBrain>();

            TaskAssignment.AssignTasks(agentComponent);
            brain.MapArtificialTasks();
            brain.MapGameTasksToAILogic();

            LogManager.Log($"[AI Agents] Agent '{name}' is ready!");
            return (agentComponent, brain);
        }

        public static void ClearAllAgents()
        {
            foreach (var agent in Agents)
            {
                if (agent.Control != null && agent.Control.gameObject != null)
                {
                    Object.Destroy(agent.Control.gameObject);
                }
            }

            Agents.Clear();
            LogManager.Log("[AI Agents] All agents have been deleted.");
        }

        public static string GenerateUniqueRandomName()
        {
            string firstName = FirstNames[Utils.GetRandomInt(0, FirstNames.Count - 1)];
            string surname = Surnames[Utils.GetRandomInt(0, Surnames.Count - 1)];
            string baseName = $"{firstName} {surname}";

            string finalName = baseName;
            int repetitionCount = 1;

            while (Agents.Any(a => a.Data != null && a.Data.Name == finalName))
            {
                finalName = $"{baseName} {repetitionCount}";
                repetitionCount++;
            }

            return finalName;
        }

        public static AgentData GetAgentData(PlayerControl agent)
        {
            var agentInfo = Agents.FirstOrDefault(x => x.Control == agent);
            return agentInfo?.Data;
        }

        public static AgentData GetAgentData(byte id)
        {
            var agentInfo = Agents.FirstOrDefault(x => x.Control.PlayerId == id);
            return agentInfo?.Data;
        }

        public static string GetRandomHat()
        {
            if (HatManager.Instance == null || HatManager.Instance.AllHats == null) return "";

            var allHatsArray = HatManager.Instance.AllHats.TryCast<Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppReferenceArray<HatData>>();
            if (allHatsArray != null)
            {
                if (allHatsArray.Length == 0) return "";
                return allHatsArray[Utils.GetRandomInt(0, allHatsArray.Length - 1)].name;
            }

            var allHatsList = HatManager.Instance.AllHats.TryCast<Il2CppSystem.Collections.Generic.List<HatData>>();
            if (allHatsList != null)
            {
                if (allHatsList.Count == 0) return "";
                return allHatsList[Utils.GetRandomInt(0, allHatsList.Count - 1)].name;
            }

            return "";
        }

        public static string GetRandomSkin()
        {
            if (HatManager.Instance == null || HatManager.Instance.AllSkins == null) return "";

            var allSkinsArray = HatManager.Instance.AllSkins.TryCast<Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppReferenceArray<SkinData>>();
            if (allSkinsArray != null)
            {
                if (allSkinsArray.Length == 0) return "";
                return allSkinsArray[Utils.GetRandomInt(0, allSkinsArray.Length - 1)].name;
            }

            var allSkinsList = HatManager.Instance.AllSkins.TryCast<Il2CppSystem.Collections.Generic.List<SkinData>>();
            if (allSkinsList != null)
            {
                if (allSkinsList.Count == 0) return "";
                return allSkinsList[Utils.GetRandomInt(0, allSkinsList.Count - 1)].name;
            }

            return "";
        }

        public static string GetRandomVisor()
        {
            if (HatManager.Instance == null || HatManager.Instance.AllVisors == null) return "";

            var allVisorsArray = HatManager.Instance.AllVisors.TryCast<Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppReferenceArray<VisorData>>();
            if (allVisorsArray != null)
            {
                if (allVisorsArray.Length == 0) return "";
                return allVisorsArray[Utils.GetRandomInt(0, allVisorsArray.Length - 1)].name;
            }

            var allVisorsList = HatManager.Instance.AllVisors.TryCast<Il2CppSystem.Collections.Generic.List<VisorData>>();
            if (allVisorsList != null)
            {
                if (allVisorsList.Count == 0) return "";
                return allVisorsList[Utils.GetRandomInt(0, allVisorsList.Count - 1)].name;
            }

            return "";
        }

        public static void CreateTrackerAgent()
        {
            if (AmongUsClient.Instance == null || AmongUsClient.Instance.PlayerPrefab == null) return;

            PlayerControl agentComponent = null;

            if (RecycleDummies)
            {
                foreach (PlayerControl player in PlayerControl.AllPlayerControls)
                {
                    if (!player.isDummy) continue;

                    if (Agents.Any(a => a.Control == player)) continue;

                    agentComponent = player;
                    break;
                }
            }

            bool isRecycled = agentComponent != null;
            if (!isRecycled)
            {
                agentComponent = Object.Instantiate(AmongUsClient.Instance.PlayerPrefab);
                agentComponent.PlayerId = (byte)(100 + Agents.Count);
                agentComponent.NetId = (uint)(100 + Agents.Count);

                ClientData localClient = AmongUsClient.Instance.GetClient(AmongUsClient.Instance.ClientId);
                if (localClient != null)
                    GameData.Instance.AddPlayer(agentComponent, localClient);
            }

            if (PlayerControl.LocalPlayer != null)
            {
                Vector3 currentPos = PlayerControl.LocalPlayer.transform.position;
                agentComponent.transform.position = currentPos;
                agentComponent.NetTransform?.SnapTo(currentPos);
            }

            agentComponent.isDummy = false;
            agentComponent.gameObject.AddComponent<MapTrackerBrain>();

            AgentData agentData = new() { Name = "AI Tracker" };

            AddAgent(agentComponent, agentData);
        }
    }

    public class AgentListData
    {
        public PlayerControl Control;
        public AgentData Data;
    }
}