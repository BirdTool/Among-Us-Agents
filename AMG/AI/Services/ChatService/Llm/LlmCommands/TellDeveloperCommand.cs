using System.Linq;
using AMG.AI.Services.ChatService.Llm.Agents;
using AMG.Enums.LLMEnums;

namespace AMG.AI.Services.ChatService.Llm.LlmCommands
{
    [LlmCommand.Create(Name = "tellDeveloper", Type = LlmCommandTypeEnum.Private_Action,
        Explanation = "Talk to your developer: answer his questions and tell him what he needs to know. Only he sees it (no 100 character limit, but be direct). args: [text]. Write in the language he uses.",
        AllowedModels = new[] { typeof(LaboratoryAgent) },
        ShowType = LlmCommandShowTypeEnum.MeetingOnly)]
    public class TellDeveloperCommand : CommandClass
    {
        public override (bool success, string message) Execute(LlmCommandContext ctx, string[] args)
        {
            string text = string.Join(" ", (args ?? []).Where(a => !string.IsNullOrWhiteSpace(a))).Trim();
            if (text.Length == 0) return (false, "error: text is empty.");

            ctx.Service.TellDeveloper(text);
            return (true, "ok: the developer will read it.");
        }
    }
}
