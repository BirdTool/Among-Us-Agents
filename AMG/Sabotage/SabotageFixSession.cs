using AMG.AI.Control.AgentController;
using AMG.AI.Tools;
using AMG.Interfaces;
using AMG.Utilities;

namespace AMG.Sabotage
{
    public enum SabotageFixStatus
    {
        Idle, // Nothing to do (no step, or the agent is not at the console)
        Working, // Reaction/fix timer running.
        Holding, // Console is being held (reactor); keep the agent there.
        Finished, // Fix was sent. Nothing more to hold.
        Obsolete // Step no longer needs us: done by someone else, sabotage over, meeting, dead.
    }

    // Shared by every brain: runs the timer, sends the real update to the game and
    // keeps/release the hold on reactor scanners.
    public sealed class SabotageFixSession
    {
        private readonly CooldownTimer _timer = new();
        private SabotageStep _step;
        private SabotageStep _held;

        public bool IsActive => _held != null || _timer.IsStarted;
        public bool IsHolding => _held != null;

        public SabotageFixStatus Tick(AgentController agent, SabotageStep step, bool inRange, float reactionDelay)
        {
            if (step == null) { Release(agent); return SabotageFixStatus.Idle; }

            if (agent.IsDead || Utils.IsMeeting || Utils.IsExiling || !Utils.IsAnySabotageActive)
            {
                Release(agent);
                return SabotageFixStatus.Obsolete;
            }

            if (!inRange)
            {
                Release(agent);
                return SabotageFixStatus.Idle;
            }

            if (_held != null)
            {
                if (ReferenceEquals(_held, step)) return SabotageFixStatus.Holding;
                Release(agent);
            }

            if (!ReferenceEquals(_step, step))
            {
                _timer.Stop();
                _step = step;
            }

            if (step.IsCompleted)
            {
                Release(agent);
                return SabotageFixStatus.Obsolete;
            }

            if (!_timer.IsStarted)
            {
                _timer.StartDelay(step.TimeToFix + reactionDelay);
                return SabotageFixStatus.Working;
            }

            if (!_timer.Consume()) return SabotageFixStatus.Working;

            step.CompleteStep(agent);
            _timer.Stop();

            if (step.RequiresHolding)
            {
                _held = step;
                return SabotageFixStatus.Holding;
            }

            _step = null;
            return SabotageFixStatus.Finished;
        }

        // Stops the timer and lets go of the console if it was held.
        public void Release(AgentController agent)
        {
            _timer.Stop();
            _step = null;

            if (_held == null) return;

            var held = _held;
            _held = null;
            held.ReleaseStep(agent);
        }
    }
}
