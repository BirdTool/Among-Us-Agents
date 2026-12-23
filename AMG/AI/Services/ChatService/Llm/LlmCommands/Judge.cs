using System;
using System.Linq;
using AMG.AI.Services.ChatService.Llm.Agents;
using AMG.Enums.LLMEnums;
using AMG.Enums.SafeRpcEnums;
using AMG.Utilities;

namespace AMG.AI.Services.ChatService.Llm.LlmCommands
{
    [LlmCommand.Create(Name = "judge", Type = LlmCommandTypeEnum.Public_Action,
        Explanation = "Overrule a meeting vote. You must be the Judge and have completed enough tasks. Use it only during the voting phase, before you vote yourself. It works once per game: if the player you pick is not an impostor, you are ejected instead. args: [playerId to eject]",
        AllowedModels = new[] { typeof(CommunicatorAgent), typeof(AllWorkAgent), typeof(DetectiveAgent) },
        ShowType = LlmCommandShowTypeEnum.MeetingOnly)]
    public class JudgeCommand : CommandClass
    {
        public override (bool success, string message) Execute(LlmCommandContext ctx, string[] args)
        {
            var playerStr = args.FirstOrDefault();
            if (string.IsNullOrEmpty(playerStr)) return (false, "error: player is empty.");

            if (!byte.TryParse(playerStr, out var id)) return (false, "error: player id is not a valid number.");

            if (!IsPlayerJudge(ctx)) return (false, "error: you are not a judge.");
            if (!Utils.IsMeeting) return (false, "error: you can only judge during a meeting.");
            if (!HasMadeEnoughTask(ctx))
            {
                var (completedTasks, necessaryTasks, totalTasks, known) = GetTaskStats(ctx);
                if (!known)
                    return (false, "Your task progress is not known yet, so you cannot overrule yet.");
                return (false, $"You have not completed enough tasks. You need to complete {necessaryTasks} tasks to be able to overrule a meeting vote. You have completed {completedTasks} tasks out of {totalTasks}.");
            }

            if (Utils.Sabotages.IsCommsSabotaged(ShipStatus.Instance)) return (false, "error: comms sabotage is active.");

            var player = AMGPlayers.GetPlayer(id);
            if (player == null) return (false, "error: player not found.");
            if (player.IsDead) return (false, "error: player is dead.");
            if (player.Left) return (false, "error: player has left the game.");
            if (player.PlayerId == ctx.Brain.AgentId) return (false, "error: you cannot overrule yourself.");

            var options = GameOptionsManager.Instance?.currentNormalGameOptions;
            if (options == null)
                return (false, "Unable to retrieve match settings at the moment.");

            var result = ctx.Brain.SafeOverrule(id);
            if (result != SafeOverruleRpcEnums.SUCCESS)
            {
                return (false, $"Error calling SafeOverrule RPC: {result}");
            }

            return (true, $"You overruled this meeting, {player.PlayerName} is going to leave if they're an impostor, if they're not, you will leave instead.");
        }

        public override bool IsAvailable(LlmCommandContext ctx) => IsPlayerJudge(ctx) && !ctx.Brain.IsDead && Utils.IsMeeting;

        public override string GetExplanation(LlmCommandContext ctx)
        {
            var isJudge = IsPlayerJudge(ctx);
            var hasMadeEnoughTask = HasMadeEnoughTask(ctx);

            if (!isJudge)
                return "You are not a judge.";

            if (!hasMadeEnoughTask)
            {
                var (completedTasks, necessaryTasks, totalTasks, known) = GetTaskStats(ctx);
                if (!known)
                    return "Your task progress is not known yet, so you cannot overrule yet.";
                return $"You have not completed enough tasks. You need to complete {necessaryTasks} tasks to be able to overrule a meeting vote. You have completed {completedTasks} tasks out of {totalTasks}. When you can use it, use it only during the voting phase, before you vote yourself. args: [playerId to eject]";
            }

            return Explanation;
        }

        private static bool IsPlayerJudge(LlmCommandContext ctx) => ctx.Brain.CurrentRole == AmongUs.GameOptions.RoleTypes.Judge;

        private static (int completedTasks, int necessaryTasks, int totalTasks, bool known) GetTaskStats(LlmCommandContext ctx)
        {
            var options = GameOptionsManager.Instance?.currentNormalGameOptions;
            var totalTasks = ctx.Brain.TotalTasks;
            var completedTasks = ctx.Brain.CompletedTasks;

            if (options == null) return (completedTasks, 0, totalTasks, false);

            var requiredPercentage = options.GetFloat(AmongUs.GameOptions.FloatOptionNames.JudgeTaskRequirementPercentage);

            var necessaryTasks = (int)Math.Ceiling(requiredPercentage / 100f * totalTasks);

            var known = totalTasks > 0 || requiredPercentage <= 0;

            return (completedTasks, necessaryTasks, totalTasks, known);
        }

        private static bool HasMadeEnoughTask(LlmCommandContext ctx)
        {
            var (completedTasks, necessaryTasks, _, known) = GetTaskStats(ctx);

            return known && completedTasks >= necessaryTasks;
        }
    }
}
