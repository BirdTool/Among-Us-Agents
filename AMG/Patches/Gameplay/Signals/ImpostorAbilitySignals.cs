using System.Collections.Generic;
using System.Linq;
using HarmonyLib;

namespace AMG.Patches.Gameplay.Signals
{
    [HarmonyPatch]
    public static class ImpostorAbilitySignals
    {
        private static readonly Dictionary<byte, byte> _shapeshiftTargets = [];

        [HarmonyPatch(typeof(PlayerControl), nameof(PlayerControl.Shapeshift))]
        [HarmonyPostfix]
        public static void Shapeshift(PlayerControl __instance, PlayerControl targetPlayer)
        {
            var undid = __instance.Data.PlayerId == targetPlayer.PlayerId;

            // var originalPlayer = AMGPlayers.GetPlayer(__instance.PlayerId);
            // var targetPlayerData = AMGPlayers.GetPlayer(targetPlayer.PlayerId);

            if (!undid)
            {
                _shapeshiftTargets.Add(__instance.PlayerId, targetPlayer.PlayerId);
            }
            else
            {
                _shapeshiftTargets.Remove(__instance.PlayerId);
            }
        }

        public static bool HasPlayerShapeshiftered(byte playerId)
        {
            return _shapeshiftTargets.ContainsKey(playerId);
        }

        public static bool HasPlayerBeenTargetOfShapeshifter(byte playerId)
        {
            return _shapeshiftTargets.ContainsValue(playerId);
        }

        public static byte GetPlayerShapeshiftTarget(byte playerId)
        {
            return _shapeshiftTargets[playerId];
        }

        // idk why i'm naming ts hunter
        public static byte GetPlayerShapeshiftHunter(byte playerId)
        {
            return _shapeshiftTargets.FirstOrDefault(x => x.Value == playerId).Key;
        }
    }
}