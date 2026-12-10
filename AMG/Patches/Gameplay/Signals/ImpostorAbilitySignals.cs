using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace AMG.Patches.Gameplay.Signals
{
    [HarmonyPatch]
    public static class ImpostorAbilitySignals
    {
        // shapeshifter -> (who he copied, when he copied)
        private static readonly Dictionary<byte, (byte target, float since)> _shapeshiftTargets = [];

        [HarmonyPatch(typeof(PlayerControl), nameof(PlayerControl.Shapeshift))]
        [HarmonyPostfix]
        public static void Shapeshift(PlayerControl __instance, PlayerControl targetPlayer)
        {
            if (__instance == null || targetPlayer == null) return;

            var undid = __instance.PlayerId == targetPlayer.PlayerId;

            // Indexer instead of Add: a revert we never saw (meeting, death while disguised)
            // would leave the old entry behind and the next Add would throw.
            if (!undid) _shapeshiftTargets[__instance.PlayerId] = (targetPlayer.PlayerId, Time.time);
            else _shapeshiftTargets.Remove(__instance.PlayerId);
        }

        // Every disguise ends when a meeting starts, and nothing carries over to the next match.
        [HarmonyPatch(typeof(MeetingHud), nameof(MeetingHud.Start))]
        [HarmonyPostfix]
        public static void MeetingStart() => _shapeshiftTargets.Clear();

        [HarmonyPatch(typeof(ShipStatus), nameof(ShipStatus.Start))]
        [HarmonyPostfix]
        public static void MatchStart() => _shapeshiftTargets.Clear();

        public static bool HasPlayerShapeshiftered(byte playerId)
        {
            return _shapeshiftTargets.ContainsKey(playerId);
        }

        public static bool HasPlayerBeenTargetOfShapeshifter(byte playerId)
        {
            foreach (var (target, _) in _shapeshiftTargets.Values)
                if (target == playerId) return true;
            return false;
        }

        public static bool TryGetPlayerShapeshiftTarget(byte playerId, out byte target)
        {
            if (_shapeshiftTargets.TryGetValue(playerId, out var entry))
            {
                target = entry.target;
                return true;
            }
            target = byte.MaxValue;
            return false;
        }

        public static float? GetShapeshiftElapsed(byte playerId)
            => _shapeshiftTargets.TryGetValue(playerId, out var entry) ? Time.time - entry.since : null;

        public static bool TryGetPlayerShapeshiftHunter(byte playerId, out byte hunter)
        {
            foreach (var (shifter, entry) in _shapeshiftTargets)
            {
                if (entry.target != playerId) continue;
                hunter = shifter;
                return true;
            }
            hunter = byte.MaxValue;
            return false;
        }
    }
}
