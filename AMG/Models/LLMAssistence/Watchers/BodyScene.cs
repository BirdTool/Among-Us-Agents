using System.Collections.Generic;
using System.Linq;
using System.Text;
using AMG.Patches.Gameplay;
using AMG.Utilities;
using UnityEngine;

namespace AMG.Models.LLMAssistence
{
    public enum BodyCue
    {
        NobodyAround,
        SawVentNearBody,
        RunningAway,      // moving away from the body and away from the agent
        CameFromBody,     // moving away from the body, toward the agent
        StandingOnBody,
        DancingOnBody,    // moving around the body without leaving it
        CrowdWaiting,     // several players stopped at a distance while someone is on the body
        DuplicateLooks,   // two people with the same look in sight
        DeadPlayerWalking,// someone looks like a player the agent knows is dead
        SawTransform,     // saw someone change look
        Crowded,          // many people around: hard to tell who did it
    }

    public enum BodyConfidenceLevel { Low, Medium, High }

    // One character on screen while the agent looks at the body. Look = apparent identity.
    public class BodyWitness
    {
        public string Label { get; set; }
        public PlayerControl Control { get; set; }
        public byte Look { get; set; }
        public Vector2 LastPosition { get; set; }
        public float FirstDistance { get; set; } = -1f;
        public float LastDistance { get; set; }
        public float MinDistance { get; set; } = float.MaxValue;
        public int Samples { get; set; }
        public int AwaySamples { get; set; }
        public int TowardMeSamples { get; set; }
        public int StillOnBodySamples { get; set; }
        public int StillWaitingSamples { get; set; }
        public float AngleSweep { get; set; }
        public float? LastAngle { get; set; }
        public float ShapeshifterChance { get; set; }
        public bool Visible { get; set; }
        public HashSet<BodyCue> Cues { get; } = [];
    }

    public class BodyScene(RoundDeadBody body)
    {
        public const float OnBodyRadius = 1.5f;
        public const float DanceRadius = 2.5f;
        public const float WaitingMinRadius = 1.5f;
        public const float WaitingMaxRadius = 6.5f;
        public const float NearBodyRadius = 7f;
        public const float MovingSpeed = 0.9f;
        public const float StillSpeed = 0.3f;
        public const float HighConfidence = 0.7f;
        public const float MediumConfidence = 0.4f;

        public RoundDeadBody Body { get; } = body;
        public SystemTypes Room { get; } = body.Position.GetClosestNode().Room;
        public float StartedAt { get; } = Time.time;
        public List<BodyWitness> Witnesses { get; } = [];
        public HashSet<BodyCue> SceneCues { get; } = [];
        public byte? VentLook { get; set; }        // look of whoever the agent saw venting near the body
        public float Confidence { get; private set; } = 1f;
        public BodyConfidenceLevel Level { get; private set; } = BodyConfidenceLevel.High;

        private int _samples;

        public float SecondsObserved => Time.time - StartedAt;

        public BodyWitness WitnessByLabel(string label)
            => Witnesses.FirstOrDefault(w => string.Equals(w.Label, label?.Trim(), System.StringComparison.OrdinalIgnoreCase));

        public void Sample(List<PlayerControl> visible, Vector2 myPos, byte bodyId)
        {
            _samples++;
            foreach (var w in Witnesses) w.Visible = false;

            foreach (var player in visible)
            {
                if (player == null || player.Data == null || player.Data.IsDead) continue;

                var witness = Witnesses.FirstOrDefault(w => w.Control != null && w.Control.PlayerId == player.PlayerId);
                if (witness == null)
                {
                    witness = new BodyWitness { Label = ((char)('A' + Witnesses.Count)).ToString(), Control = player };
                    Witnesses.Add(witness);
                }

                witness.Visible = true;
                witness.Look = LLMDefaultAssistence.ApparentId(player);
                Vector2 pos = player.GetTruePosition();
                Vector2 fromBody = pos - Body.Position;
                float dist = fromBody.magnitude;

                Vector2 velocity = PlayerMotionTrackerPatches.GetTracker(player)?.Velocity
                                   ?? (witness.Samples > 0 ? (pos - witness.LastPosition) / 0.2f : Vector2.zero);
                float speed = velocity.magnitude;

                if (witness.FirstDistance < 0f) witness.FirstDistance = dist;
                witness.LastDistance = dist;
                witness.MinDistance = Mathf.Min(witness.MinDistance, dist);
                witness.Samples++;

                if (speed >= MovingSpeed && dist <= NearBodyRadius)
                {
                    float radial = Vector2.Dot(velocity, fromBody.normalized);
                    if (radial > 0.6f * speed)
                    {
                        witness.AwaySamples++;
                        if (Vector2.Dot(velocity, (myPos - pos).normalized) > 0.3f * speed) witness.TowardMeSamples++;
                    }
                }

                if (speed <= StillSpeed)
                {
                    if (dist <= OnBodyRadius) witness.StillOnBodySamples++;
                    else if (dist <= WaitingMaxRadius) witness.StillWaitingSamples++;
                }

                // walking around the body: sum of the angle it turned around it
                if (dist <= DanceRadius)
                {
                    float angle = Mathf.Atan2(fromBody.y, fromBody.x) * Mathf.Rad2Deg;
                    if (witness.LastAngle.HasValue && speed >= StillSpeed)
                        witness.AngleSweep += Mathf.Abs(Mathf.DeltaAngle(witness.LastAngle.Value, angle));
                    witness.LastAngle = angle;
                }
                else
                {
                    witness.LastAngle = null;
                }

                witness.LastPosition = pos;
            }
        }

        // Turns the samples into cues and a confidence. shapeshifterChance comes from the assistence.
        public void Evaluate(System.Func<BodyWitness, float> shapeshifterChance, HashSet<byte> knownDead)
        {
            SceneCues.Clear();
            foreach (var w in Witnesses)
            {
                w.Cues.Clear();
                if (w.Samples == 0) continue;
                float n = w.Samples;

                bool away = w.AwaySamples / n >= 0.4f && w.MinDistance <= NearBodyRadius;
                if (away && w.TowardMeSamples / (float)Mathf.Max(1, w.AwaySamples) >= 0.5f) w.Cues.Add(BodyCue.CameFromBody);
                else if (away) w.Cues.Add(BodyCue.RunningAway);

                if (w.StillOnBodySamples / n >= 0.5f) w.Cues.Add(BodyCue.StandingOnBody);
                if (w.MinDistance <= DanceRadius && w.AngleSweep >= 150f) w.Cues.Add(BodyCue.DancingOnBody);
                if (knownDead.Contains(w.Look)) w.Cues.Add(BodyCue.DeadPlayerWalking);
                if (Witnesses.Count(o => o.Look == w.Look) > 1) w.Cues.Add(BodyCue.DuplicateLooks);
                if (VentLook.HasValue && VentLook.Value == w.Look) w.Cues.Add(BodyCue.SawVentNearBody);

                w.ShapeshifterChance = shapeshifterChance(w);
                if (w.ShapeshifterChance >= 1f) w.Cues.Add(BodyCue.SawTransform); // only an actual revert returns exactly 1
            }

            if (VentLook.HasValue) SceneCues.Add(BodyCue.SawVentNearBody);
            if (Witnesses.Count == 0 && !VentLook.HasValue) SceneCues.Add(BodyCue.NobodyAround);

            bool someoneOnBody = Witnesses.Any(w => w.Cues.Contains(BodyCue.StandingOnBody) || w.Cues.Contains(BodyCue.DancingOnBody));
            int waiting = Witnesses.Count(w => w.StillWaitingSamples / (float)Mathf.Max(1, w.Samples) >= 0.5f);
            if (someoneOnBody && waiting >= 2) SceneCues.Add(BodyCue.CrowdWaiting);
            if (Witnesses.Count(w => w.MinDistance <= NearBodyRadius) >= 3) SceneCues.Add(BodyCue.Crowded);

            foreach (var w in Witnesses) SceneCues.UnionWith(w.Cues);

            float ambiguity = 0f;
            void Add(float p) => ambiguity = 1f - (1f - ambiguity) * (1f - Mathf.Clamp01(p));

            foreach (var cue in SceneCues) Add(CueAmbiguity(cue));
            foreach (var w in Witnesses) Add(w.ShapeshifterChance * 0.6f);

            if (SceneCues.Contains(BodyCue.SawVentNearBody) && !SceneCues.Contains(BodyCue.DuplicateLooks)) ambiguity *= 0.5f;

            Confidence = 1f - ambiguity;
            Level = Confidence >= HighConfidence ? BodyConfidenceLevel.High
                  : Confidence >= MediumConfidence ? BodyConfidenceLevel.Medium
                  : BodyConfidenceLevel.Low;
        }

        protected static float CueAmbiguity(BodyCue cue) => cue switch
        {
            BodyCue.NobodyAround => 0f,
            BodyCue.SawVentNearBody => 0.1f,
            BodyCue.CameFromBody => 0.35f,
            BodyCue.RunningAway => 0.4f,
            BodyCue.Crowded => 0.15f,
            BodyCue.StandingOnBody => 0.65f,
            BodyCue.DancingOnBody => 0.75f,
            BodyCue.CrowdWaiting => 0.8f,
            BodyCue.DuplicateLooks => 0.8f,
            BodyCue.DeadPlayerWalking => 0.85f,
            BodyCue.SawTransform => 0.5f,
            _ => 0.2f
        };

        // Shapeshifter that may revert soon, worth waiting for.
        public BodyWitness LikelyShapeshifter(float threshold = 0.6f)
            => Witnesses.Where(w => w.ShapeshifterChance >= threshold).OrderByDescending(w => w.ShapeshifterChance).FirstOrDefault();

        public string Summary(System.Func<byte, string> Look)
        {
            var parts = new List<string>();
            foreach (var w in Witnesses)
            {
                var what = new List<string>();
                if (w.Cues.Contains(BodyCue.SawTransform)) what.Add("changed look");
                if (w.Cues.Contains(BodyCue.DeadPlayerWalking)) what.Add("looks like a dead player");
                if (w.Cues.Contains(BodyCue.DuplicateLooks)) what.Add("someone else had the same look");
                if (w.Cues.Contains(BodyCue.StandingOnBody)) what.Add("standing on the body");
                if (w.Cues.Contains(BodyCue.DancingOnBody)) what.Add("moving around the body");
                if (w.Cues.Contains(BodyCue.RunningAway)) what.Add("walking away from the body");
                if (w.Cues.Contains(BodyCue.CameFromBody)) what.Add("came from the body's direction");
                parts.Add(what.Count > 0 ? $"{Look(w.Look)} ({string.Join(", ", what)})" : Look(w.Look));
            }

            string near = parts.Count > 0 ? $" People in sight: {string.Join("; ", parts)}." : " Nobody else in sight.";
            string crowd = SceneCues.Contains(BodyCue.CrowdWaiting) ? " Several people were standing back from the body, waiting." : "";
            return $"At the body of {Look(Body.PlayerId)} in {Room}:{near}{crowd}";
        }

        public string Describe(System.Func<byte, string> Look, float? shapeshiftDuration)
        {
            var sb = new StringBuilder();
            string victim = Look(Body.PlayerId);
            sb.AppendLine($"You found the dead body of {victim} in {Room}. You watched the scene for {SecondsObserved:F1}s.");

            if (VentLook.HasValue) sb.AppendLine($"Right before, you saw {Look(VentLook.Value)} using a vent near the body.");

            if (Witnesses.Count == 0) sb.AppendLine("Nobody else is in sight.");
            foreach (var w in Witnesses)
            {
                var parts = new List<string>();
                if (w.Cues.Contains(BodyCue.SawTransform)) parts.Add("you SAW this person change look (Shapeshifter)");
                if (w.Cues.Contains(BodyCue.DeadPlayerWalking)) parts.Add($"looks like {Look(w.Look)}, who you know is dead");
                if (w.Cues.Contains(BodyCue.DuplicateLooks)) parts.Add($"someone else in sight also looks like {Look(w.Look)}");
                if (w.Cues.Contains(BodyCue.StandingOnBody)) parts.Add("standing still on the body");
                if (w.Cues.Contains(BodyCue.DancingOnBody)) parts.Add("moving around the body without leaving it");
                if (w.Cues.Contains(BodyCue.RunningAway)) parts.Add("walking away from the body");
                if (w.Cues.Contains(BodyCue.CameFromBody)) parts.Add("came from the body's direction toward you");
                if (w.Cues.Contains(BodyCue.SawVentNearBody)) parts.Add("you saw this look use a vent near the body");
                if (w.StillWaitingSamples / (float)Mathf.Max(1, w.Samples) >= 0.5f) parts.Add("standing still a few steps from the body");
                if (parts.Count == 0) parts.Add("nothing unusual");

                string where = w.Visible ? $"{w.LastDistance:F1}m from the body" : "out of sight now";
                sb.AppendLine($"- Person {w.Label}: looks like {Look(w.Look)}, {where}; {string.Join("; ", parts)}. " +
                              $"Chance of being a disguised Shapeshifter: {w.ShapeshifterChance:P0}.");
            }

            if (SceneCues.Contains(BodyCue.CrowdWaiting))
                sb.AppendLine("Several people are standing back while someone is on the body: they may be waiting for a Shapeshifter to revert.");

            sb.AppendLine(shapeshiftDuration.HasValue
                ? $"Shapeshift duration in this match: {shapeshiftDuration.Value:F0}s (a disguise always ends by then)."
                : "Shapeshift duration in this match: infinite or very long (waiting for a revert is pointless).");
            sb.AppendLine($"Confidence that simply reporting now is right: {Confidence:P0} ({Level}).");
            return sb.ToString();
        }
    }
}
