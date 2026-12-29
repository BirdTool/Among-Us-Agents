using System;
using System.Collections.Generic;
using System.Linq;
using AMG.AI.Tools;
using AMG.Models.LLMAssistence.DecisionsHelper;
using AMG.Utilities;
using AMG.Utilities.MapUtils.TasksUtils;
using MonoMod.Utils;
using UnityEngine;

namespace AMG.Models.LLMAssistence
{
    public enum AgentDecisionType
    {
        None,
        DoTask,
        AvoidPlayer,
        AvoidRoom,
        FollowPlayer,
        PatrolRooms,
        Observe,
        FixSabotage,
        InvestigatePlayer
    }

    public partial class LLMDefaultAssistence
    {
        public float IntervalTime = 0.3f;
        public float CurrentDecisionMinimumTime = 3f;
        public float CurrentDecisionWeigh = 0.25f;

        private DefaultDecisionsHelper _decisionsHelper;
        public DefaultDecisionsHelper DecisionsHelper =>
            _decisionsHelper ??= Brain.IsImpostor ? new ImpostorDecisionsHelper() : new CrewmateDecisionsHelper();

        private AgentDecisionType _currentDecisionType = AgentDecisionType.None;
        private float _lastDecisionChangeTime = -999f;

        public ArtificialTask CurrentTargetTask { get; private set; }
        public AMGPlayerData CurrentAvoidPlayer { get; private set; }
        public SystemTypes? CurrentAvoidRoom { get; private set; }
        public AMGPlayerData CurrentFollowPlayer { get; private set; }
        public SystemTypes? CurrentPatrolRoom { get; private set; }

        private float _patrolRoomSelectedTime = -999f;

        protected virtual LlmCalculatedDecision CalculateInvestigatePlayerDecision() => null;
        protected virtual void ResetInvestigatePlayerState() { }

        private LlmCalculatedDecision TryCalculateDecision(Func<LlmCalculatedDecision> func)
        {
            try { return func(); }
            catch (Exception e) 
            {
                LogManager.LogError($"[LLM-Assistence]: Error calculating decision: {e.Message}");
                e.LogDetailed("[LLM-Assistence]: ");
                return null;
            }
        }

        public LlmCalculatedDecision CalculateDecision()
        {
            var candidates = new List<(AgentDecisionType type, LlmCalculatedDecision decision)>();

            var taskDecision = TryCalculateDecision(CalculateDoTaskDecision);
            if (taskDecision != null)
                candidates.Add((AgentDecisionType.DoTask, taskDecision));

            var avoidPlayerDecision = TryCalculateDecision(CalculateAvoidPlayerDecision);
            if (avoidPlayerDecision != null)
                candidates.Add((AgentDecisionType.AvoidPlayer, avoidPlayerDecision));

            var avoidRoomDecision = TryCalculateDecision(CalculateAvoidRoomDecision);
            if (avoidRoomDecision != null)
                candidates.Add((AgentDecisionType.AvoidRoom, avoidRoomDecision));

            var followPlayerDecision = TryCalculateDecision(CalculateFollowPlayerDecision);
            if (followPlayerDecision != null)
                candidates.Add((AgentDecisionType.FollowPlayer, followPlayerDecision));

            var patrolRoomsDecision = TryCalculateDecision(CalculatePatrolRoomsDecision);
            if (patrolRoomsDecision != null)
                candidates.Add((AgentDecisionType.PatrolRooms, patrolRoomsDecision));

            var observeDecision = TryCalculateDecision(CalculateObserveDecision);
            if (observeDecision != null)
                candidates.Add((AgentDecisionType.Observe, observeDecision));

            var fixSabotageDecision = TryCalculateDecision(CalculateFixSabotageDecision);
            if (fixSabotageDecision != null)
                candidates.Add((AgentDecisionType.FixSabotage, fixSabotageDecision));

            var investigateDecision = TryCalculateDecision(CalculateInvestigatePlayerDecision);
            if (investigateDecision != null)
                candidates.Add((AgentDecisionType.InvestigatePlayer, investigateDecision));

            if (candidates.Count == 0)
            {
                if (_currentDecisionType != AgentDecisionType.None)
                {
                    Brain.AddTemporaryNameTag(DefaultTags.LLMDebugTags.DecisionChanged(_currentDecisionType, AgentDecisionType.None), 4f);
                    _currentDecisionType = AgentDecisionType.None;
                    _lastDecisionChangeTime = Time.time;
                }
                Brain.ReplaceNameTag(DefaultTags.LLMDebugTags.ActiveDecision(AgentDecisionType.None, 0f));
                if (!Brain.IsDoingTask)
                    Brain.ReplaceNameTag(DefaultTags.LLMDebugTags.DecisionState(AgentDecisionType.None));
                return null;
            }

            var (type, decision) = candidates.OrderByDescending(c => c.decision.Score).First();

            if (type != _currentDecisionType)
            {
                Brain.AddTemporaryNameTag(DefaultTags.LLMDebugTags.DecisionChanged(_currentDecisionType, type), 4f);
                Action reset = _currentDecisionType switch
                {
                    AgentDecisionType.DoTask => ResetTaskActionState,
                    AgentDecisionType.AvoidPlayer => ResetAvoidPlayerState,
                    AgentDecisionType.AvoidRoom => ResetAvoidRoomState,
                    AgentDecisionType.FollowPlayer => ResetFollowPlayerState,
                    AgentDecisionType.PatrolRooms => ResetPatrolRoomsState,
                    AgentDecisionType.FixSabotage => ResetFixSabotageState,
                    AgentDecisionType.InvestigatePlayer => ResetInvestigatePlayerState,
                    _ => null
                };
                
                reset?.Invoke();

                _currentDecisionType = type;
                _lastDecisionChangeTime = Time.time;
            }

            Brain.ReplaceNameTag(DefaultTags.LLMDebugTags.ActiveDecision(type, decision.Score));
            if (!Brain.IsDoingTask)
                Brain.ReplaceNameTag(DefaultTags.LLMDebugTags.DecisionState(type));

            return decision;
        }
    }

    public class LlmCalculatedDecision(AgentDecisionType type, Func<bool> decision, float score)
    {
        public AgentDecisionType Type { get; } = type;
        public Func<bool> Decision { get; } = decision;
        public float Score { get; } = score;
    }
}
