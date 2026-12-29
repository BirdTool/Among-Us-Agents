using System;
using System.Linq;
using AMG.AI.Services.ChatService.Llm.Agents;
using AMG.Enums.LLMEnums;

namespace AMG.AI.Services.ChatService.Llm.LlmCommands
{
    [LlmCommand.Create(Name = "detectiveNote", Type = LlmCommandTypeEnum.Private_Action,
        Explanation = "Mark in the Detective notes where a body was, what type of impostor is suspected and whether the kill was in, by or maybe near that room. Use it when the chat says where a body was. args: [bodyId:Room:Viper|Shapeshifter|Phantom|Impostor:in|by|maybe]",
        AllowedModels = new[] { typeof(CommunicatorAgent), typeof(AllWorkAgent) },
        ShowType = LlmCommandShowTypeEnum.MeetingOnly)]
    public class DetectiveNoteCommand : CommandClass
    {
        public override (bool success, string message) Execute(LlmCommandContext ctx, string[] args)
        {
            if (ctx.Brain.CurrentRole != AmongUs.GameOptions.RoleTypes.Detective)
                return (false, "error: you are not a detective.");
            if (ctx.Brain.Assistence == null)
                return (false, "error: assistence system is unavailable.");

            string value = args?.FirstOrDefault();
            if (!TryParse(value, out string note))
                return (false, "error: expected bodyId:Room:Viper|Shapeshifter|Phantom|Impostor:in|by|maybe.");

            ctx.Brain.Assistence.DetectiveNotes.RemoveAll(existing => existing.StartsWith(note.Split(':')[0] + ":"));
            ctx.Brain.Assistence.DetectiveNotes.Add(note);
            return (true, $"Detective note marked: {note}.");
        }

        public override bool IsAvailable(LlmCommandContext ctx) =>
            ctx.Brain.CurrentRole == AmongUs.GameOptions.RoleTypes.Detective && !ctx.Brain.IsDead;

        private static bool TryParse(string value, out string note)
        {
            note = null;
            var parts = value?.Split(':');
            if (parts == null || parts.Length != 4) return false;
            if (!byte.TryParse(parts[0], out byte bodyId)) return false;
            if (!Enum.TryParse<SystemTypes>(parts[1], true, out var room) || !Enum.IsDefined(typeof(SystemTypes), room)) return false;
            string[] impostorTypes = ["Viper", "Shapeshifter", "Phantom", "Impostor"];
            string impostorType = impostorTypes.FirstOrDefault(t => string.Equals(t, parts[2], StringComparison.OrdinalIgnoreCase));
            if (impostorType == null) return false;
            string relation = parts[3].ToLowerInvariant();
            if (relation != "in" && relation != "by" && relation != "maybe") return false;
            note = $"{bodyId}:{room}:{impostorType}:{relation}";
            return true;
        }
    }
}
