using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using AMG.AI.Services.MeetingService;
using AMG.AI.Services.MessagesService;
using AMG.Data;
using AMG.Utilities;

namespace AMG.AI.Services.ChatService.Llm
{
    public sealed partial class LlmChatService
    {
        private const int MaxDeveloperMessageLength = 1000;
        private const int MaxTellDeveloperLength = 600;

        public bool IsLaboratory { get; private set; }

        public sealed class DeveloperMessage(string text)
        {
            public string Text { get; } = text;
            public bool IsLearnNew { get; } = StartsWithLearnNew(text);

            public bool Used { get; set; }

            internal HashSet<string> ReadBy { get; } = [];
        }

        private readonly List<DeveloperMessage> _developerMessages = [];
        private readonly HashSet<MeetingMessage> _usedChatLearnRequests = [];

        public IReadOnlyList<DeveloperMessage> DeveloperMessages => _developerMessages;

        private static readonly Regex LearnNewPattern = new(@"^\s*learn[\s_-]?new\b\s*:?\s*",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        public static bool StartsWithLearnNew(string text) => !string.IsNullOrEmpty(text) && LearnNewPattern.IsMatch(text);

        private static string WithoutLearnNewPrefix(string text) => LearnNewPattern.Replace(text ?? string.Empty, string.Empty).Trim();

        public void ReceiveDeveloperMessage(string text)
        {
            text = text?.Trim();
            if (string.IsNullOrEmpty(text)) return;
            if (text.Length > MaxDeveloperMessageLength) text = text[..MaxDeveloperMessageLength];

            _developerMessages.Add(new DeveloperMessage(text));
            Dbg($"developer message received: {text}");
        }

        private void ClearDeveloperMessages()
        {
            _developerMessages.Clear();
            _usedChatLearnRequests.Clear();
        }

        public int UnreadDeveloperMessages(string agent) => _developerMessages.Count(m => !m.ReadBy.Contains(agent));

        public bool IsDeveloperMessageNew(DeveloperMessage message, string agent) => !message.ReadBy.Contains(agent);

        public void MarkDeveloperMessagesRead(string agent)
        {
            foreach (var m in _developerMessages) m.ReadBy.Add(agent);
        }
        public void TellDeveloper(string text)
        {
            text = text?.Trim();
            if (string.IsNullOrEmpty(text)) return;
            if (!Utils.IsFreePlay && text.Length > MaxTellDeveloperLength) text = text[..MaxTellDeveloperLength];

            ShowToDeveloper(text, $"<color=#ffaa00><b>(LLM {Brain.BaseName} -> you)</b></color>");

            // Identity = LLM: this is the AI's instance and the developer reads in his own (see PrivateMessagesRouter).
            if (GlobalVariables.MyIdentity == PrivateMessageSenderEnum.LLM)
                MessageServiceClass.WriteMessage(text, PrivateMessageSenderEnum.LLM);

            Dbg($"told the developer: {text}");
        }

        public const string FreePlayChatPrefix = "<color=#ffaa00><b>[LLM]</b></color> ";

        private static void ShowToDeveloper(string text, string name)
        {
            if (!Utils.IsFreePlay)
            {
                Utils.AddChatPrivate(text, name);
                return;
            }

            var me = PlayerControl.LocalPlayer;
            if (me == null || string.IsNullOrWhiteSpace(text)) return;

            me.RpcSendChat(FreePlayChatPrefix + text.Trim());
        }

        public sealed class LearnRequest(string said, string source, Action markUsed)
        {
            public string DeveloperSaid { get; } = said;
            public string Source { get; } = source;
            public void MarkUsed() => markUsed();
        }

        public LearnRequest FindLearnRequest()
        {
            var privateRequest = _developerMessages.FirstOrDefault(m => m.IsLearnNew && !m.Used);
            if (privateRequest != null)
                return new LearnRequest(WithoutLearnNewPrefix(privateRequest.Text), "private", () => privateRequest.Used = true);

            if (!IsLaboratory) return null;

            byte me = Brain.Agent.PlayerId;
            var chatRequest = MeetingTranscriptService.GetCurrentMeetingMessages()
                .FirstOrDefault(m => m.PlayerId != me && !_usedChatLearnRequests.Contains(m) && StartsWithLearnNew(m.Message));

            return chatRequest == null
                ? null
                : new LearnRequest(WithoutLearnNewPrefix(chatRequest.Message), "laboratory", () => _usedChatLearnRequests.Add(chatRequest));
        }
    }
}
