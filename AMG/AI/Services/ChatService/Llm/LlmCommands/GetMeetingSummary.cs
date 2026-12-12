using System.Linq;
using System.Text.RegularExpressions;
using AMG.Enums.LLMEnums;

namespace AMG.AI.Services.ChatService.Llm.LlmCommands
{
    [LlmCommand.Create(Name = "getMeetingSummary", Type = LlmCommandTypeEnum.Get_Info,
        Explanation = "Read the detailed summary you wrote when an earlier meeting ended: what happened, who said what, the result, what you did and who you thought the impostor was. args: [meetingNumber]. The short summaries of all earlier meetings are already in your prompt, each with its number.")]
    public class GetMeetingSummaryCommand : CommandClass
    {
        public override (bool success, string message) Execute(LlmCommandContext ctx, string[] args)
        {
            var match = Regex.Match(string.Join(" ", args ?? []), @"\d+");
            if (!match.Success || !int.TryParse(match.Value, out int number))
                return (false, "error: the arg must be the number of an earlier meeting, like 1.");

            var summary = ctx.Service.GetSummary(number);
            if (summary == null)
            {
                string known = string.Join(", ", ctx.Service.Summaries.Select(s => s.Number).OrderBy(n => n));
                return (false, $"error: you have no summary of meeting {number} (a summary is written when a meeting ends)."
                    + (known.Length > 0 ? $" Meetings with a summary: {known}." : " You have no summaries yet."));
            }

            return (true, $"Meeting {summary.Number} (round {summary.Round}), your detailed summary:\n{summary.Long}");
        }
    }
}
