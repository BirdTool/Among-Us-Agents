using System.Collections.Generic;
using System.Linq;
using Cpp2IL.Core.Extensions;
using UnityEngine;

namespace AMG.Utilities
{
    public static partial class Utils
    {
        public static class Sabotages
        {
            public static bool IsReactorSabotaged(ShipStatus shipStatus)
            {
                if (IsPolusMap)
                {
                    return shipStatus.Systems[SystemTypes.Laboratory].Cast<ReactorSystemType>().IsActive;
                }

                if (IsAirshipMap)
                {
                    return shipStatus.Systems[SystemTypes.HeliSabotage].Cast<HeliSabotageSystem>().IsActive;
                }

                return shipStatus.Systems[SystemTypes.Reactor].Cast<ReactorSystemType>().IsActive;
            }

            public static bool IsOxygenSabotaged(ShipStatus shipStatus)
            {
                if (IsSkeldMap || IsMiraHQMap || IsDleksMap)
                {
                    return shipStatus.Systems[SystemTypes.LifeSupp].Cast<LifeSuppSystemType>().IsActive;
                }
                return false;
            }

            public static bool IsCommsSabotaged(ShipStatus shipStatus)
            {
                if (IsMiraHQMap || IsFungleMap)
                {
                    return shipStatus.Systems[SystemTypes.Comms].Cast<HqHudSystemType>().IsActive;
                }

                return shipStatus.Systems[SystemTypes.Comms].Cast<HudOverrideSystemType>().IsActive;
            }

            public static bool IsElectricalSabotaged(ShipStatus shipStatus)
            {
                if (!IsFungleMap && !IsPolusMap)
                {
                    return shipStatus.Systems[SystemTypes.Electrical].Cast<SwitchSystem>().IsActive;
                }
                return false;
            }

            public static int SabotagesCount(ShipStatus shipStatus)
            {
                int count = 0;
                if (IsReactorSabotaged(shipStatus)) count++;
                if (IsOxygenSabotaged(shipStatus)) count++;
                if (IsCommsSabotaged(shipStatus)) count++;
                if (IsElectricalSabotaged(shipStatus)) count++;
                return count;
            }

            public static void RepairSabotages(ShipStatus shipStatus)
            {
                if (IsReactorSabotaged(shipStatus)) shipStatus.RpcUpdateSystem(SystemTypes.Reactor, (byte)16);
                if (IsOxygenSabotaged(shipStatus)) shipStatus.RpcUpdateSystem(SystemTypes.LifeSupp, (byte)16);
                RepairComms(shipStatus);
                if (IsElectricalSabotaged(shipStatus)) RepairLights(shipStatus);
            }

            public static void RepairComms(ShipStatus shipStatus)
            {
                if (shipStatus == null || !IsCommsSabotaged(shipStatus)) return;
                shipStatus.RpcUpdateSystem(SystemTypes.Comms, (byte)16);
            }

            public static void RepairLights(ShipStatus shipStatus)
            {
                if (IsPolusMap || IsFungleMap) return;

                var elecSys = shipStatus.Systems[SystemTypes.Electrical].Cast<SwitchSystem>();

                for (var i = 0; i < 5; i++)
                {
                    var switchMask = 1 << (i & 0x1F);

                    if ((elecSys.ActualSwitches & switchMask) != (elecSys.ExpectedSwitches & switchMask))
                    {
                        shipStatus.RpcUpdateSystem(SystemTypes.Electrical, (byte)i);
                    }
                }
            }

            public static bool IsPlayerOccupyingLocation(Vector2 location, float threshold = 0.6f)
            {
                foreach (var player in PlayerControl.AllPlayerControls)
                {
                    if (player == null || player.Data == null || player.Data.IsDead) continue;

                    // Skip our agents, since their state is already managed by the AI logic
                    if (player.GetComponent<AMG.AI.Control.AgentController.AgentController>() != null) continue;

                    if (Vector2.Distance(player.transform.position, location) <= threshold)
                    {
                        return true;
                    }
                }
                return false;
            }

            public static void FixO2Console(ShipStatus shipStatus, int consoleId)
            {
                if (shipStatus == null || !IsOxygenSabotaged(shipStatus)) return;
                shipStatus.RpcUpdateSystem(SystemTypes.LifeSupp, (byte)(LifeSuppSystemType.AddUserOp | consoleId));
            }

            public static bool IsO2ConsoleDone(ShipStatus shipStatus, int consoleId)
            {
                if (shipStatus == null || !IsOxygenSabotaged(shipStatus)) return false;
                return shipStatus.Systems[SystemTypes.LifeSupp].Cast<LifeSuppSystemType>().GetConsoleComplete(consoleId);
            }

            public static void StartHoldingReactor(ShipStatus shipStatus, int consoleId)
            {
                if (shipStatus == null || !IsReactorSabotaged(shipStatus)) return;
                shipStatus.RpcUpdateSystem(SystemTypes.Reactor, (byte)(ReactorSystemType.AddUserOp | consoleId));
            }

            public static void StopHoldingReactor(ShipStatus shipStatus, int consoleId)
            {
                if (shipStatus == null || !IsReactorSabotaged(shipStatus)) return;
                shipStatus.RpcUpdateSystem(SystemTypes.Reactor, (byte)(ReactorSystemType.RemoveUserOp | consoleId));
            }

            public static bool IsReactorConsoleHeld(ShipStatus shipStatus, int consoleId)
            {
                if (shipStatus == null || !IsReactorSabotaged(shipStatus)) return false;
                return shipStatus.Systems[SystemTypes.Reactor].Cast<ReactorSystemType>().GetConsoleComplete(consoleId);
            }

            public static bool IsDoorClosed(SystemTypes room)
            {
                if (!Utils.IsSkeldMap) throw new System.Exception("Error: This method should only be called on The Skeld map.");

                var doors = GetDoorsInRoom(room);

                return doors.All(d => !d.IsOpen);
            }

            public static List<OpenableDoor> GetDoorsInRoom(SystemTypes room)
            {
                if (!Utils.IsShip || ShipStatus.Instance.AllDoors.Count <= 0) return [];

                return [.. ShipStatus.Instance.AllDoors.Where(d => d.Room == room)];
            }
        }
    }
}
