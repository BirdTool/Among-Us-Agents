using System;
using System.Linq;
using AMG.Enums.LLMEnums;
using AMG.Utilities;

namespace AMG.AI.Services.ChatService.Llm
{
    public static class LlmCommand
    {
        [AttributeUsage(AttributeTargets.Class, Inherited = false, AllowMultiple = false)]
        public sealed class CreateAttribute : Attribute
        {
            public string Name { get; set; }
            public string Explanation { get; set; }
            public LlmCommandTypeEnum Type { get; set; }
            public LlmCommandShowTypeEnum ShowType { get; set; } = LlmCommandShowTypeEnum.All;
            public string LessExplanation { get; set; }

            // Agent models (classes in Agents/) that may use this command. null or empty = every model.
            public Type[] AllowedModels { get; set; }
        }
    }

    public abstract class CommandClass
    {
        public string Name { get; internal set; }
        public string Explanation { get; internal set; }
        public LlmCommandTypeEnum LlmCommandTypeEnum { get; internal set; }
        public Type[] AllowedModels { get; internal set; } = [];
        public LlmCommandShowTypeEnum ShowType { get; internal set; } = LlmCommandShowTypeEnum.All;
        public string LessExplanation { get; internal set; } = null;
        public bool GetExplanationNeedsContext { get; internal set; } = false;

        public bool CanBeUsedBy(AMG.Models.LLM.LlmDefaultAgentClass agent)
            => AllowedModels == null || AllowedModels.Length == 0 || AllowedModels.Any(t => t.IsInstanceOfType(agent));
 
        public virtual bool IsAvailable(LlmCommandContext ctx)
        {
            if (Utils.IsMeeting)
            {
                if (ShowType == LlmCommandShowTypeEnum.InGameOnly) return false;
                return true;
            }
            else
            {
                if (ShowType == LlmCommandShowTypeEnum.MeetingOnly) return false;
                return true;
            }
        }

        public abstract (bool success, string message) Execute(LlmCommandContext ctx, string[] args);
        public virtual string GetExplanation(LlmCommandContext ctx = null)
        {
            if (IslessInformation)
                return string.IsNullOrEmpty(LessExplanation) ? Explanation : LessExplanation;
            return Explanation ?? "No explanation provided.";
        }

        protected bool IslessInformation =>
            (ShowType == LlmCommandShowTypeEnum.MeetingLessInformation && Utils.IsMeeting) 
            || (ShowType == LlmCommandShowTypeEnum.InGameLessInformation && !Utils.IsMeeting);
    }

    public sealed partial class LlmChatService
    {
        public static bool TryExecute(LlmCommandContext ctx, string name, string[] args, out (bool success, string message) result)
        {
            result = (false, "Command not found");
            if (!LlmCommandRegistry.TryGet(name, out var cmd)) return false;
                result = cmd.Execute(ctx, args);
            return true;
        }
    }
}