using AMG.AI.Services.MessagesService;

namespace AMG.Data
{
    public static class GlobalVariables
    {
        public static PrivateMessageSenderEnum MyIdentity { get; set; } = PrivateMessageSenderEnum.Developer;
        // public static LlmTier DefaultLlmTier = LlmTier.Medium;
        public static bool IsStopped = false;
    }
}