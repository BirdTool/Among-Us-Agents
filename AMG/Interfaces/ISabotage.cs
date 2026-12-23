using AMG.AI.Control.AgentController;
using AMG.AI.Navigation;
using System.Collections.Generic;

namespace AMG.Interfaces
{
    public interface ISabotage
    {
        bool StepComplete { get; } // true if need two players in both sides, false if one player can go to both sides complete it
        List<SabotageStep> GetSteps();
    }

    public abstract class SabotageStep
    {
        public virtual float TimeToFix { get; set; } = 2f;
        public abstract List<Waypoint> Locations { get; }

        // true when the step is "hold while someone else holds the other one" (reactor scanners).
        // The agent must stay on the console and call ReleaseStep when it leaves.
        public virtual bool RequiresHolding => false;

        // Real game state, never inferred from where players are standing.
        // Reactor: this scanner is being held right now (by anyone).
        // O2: this console was already completed. Lights/comms: the system is no longer sabotaged.
        public abstract bool IsCompleted { get; }

        // Sends the same update the vanilla minigame would send when finished.
        public abstract void CompleteStep(AgentController agent);

        // Only meaningful for RequiresHolding
        public virtual void ReleaseStep(AgentController agent) { }
    }
}
