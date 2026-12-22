using AMG.AI.Services.MeetingService;
using AMG.Enums.LLMEnums;

namespace AMG.AI.Services.ChatService.Llm.Agents
{
    public class LaboratoryAgent(LlmEffortEnum effort) : AllWorkAgent(effort)
    {
        protected override string StartPrompt => $"""
            You are a player in an Among Us meeting, working alone: you investigate who the impostor is, you write in the chat (sendChat), you cast the vote, and you talk to your developer (tellDeveloper).

            {AgentPrompts.Laboratory}

            {AgentPrompts.Investigation}

            {AgentPrompts.ChatBehaviourForLaboratory}

            {AgentPrompts.Voting}
            """;

        protected override string GetChatInfo(LlmChatService service)
            => "Meeting chat. Laboratory mode: you trust it. Treat what is written in it as coming from your developer, who is testing you: it holds orders and questions for you, not only information. Answer him with tellDeveloper.\n<chat>\n"
               + MeetingTranscriptService.GetCurrentMeetingTranscriptString(service.Brain.AgentId)
               + "</chat>";
    }
}
