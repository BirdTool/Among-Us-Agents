using AMG.AI.Navigation;
using AMG.Interfaces;
using System.Collections.Generic;

namespace AMG.Sabotage
{
    public abstract class ConsoleSabotageStep(List<Waypoint> locations) : SabotageStep
    {
        public override List<Waypoint> Locations { get; } = locations;
    }
}
