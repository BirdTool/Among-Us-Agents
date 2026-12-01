namespace AMG.Enums.LLMEnums
{
    public enum LlmCommandTypeEnum
    {
        Get_Info,
        Add_Info,
        Remove_Info,
        Clear_Info,
        Put_Info,
        Public_Action, // Execute public actions such as vote and speak in chat
        Private_Action // Execute private actions such as send messages to the developer or to other agents
    }

    public enum LlmCommandShowTypeEnum
    {
        MeetingOnly,
        InGameOnly,
        MeetingLessInformation, // Show in meeting but with less explanation (InGame is full explanation)
        InGameLessInformation,  // Show in game but with less explanation (Meeting is full explanation)
        All
    }
}