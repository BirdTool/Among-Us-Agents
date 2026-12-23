using AMG.Enums.AgentEnums;
using AMG.Interfaces;
using AMG.Utilities;

namespace AMG.Sabotage
{
    public static class SabotageManager
    {
        public static void CheckSabotageStateChange()
        {
            var active = GetActiveManualSabotage();

            if (active != null && Utils.CurrentSabotage != null && active.GetType() != Utils.CurrentSabotage.GetType())
            {
                Utils.CurrentSabotage = null;
                Utils.OnSabotageEnded?.Invoke();
            }

            if (active != null && Utils.CurrentSabotage == null)
            {
                Utils.CurrentSabotage = active;
                Utils.OnSabotageStarted?.Invoke(active);
            }
            else if (active == null && Utils.CurrentSabotage != null)
            {
                Utils.CurrentSabotage = null;
                Utils.OnSabotageEnded?.Invoke();
            }
        }

        public static ISabotage GetActiveManualSabotage()
        {
            var ship = ShipStatus.Instance;
            if (ship == null) return null;

            if (Utils.Sabotages.SabotagesCount(ship) >= 2)
            {
                // There's a hacker among us: full repair is the intended behavior here
                Utils.Sabotages.RepairSabotages(ship);
                return null;
            }

            var map = (MapNames)Utils.GetCurrentMapID();

            return map switch
            {
                MapNames.Skeld => SkeldSabotageHandler(ship),
                _ => null,
            };
        }

        private static ISabotage SkeldSabotageHandler(ShipStatus ship)
        {
            if (Utils.Sabotages.IsReactorSabotaged(ship)) return new SkeldReactorSabotage();
            if (Utils.Sabotages.IsOxygenSabotaged(ship)) return new SkeldO2Sabotage();
            if (Utils.Sabotages.IsElectricalSabotaged(ship)) return new SkeldLightsSabotage();
            if (Utils.Sabotages.IsCommsSabotaged(ship)) return new SkeldCommsSabotage();
            return null;
        }
    }
}
