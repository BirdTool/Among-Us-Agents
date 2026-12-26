using AMG.Utilities;
using HarmonyLib;
using UnityEngine;

namespace AMG.Patches.RoundPatches
{
    [HarmonyPatch]
    public static class KillPatches
    {
        [HarmonyPatch(typeof(PlayerControl), nameof(PlayerControl.MurderPlayer))]
        [HarmonyPostfix]
        private static void MurderPlayer_Postfix(PlayerControl __instance, PlayerControl target, MurderResultFlags resultFlags)
        {
            if (target == null || target.Data == null) return;
            if ((resultFlags & MurderResultFlags.FailedProtected) != 0) return;
            if ((resultFlags & MurderResultFlags.Succeeded) == 0 || !target.Data.IsDead) return;

            var isViper = __instance.Data.Role.Role == AmongUs.GameOptions.RoleTypes.Viper;
            Utils.Round.AddDeadBody(new RoundDeadBody
            {
                PlayerId = target.PlayerId,
                TimeOfDeath = Time.time,
                Position = target.transform.position,
                IsViper = isViper,
                DiedDuringMeeting = PostMeetingGrace.IsBusy
            });
        }
    }
}
