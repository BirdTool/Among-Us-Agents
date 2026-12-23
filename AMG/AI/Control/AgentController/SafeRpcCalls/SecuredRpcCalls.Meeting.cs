using System;
using System.Linq;
using AMG.AI.Tools;
using AMG.Enums.SafeRpcEnums;
using AMG.Utilities;
using AmongUs.GameOptions;
using UnityEngine;

namespace AMG.AI.Control.AgentController
{
    public partial class AgentController
    {
        protected float _lastMessage = 0;

        // A client only learns about its own vote when the host syncs it back, so DidVote can stay false for a moment.
        private MeetingHud _voteSentFor;

        // True once this agent sent its vote RPC in the current meeting (also for skip votes, which DidVote misses).
        public bool HasVotedThisMeeting => MeetingHud.Instance != null && _voteSentFor == MeetingHud.Instance;

        public VoteRpcEnums SafeVoteNotExecute(byte? targetId)
        {
            byte playerId = targetId ?? Utils.SkipVotePlayerId;
            if (IsDead) return VoteRpcEnums.ERROR_AgentIsDead;
            if (!Utils.IsMeeting) return VoteRpcEnums.ERROR_IsNotInMeeting;
            if (!Utils.IsMeetingVoting) return VoteRpcEnums.ERROR_IsNotInVoteTime;

            if (playerId != unchecked((byte)-1) && playerId <= 250)
            {
                var target = Utils.Players.GetPlayerByPlayerId(playerId);
                if (target == null) return VoteRpcEnums.ERROR_TargetDoesNotExist;
                if (target.Data.IsDead) return VoteRpcEnums.ERROR_TargetIsDead;
            }
            if (MeetingHud.Instance.DidVote(AgentId)) return VoteRpcEnums.ERROR_AlreadyVoted;

            return VoteRpcEnums.SUCCESS;
        }

        public VoteRpcEnums SafeVote(byte? targetId)
        {
            byte playerId = targetId ?? Utils.SkipVotePlayerId;
            bool isSkipVote = playerId == unchecked((byte)-1)
                || playerId >= 250;
            if (isSkipVote) playerId = Utils.SkipVotePlayerId;
            var result = SafeVoteNotExecute(playerId);

            if (result != VoteRpcEnums.SUCCESS)
            {
                return result;
            }

            // Never send a second vote RPC for the same meeting.
            if (_voteSentFor == MeetingHud.Instance) return VoteRpcEnums.ERROR_AlreadyVoted;

            IsAuthorizedToVote = true;
            try
            {
                MeetingHud.Instance.CmdCastVote(AgentId, playerId);
                _voteSentFor = MeetingHud.Instance;

                // Dummies live on the host, which has to apply their votes by hand. A client that plays through its
                // own game must only send the RPC, exactly like the voting buttons do.
                if (AmongUsClient.Instance.AmHost)
                    MeetingHud.Instance.CastVote(AgentId, playerId);
            }
            catch (Exception ex)
            {
                LogManager.LogError($"[Agente {AgentId}] Exceção ao votar (playerId={playerId}): {ex}");
                return VoteRpcEnums.FAILED_UnknownError;
            }
            finally
            {
                IsAuthorizedToVote = false;
            }

            return result;
        }

        public ChatRpcEnums SafeSendChatNotExecute(string content)
        {
            if ((!Utils.IsMeeting && !Utils.IsLobby) || IsDead) return ChatRpcEnums.ERROR_IsNotInMeeting;
            if (content.Length > 100) return ChatRpcEnums.ERROR_ContentIsBiggerThan100;
            if (string.IsNullOrEmpty(content)) return ChatRpcEnums.ERROR_ContentIsEmpty;
            if (Time.time - _lastMessage < 3f) return ChatRpcEnums.ERROR_InCooldown;

            return ChatRpcEnums.SUCCESS;
        }

        public ChatRpcEnums SafeSendChat(string content)
        {
            var result = SafeSendChatNotExecute(content);

            if (result != ChatRpcEnums.SUCCESS)
            {
                return result;
            }

            Agent.RpcSendChat(content);
            _lastMessage = Time.time;

            return result;
        }

        public SafeOverruleRpcEnums SafeOverruleNotExecute(byte targetId)
        {
            if (IsDead) return SafeOverruleRpcEnums.ERROR_AgentIsDead;
            if (!Utils.IsMeeting) return SafeOverruleRpcEnums.ERROR_NotInMeeting;
            if (!Utils.IsMeetingVoting) return SafeOverruleRpcEnums.ERROR_NotInVoteTime;
            if (CurrentRole != RoleTypes.Judge) return SafeOverruleRpcEnums.ERROR_AgentNotJudge;
            if (targetId == AgentId) return SafeOverruleRpcEnums.ERROR_CantOverruleYourself;

            if (Utils.Sabotages.IsCommsSabotaged(ShipStatus.Instance)) return SafeOverruleRpcEnums.ERROR_CommsSabotaged;

            var target = Utils.Players.GetPlayerByPlayerId(targetId);
            if (target == null) return SafeOverruleRpcEnums.ERROR_TargetDoesNotExist;
            if (target.Data.IsDead) return SafeOverruleRpcEnums.ERROR_TargetIsDead;

            var judge = Agent.Data.Role.Cast<JudgeRole>();
            if (!judge.HasAnOverruleUse || judge.HasAlreadyOverruledThisMeeting)
                return SafeOverruleRpcEnums.ERROR_AlreadyOverruled;
            if (judge.IsBlockedByTasks()) return SafeOverruleRpcEnums.ERROR_NotEnoughTasksDone;
            if (HasVotedThisMeeting || MeetingHud.Instance.DidVote(AgentId)) return SafeOverruleRpcEnums.ERROR_AlreadyVoted;

            return SafeOverruleRpcEnums.SUCCESS;
        }

        public SafeOverruleRpcEnums SafeOverrule(byte targetId)
        {
            var result = SafeOverruleNotExecute(targetId);
            if (result != SafeOverruleRpcEnums.SUCCESS) return result;

            var judge = Agent.Data.Role.Cast<JudgeRole>();
            return judge.TryOverrule(targetId)
                ? SafeOverruleRpcEnums.SUCCESS
                : SafeOverruleRpcEnums.FAILED_UnknownError;
        }
    }
}