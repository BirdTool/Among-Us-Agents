using System;
using System.Linq;
using AMG.Utilities;
using HarmonyLib;

namespace AMG.Patches.Gameplay
{
    [HarmonyPatch]
    public static class RoomsPlayerTracker
    {
        [HarmonyPatch(typeof(PlayerPhysics), nameof(PlayerPhysics.FixedUpdate))]
        [HarmonyPostfix]
        public static void PlayerTrackerRoom(PlayerPhysics __instance)
        {
            try
            {
                if (Utils.IsMeeting || !Utils.IsShip || Utils.Round.CurrentRound == null) return;
                var player = __instance.myPlayer;
                var amgPlayer = AMGPlayers.GetPlayer(player) ?? AMGPlayers.Register(player);
                if (amgPlayer?.Player == null) return;
                var history = amgPlayer.PlayerRoomHistory;
                var lastRoom = history.LastOrDefault();

                var currentNode = amgPlayer.Player.GetTruePosition().GetClosestNode();
                var currentRoom = currentNode.Room;
                
                if (lastRoom == null || lastRoom.Room != currentRoom)
                    amgPlayer.AddRoomHistory();
            }
            catch (Exception e)
            {
                LogManager.LogError($"[RoomsPlayerTracker] Error: {e.Message}");
            }
        }
    }
}