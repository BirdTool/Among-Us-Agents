using System.Linq;

namespace AMG.Models.LLMAssistence
{
    public enum BodyReactionKind { Report, Wait, Follow, Leave }

    public class BodyReaction
    {
        public BodyReactionKind Kind { get; init; }
        public string Person { get; init; }   // witness label (Follow)
        public float Seconds { get; init; }   // Wait / Follow
        public string Reason { get; init; } = string.Empty;

        public static BodyReaction Report(string reason = "") => new() { Kind = BodyReactionKind.Report, Reason = reason };
        public static BodyReaction Wait(float seconds, string reason = "") => new() { Kind = BodyReactionKind.Wait, Seconds = seconds, Reason = reason };

        public override string ToString() => Kind switch
        {
            BodyReactionKind.Wait => $"wait {Seconds:F0}s",
            BodyReactionKind.Follow => $"follow {Person} {Seconds:F0}s",
            _ => Kind.ToString().ToLowerInvariant()
        } + (string.IsNullOrEmpty(Reason) ? string.Empty : $" ({Reason})");
    }

    // JSON the LLM answers with.
    public sealed class BodyLlmAnswer
    {
        public string Reason { get; set; }
        public string Action { get; set; }
        public string Person { get; set; }
        public float? Seconds { get; set; }

        public BodyReaction ToReaction() => (Action ?? string.Empty).Trim().ToLowerInvariant() switch
        {
            "wait" => new BodyReaction { Kind = BodyReactionKind.Wait, Seconds = Seconds ?? 6f, Reason = Reason ?? "" },
            "follow" => new BodyReaction { Kind = BodyReactionKind.Follow, Person = Person, Seconds = Seconds ?? 8f, Reason = Reason ?? "" },
            "leave" => new BodyReaction { Kind = BodyReactionKind.Leave, Reason = Reason ?? "" },
            _ => BodyReaction.Report(Reason ?? "")
        };
    }

    public partial class LLMDefaultAssistence
    {
        protected virtual string BodyLlmSystemPrompt =>
            """
            You control a crewmate in Among Us DURING THE GAME (not in a meeting). You just found a dead body and must decide what to do right now.
            Reply ONLY with a JSON object: {"reason": "<short>", "action": "report" | "wait" | "follow" | "leave", "person": "<letter, only for follow>", "seconds": <number, for wait/follow>}
            - report: walk to the body and report it now (starts a meeting).
            - wait: stand still watching the scene for some seconds (e.g. waiting for a disguised Shapeshifter to revert), then report.
            - follow: follow one person (by letter) for some seconds to see where he goes or whether he reverts, then come back and report.
            - leave: walk away without reporting (risky: someone else may report and you may look suspicious).
            A Shapeshifter's disguise ends when the shapeshift duration is over, or at a meeting. Waiting or following for a revert only makes sense when the duration is finite and short.
            You only know what you saw; the chances given are estimates, not facts. Keep seconds between 2 and 15.
            """;

        protected virtual string BuildBodyLlmUserPrompt(BodyScene scene, string situation)
        {
            string me = $"You: {LookOf(Brain.AgentId)}, role {Brain.CurrentRole}.";
            static string Looks(System.Collections.Generic.IEnumerable<byte> ids) => string.Join(", ", ids.Select(LookOf));
            string opinion = $"Players you suspect: {(SuspectPlayers.Count > 0 ? Looks(SuspectPlayers) : "none")}. " +
                             $"Players you trust: {(TrustPlayers.Count > 0 ? Looks(TrustPlayers) : "none")}.";

            string timeline = Brain.GetCurrentRoundTranscript();
            if (timeline.Length > 1500) timeline = "..." + timeline[^1500..];

            return $"{me}\n{opinion}\nWhat you saw this round:\n{(timeline.Length > 0 ? timeline : "(nothing noted)")}\n\nNOW:\n{situation}";
        }
    }
}
