using System;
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

        private static readonly List<string> SoloNames =
[
    "Nyx", "Vex", "Zyph", "Kael", "Riven", "Orbis", "Flux", "Cipher",
    "Echo", "Glitch", "Pulse", "Hex", "Vector", "Pixel", "Proxy",

    "Quark", "Nebula", "Orbit", "Comet", "Zenith", "Apex", "Quasar", "Astral",
    "Vortex", "Frost", "Ember", "Storm", "Drift", "Blaze", "Spark",

    "Noob", "Clutch", "Buff", "Nerf", "Ping", "Respawn", "Spawn", "Loot",
    "Crit", "AFK", "Combo", "Camper", "Carry", "Smurf", "Turbo",

    "Raven", "Viper", "Lynx", "Cobra", "Falcon", "Puma", "Hawk", "Wolf",
    "Fox", "Panda", "Otter", "Squid", "Crow", "Moth", "Toad",

    "Waffle", "Noodle", "Toast", "Biscuit", "Taco", "Pickle", "Nacho", "Donut",
    "Mochi", "Bean", "Spud", "Pretzel", "Crouton", "Muffin", "Pebble",

    "Rogue", "Ghost", "Phantom", "Wraith", "Nomad", "Jester", "Bandit", "Knight",
    "Shaman", "Reaper", "Sniper", "Raptor", "Titan", "Golem", "Mirage"
];

        private static readonly List<string> Prefixes =
        [
            "Dark", "Night", "Void", "Shadow", "Dusk", "Grim", "Haze", "Ash",
    "Noir", "Lunar", "Solar", "Star", "Astro", "Mist",

    "Swift", "Rapid", "Hyper", "Ultra", "Mega", "Turbo", "Iron", "Steel",
    "Sharp", "Fierce", "Wild", "Prime", "Alpha", "Omega",

    "Frost", "Ice", "Fire", "Volt", "Neon", "Cyan", "Red", "Blue",
    "Gold", "Jade", "Mint", "Sky", "Rust", "Moss",

    "Zero", "Lag", "Low", "High", "Lazy", "Sleepy", "Tiny", "Big",
    "Lost", "Calm", "Mad", "Odd", "Sly", "Shy",

    "Cyber", "Byte", "Bit", "Proto", "Retro", "Meta", "Mono", "Nano",
    "Raw", "Pure", "Soft", "Cold", "Warm", "Mute"
        ];

        private static readonly List<string> Suffixes =
        [
            "Wolf", "Fox", "Hawk", "Crow", "Bear", "Lynx", "Cat", "Owl",
    "Shark", "Tiger", "Duck", "Frog", "Crab", "Moth",

    "Grid", "Core", "Node", "Bot", "Ping", "Tick", "Frag", "Crit",
    "Aim", "Dash", "Drop", "Loop", "Mode", "Code",

    "Blade", "Claw", "Fang", "Wing", "Bolt", "Fist", "Mage", "Sage",
    "Monk", "Chef", "Bard", "Pilot", "Scout", "Guard",

    "Spark", "Flare", "Drift", "Wave", "Storm", "Dust", "Leaf", "Stone",
    "Peak", "Vale", "Beam", "Glow", "Orb", "Ray",

    "Bean", "Toast", "Taco", "Chip", "Jam", "Soup", "Bun", "Pie",
    "Cake", "Crumb", "Plum", "Pear", "Bite", "Snack"
        ];

        // Pools em PT-BR separados para evitar misturas estranhas entre idiomas
        private static readonly List<string> SoloNamesPT =
        [
            "Luar", "Lua", "Sol", "Sombra", "Brisa", "Neblina", "Centelha", "Faísca",
    "Cometa", "Fumaça", "Morteiro", "Besta", "Gigante", "Torrada", "Biscoito",
    "Pipoca", "Batata", "Pastel", "Coxinha", "Paçoca", "Pudim", "Churro",
    "Corvo", "Lobo", "Raposa", "Gato", "Coruja", "Tubarão", "Pato", "Calango"
        ];

        private static readonly List<string> NounsPT =
        [
            "Lobo", "Corvo", "Gato", "Pato", "Sapo", "Tatu", "Urso",
    "Tigre", "Galo", "Bode", "Peixe", "Polvo", "Lagarto", "Calango",
    "Pombo", "Tucano", "Morteiro", "Escudo", "Machado", "Taco", "Bolo",
    "Pão", "Biscoito", "Pastel", "Pudim", "Suco", "Café", "Chá",
    "Queijo", "Milho", "Cacto", "Vento", "Raio", "Gelo", "Cometa"
        ];

        private static readonly List<string> ModifiersPT =
        [
            "Frio", "Brabo", "Calmo", "Lento", "Rápido", "Mudo", "Solto",
    "Oculto", "Cinza", "Azul", "Verde", "Roxo", "Preto", "Dourado",
    "Prata", "Afiado", "Leve", "Pesado", "Tímido", "Esperto", "Cansado",
    "Sortudo", "Perdido", "Firme", "Bruto", "Seco", "Torto", "Manco",
    "Veloz", "Doce", "Salgado", "Quente", "Fresco", "Forte", "Místico"
        ];

        private static readonly List<string> NumericSuffixes =
        [
            "0", "3", "4", "7", "9", "10", "12", "13", "21", "23",
    "24", "42", "64", "77", "88", "99", "01", "04", "07", "09"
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

        public static (PlayerControl player, LLMAgentBrain brain) GenerateRandomLLMAgent(AmongUs.GameOptions.RoleTypes role = AmongUs.GameOptions.RoleTypes.Crewmate)
        {
            string randomName = GenerateUniqueRandomName();
            return CreateLLMAgentBrainInternal(randomName, true, role);
        }

        private static PlayerControl CreateAgentInternalComponent(string name, bool randomizeCosmetics, AmongUs.GameOptions.RoleTypes role = AmongUs.GameOptions.RoleTypes.Crewmate)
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
                agentComponent = UnityEngine.Object.Instantiate(AmongUsClient.Instance.PlayerPrefab);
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
                agentComponent.RpcSetRole(role);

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

        private static (PlayerControl player, LLMAgentBrain brain) CreateLLMAgentBrainInternal(string name, bool randomizeCosmetics, AmongUs.GameOptions.RoleTypes role = AmongUs.GameOptions.RoleTypes.Crewmate)
        {
            PlayerControl agentComponent = CreateAgentInternalComponent(name, randomizeCosmetics, role);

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
                    UnityEngine.Object.Destroy(agent.Control.gameObject);
                }
            }

            Agents.Clear();
            LogManager.Log("[AI Agents] All agents have been deleted.");
        }

        private static string Pick(List<string> list) => list[Utils.GetRandomInt(0, list.Count - 1)];

        private static bool IsNameTaken(string name) =>
            Agents.Any(a => a.Data != null && string.Equals(a.Data.Name, name, StringComparison.OrdinalIgnoreCase));

        private static string JoinParts(string first, string second)
        {
            int style = Utils.GetRandomInt(0, 19);
            if (style < 10) return $"{first}{second}";
            if (style < 17) return $"{first} {second}";
            return $"{first}_{second}";
        }

        private static string BuildRandomName()
        {
            int pattern = Utils.GetRandomInt(0, 9);
            string name;

            if (pattern <= 1)
            {
                name = Pick(SoloNames);
            }
            else if (pattern <= 5)
            {
                name = JoinParts(Pick(Prefixes), Pick(Suffixes));
            }
            else if (pattern == 6)
            {
                name = Pick(SoloNamesPT);
            }
            else
            {
                name = JoinParts(Pick(NounsPT), Pick(ModifiersPT));
            }

            if (Utils.GetRandomInt(0, 4) == 0)
                name = name.ToLowerInvariant();

            if (name.Length <= 8 && Utils.GetRandomInt(0, 3) == 0)
                name += Pick(NumericSuffixes);

            return name;
        }

        public static string GenerateUniqueRandomName()
        {
            string baseName = BuildRandomName();

            for (int attempt = 0; attempt < 15; attempt++)
            {
                if (!IsNameTaken(baseName))
                    return baseName;

                baseName = BuildRandomName();
            }

            string finalName = baseName;
            int repetitionCount = 1;

            while (IsNameTaken(finalName))
            {
                finalName = $"{baseName}{repetitionCount}";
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
                agentComponent = UnityEngine.Object.Instantiate(AmongUsClient.Instance.PlayerPrefab);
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