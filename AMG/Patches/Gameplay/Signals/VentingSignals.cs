using System.Collections.Generic;
using AMG.Models.Signals;
using AMG.Utilities;
using HarmonyLib;

namespace AMG.Patches.Gameplay.Signals
{
    [HarmonyPatch]
    public static class VentSignals
    {
        private static readonly List<byte> _playersInVent = [];

        // Forget who was in a vent (new match, or a meeting is starting).
        public static void Reset() => _playersInVent.Clear();
        
        // Personalized RPC
        [HarmonyPatch(typeof(PlayerControl), nameof(PlayerControl.FixedUpdate))]
        [HarmonyPostfix]
        public static void VentPersonalizedCall(PlayerControl __instance)
        {
            // A meeting throws everybody out of their vents: that exit is not something anyone saw.
            if (MeetingHud.Instance != null)
            {
                _playersInVent.Remove(__instance.PlayerId);
                return;
            }

            if (__instance.Data.IsDead)
                return;

            var inVent = __instance.inVent;
            var wasInVent = _playersInVent.Contains(__instance.PlayerId);

            if (inVent && !wasInVent)
            {
                SignalController.SendSignalRadiusCanSee(
                    MakeSignal(__instance, false), __instance.transform.position, __instance);
                _playersInVent.Add(__instance.PlayerId);
            }
            else if (!inVent && wasInVent)
            {
                SignalController.SendSignalRadiusCanSee(
                    MakeSignal(__instance, true), __instance.transform.position, __instance);
                _playersInVent.Remove(__instance.PlayerId);
            }
        }

        private static VentSignal MakeSignal(PlayerControl player, bool isLeaving)
        {
            bool isInvisible = IsInvisiblePhantom(player);
            var apparent = isInvisible ? null : GetDisplayedPlayer(player);
            return new VentSignal(player, isLeaving, apparent, player.transform.position, isInvisible);
        }

        private static bool IsInvisiblePhantom(PlayerControl player)
            => player.Data?.Role is PhantomRole phantom && phantom.isInvisible;

        private static PlayerControl GetDisplayedPlayer(PlayerControl player)
        {
            if (player.CurrentOutfitType != PlayerOutfitType.Shapeshifted) return player;

            string shownName = player.CurrentOutfit?.PlayerName;
            foreach (var other in PlayerControl.AllPlayerControls)
            {
                if (other == null || other == player || other.Data == null) continue;
                if (other.Data.PlayerName == shownName) return other;
            }

            LogManager.LogWarning($"[VentSignal] #{player.PlayerId} vented while shapeshifted as \"{shownName}\", but no player has that name.");
            return null;
        }
    }
}
