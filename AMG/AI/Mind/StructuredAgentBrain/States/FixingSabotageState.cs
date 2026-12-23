using AMG.Enums.AgentEnums;
using AMG.Sabotage;
using AMG.Utilities;

namespace AMG.AI.Mind.StructuredAgentBrain
{
    public partial class StructuredAgentBrain
    {
        private readonly SabotageFixSession sabotageFix = new();

        private void UpdateFixingSabotage()
        {
            var step = currentSabotageStep;
            bool inRange = step != null && Utils.IsCloseToAnyLocation(step.Locations, WaypointPosition, 1.5f);

            var status = sabotageFix.Tick(this, step, inRange, ReactionTime);

            if (status is SabotageFixStatus.Working or SabotageFixStatus.Holding) return;

            currentSabotageStep = null;
            isGoingToFixASabotage = false;
            SetState(AgentState.Calculating);
        }
    }
}
