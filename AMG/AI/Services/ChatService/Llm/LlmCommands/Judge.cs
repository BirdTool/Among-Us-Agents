using System.Linq;
using AMG.AI.Services.ChatService.Llm.Agents;
using AMG.Enums.LLMEnums;
using AMG.Utilities;

namespace AMG.AI.Services.ChatService.Llm.LlmCommands
{
    [LlmCommand.Create(Name = "judge", Type = LlmCommandTypeEnum.Public_Action,
        Explanation = "Overrule a meeting vote, you must be a judge and completed the enough quantity of tasks, args: [playerId to eject]",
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
                var (completedTasks, necessaryTasks, totalTasks) = GetTaskStats(ctx);
                return (false, $"You have not completed enough tasks. You need to complete {necessaryTasks} tasks to be able to overrule a meeting vote. You have completed {completedTasks} tasks out of {totalTasks}.");
            }
            var player = AMGPlayers.GetPlayer(id);
            if (player == null) return (false, "error: player not found.");
            if (player.IsDead) return (false, "error: player is dead.");
            if (player.Left) return (false, "error: player has left the game.");
            if (player.PlayerId == ctx.Brain.AgentId) return (false, "error: you cannot overrule yourself.");
            
            var options = GameOptionsManager.Instance?.currentNormalGameOptions;
            if (options == null)
                return (false, "Unable to retrieve match settings at the moment.");

            return (true, $"You overruled this meeting, {player.PlayerName} is going to leave if they're an impostor, if they're not, you will leave instead.");
        }

        public override bool IsAvailable(LlmCommandContext ctx) => IsPlayerJudge(ctx); // Show even if it didn't make enough task

        public override string GetExplanation(LlmCommandContext ctx)
        {
            var isJudge = IsPlayerJudge(ctx);
            var hasMadeEnoughTask = HasMadeEnoughTask(ctx);
            
            if (!isJudge)
                return "You are not a judge.";

            if (!hasMadeEnoughTask)
            {
                var (completedTasks, necessaryTasks, totalTasks) = GetTaskStats(ctx);
                return $"You have not completed enough tasks. You need to complete {necessaryTasks} tasks to be able to overrule a meeting vote. You have completed {completedTasks} tasks out of {totalTasks}.";
            }
            
            return Explanation;
        }

        private static bool IsPlayerJudge(LlmCommandContext ctx) => ctx.Brain.CurrentRole == AmongUs.GameOptions.RoleTypes.Judge;

        private static (float completedTasks, float necessaryTasks, float totalTasks) GetTaskStats(LlmCommandContext ctx)
        {
            var options = GameOptionsManager.Instance?.currentNormalGameOptions;
            if (options == null) return (0, 0, 0);

            var requiredPercentage = options.GetFloat(AmongUs.GameOptions.FloatOptionNames.JudgeTaskRequirementPercentage);
            var totalTask = ctx.Brain.TotalTasks;
            var completedTasks = ctx.Brain.CompletedTasks;

            var necessaryTasks = requiredPercentage / 100f * totalTask;

            return (completedTasks, necessaryTasks, totalTask);
        }

        private static bool HasMadeEnoughTask(LlmCommandContext ctx)
        {
            var (completedTasks, necessaryTasks, _) = GetTaskStats(ctx);

            return completedTasks >= necessaryTasks;
        }
    }
}
