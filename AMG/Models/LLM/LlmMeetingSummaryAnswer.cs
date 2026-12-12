using System;
using System.Collections.Generic;
using System.Text.Json;

namespace AMG.Models.LLM
{
    public sealed class LlmMeetingSummaryAnswer
    {
        public string ShortSummary { get; set; }

        public string LongSummary { get; set; }

        public JsonElement Behaviour { get; set; }

        public string[] GetBehaviour()
        {
            switch (Behaviour.ValueKind)
            {
                case JsonValueKind.Array:
                    var list = new List<string>();
                    foreach (var item in Behaviour.EnumerateArray())
                    {
                        string text = item.ValueKind == JsonValueKind.String ? item.GetString() : item.GetRawText();
                        if (!string.IsNullOrWhiteSpace(text)) list.Add(text.Trim());
                    }
                    return [.. list];

                case JsonValueKind.String:
                    return Behaviour.GetString()?.Split((char[])null, StringSplitOptions.RemoveEmptyEntries) ?? [];

                default:
                    return [];
            }
        }
    }
}
