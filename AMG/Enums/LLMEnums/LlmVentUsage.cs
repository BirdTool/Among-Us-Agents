namespace AMG.Enums.LLMEnums
{
    public enum LLMVentUsage
    {
        Never,
        EscapeOnly,   // only to flee after a kill or when chased
        Free          // also to move around the map
    }
}