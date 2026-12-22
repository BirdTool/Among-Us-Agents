using AMG.Utilities;

namespace AMG.AI.Services.MessagesService
{
    public static class PrivateMessagesRouter
    {
        private static bool _started;

        public static void Initialize()
        {
            if (_started) return;
            _started = true;

            MessageServiceClass.OnReceive += OnReceive;
        }

        private static void OnReceive(PrivateMessageModel message)
        {
            if (message == null || string.IsNullOrWhiteSpace(message.Content)) return;

            LogManager.LogInfo($"[Messages] Received from {message.Sender}: {message.Content}");

            if (message.Sender == PrivateMessageSenderEnum.LLM)
            {
                Utils.AddChatPrivate(message.Content, "<color=#ffaa00><b>(LLM)</b></color>");
                return;
            }

            var brains = Utils.GetAllLlmAgentBrain();
            if (brains.Count == 0)
            {
                LogManager.LogWarning("[Messages] Message not delivered: there is no LLM agent in this instance.");
                return;
            }

            foreach (var brain in brains)
            {
                if (brain._chatService == null) brain.InstanceLlmChatService();
                brain._chatService.ReceiveDeveloperMessage(message.Content);
            }
        }
    }
}
