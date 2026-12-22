using System.Linq;
using AMG.AI.LLM;
using AMG.AI.Services.ChatService.Llm.Agents;
using AMG.Enums.LLMEnums;
using AMG.Utilities;

namespace AMG.AI.Services.ChatService.Llm.LlmCommands
{
    [LlmCommand.Create(Name = "learnNew", Type = LlmCommandTypeEnum.Private_Action,
        Explanation = "Write down a lesson for the future. ONLY when the developer explicitly asked with a message that starts with \"LearnNew:\" (one lesson per request, never on your own). args: [learning, situation]. learning: the lesson as a short instruction to a future you (up to 400 characters), in English, general, based on what the developer said. situation: what happened that led to it (up to 400 characters, optional). It is saved in a separate file for the developer; it does not change how you play now.",
        AllowedModels = new[] { typeof(CommunicatorAgent), typeof(AllWorkAgent) },
        ShowType = LlmCommandShowTypeEnum.MeetingOnly)]
    public class LearnNewCommand : CommandClass
    {
        private const int MaxLength = 400;

        // Only listed in the prompt while there is a request to answer.
        public override bool IsAvailable(LlmCommandContext ctx) => ctx.Service.FindLearnRequest() != null;

        public override (bool success, string message) Execute(LlmCommandContext ctx, string[] args)
        {
            var request = ctx.Service.FindLearnRequest();
            if (request == null)
                return (false, "error: the developer has not asked you to learn anything (a message that starts with \"LearnNew:\"). Do not use this command on your own.");

            args ??= [];
            string learning = args.FirstOrDefault()?.Trim() ?? string.Empty;
            if (learning.Length == 0) return (false, "error: the first arg (learning) is empty.");

            string situation = string.Join(" ", args.Skip(1)).Trim();
            if (learning.Length > MaxLength) learning = learning[..MaxLength];
            if (situation.Length > MaxLength) situation = situation[..MaxLength];

            var entry = new LlmLearning
            {
                Round = Utils.Round.CurrentRoundNumber,
                Agent = ctx.Agent.AgentName,
                Source = request.Source,
                DeveloperSaid = request.DeveloperSaid,
                Situation = situation,
                Learning = learning
            };

            if (!LlmLearningStore.TryAdd(entry, out string error))
                return (false, $"error: could not save it ({error}).");

            request.MarkUsed();
            return (true, "ok: learning saved.");
        }
    }
}
