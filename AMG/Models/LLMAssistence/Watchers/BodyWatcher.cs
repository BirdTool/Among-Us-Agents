using System;
using System.Collections.Generic;
using System.Linq;
using AMG.Models.LLMAssistence.InGameLlm;
using AMG.Utilities;
using UnityEngine;

namespace AMG.Models.LLMAssistence
{
    public partial class LLMDefaultAssistence
    {
        protected const float DISTURB_TIME_TO_REPORT = 1.5f;
        protected const float TIME_TO_REPORT = 0.7f;
        protected const float MIN_OBSERVE_BODY = 1.0f;   // needs a few samples to tell "dancing" from "walking by"
        protected const float MAX_OBSERVE_BODY = 2.2f;
        protected const float LLM_BODY_TIMEOUT = 8f;
        protected const float REPORT_TIMEOUT = 20f;

        protected enum BodyPhase { Observe, AwaitLlm, Wait, Follow, Report, Leave }

        protected class BodyReactionState(BodyScene scene) : MoveState
        {
            public BodyScene Scene { get; } = scene;
            public BodyPhase Phase;
            public float PhaseStarted = Time.time;
            public float PhaseUntil;
            public InGameLlmCall<BodyLlmAnswer> Call;
            public FollowState Follow;
            public float NextSample;
        }

        private readonly HashSet<byte> _bodiesHandled = []; // bodies the body reaction already took
        protected BodyReactionState CurrentBodyReaction { get; private set; }

        protected virtual void ResetBodyReactions()
        {
            CancelBodyReaction(false);
            _bodiesHandled.Clear();
            ResetKillReactions();
        }

        protected virtual Func<bool> BodyWatcher()
        {
            if (Brain.IsDead || Brain.IsImpostor) return null; // impostors have their own role classes
            if (HasPendingKill) return null; // a kill it saw comes first and owns its body
            if (PostMeetingGrace.IsUnreliable) return null; // the meeting teleport is still arriving: nothing around a body means anything yet

            var bodies = Brain.NearbyBodiesInVision;
            if (bodies == null || bodies.Count == 0) return null;

            var body = bodies.FirstOrDefault(b =>
                b != null && !b.IsDissolved && b.ReportedByPlayerId == null &&
                !_bodiesHandled.Contains(b.PlayerId) && !IsKillBody(b.PlayerId));
            if (body == null) return null;

            _bodiesHandled.Add(body.PlayerId);
            Brain.CancelCurrentTask();

            if (body.DiedDuringMeeting)
            {
                // glitched body (killed while a meeting was being called): everybody is around it, so do not
                // study the scene or suspect anyone, just report it
                var gst = new BodyReactionState(new BodyScene(body)) { Phase = BodyPhase.Report, PhaseUntil = Time.time + REPORT_TIMEOUT };
                CurrentBodyReaction = gst;
                Brain.AddObservation($"Found the body of {LookOf(body.PlayerId)}, which appeared right when a meeting started (game glitch): who was standing around it means nothing", body.Position, true);
                return () => StepBodyReaction(gst);
            }

            var scene = new BodyScene(body) { VentLook = LastVentNear(body.Position, 8f, VentMemory)?.ApparentId };
            var st = new BodyReactionState(scene)
            {
                Phase = BodyPhase.Observe,
                PhaseUntil = Time.time + Mathf.Clamp(Utils.GetDisturbTime(TIME_TO_REPORT, DISTURB_TIME_TO_REPORT), MIN_OBSERVE_BODY, MAX_OBSERVE_BODY)
            };
            CurrentBodyReaction = st;
            Brain.AddObservation($"Found the dead body of {LookOf(body.PlayerId)}" +
                                 (scene.VentLook is byte v ? $" (right before, saw {LookOf(v)} using a vent nearby)" : ""), body.Position, true);
            LogManager.LogDebug($"[LLM-Assistence] [Body] Found {LookOf(body.PlayerId)} in {scene.Room}");

            return () => StepBodyReaction(st);
        }

        protected void CancelBodyReaction(bool giveBack)
        {
            var st = CurrentBodyReaction;
            if (st == null) return;
            st.Call?.Cancel();
            if (giveBack) _bodiesHandled.Remove(st.Scene.Body.PlayerId);
            CurrentBodyReaction = null;
        }

        protected virtual bool StepBodyReaction(BodyReactionState st)
        {
            if (CurrentBodyReaction != st) return true;

            var body = st.Scene.Body;
            if (Utils.IsMeeting || Brain.IsDead || body.IsDissolved || body.ReportedByPlayerId != null)
                return FinishBodyReaction(st);

            if (Time.time >= st.NextSample)
            {
                st.NextSample = Time.time + SightingsInterval;
                st.Scene.Sample(Brain.NearbyPlayersInVision ?? [], Brain.Vector2Position, body.PlayerId);
            }

            switch (st.Phase)
            {
                case BodyPhase.Observe:
                    GoTowards(body.Position, APPROACH_BODY_DISTANCE, st);
                    if (Time.time >= st.PhaseUntil) DecideBodyReaction(st);
                    return false;

                case BodyPhase.AwaitLlm:
                    StopMoving();
                    if (st.Call.TryHarvest(out var answer, out _))
                        ApplyBodyReaction(st, answer?.ToReaction() ?? FallbackBodyReaction(st.Scene), answer != null ? "LLM" : "LLM failed");
                    else if (Time.time >= st.PhaseUntil)
                    {
                        st.Call.Cancel();
                        ApplyBodyReaction(st, FallbackBodyReaction(st.Scene), "LLM timeout");
                    }
                    return false;

                case BodyPhase.Wait:
                    StopMoving();
                    // a revert in front of it settles everything: report with that
                    if (Time.time >= st.PhaseUntil || TransformsSeen.Any(t => t.Time >= st.PhaseStarted))
                        SetBodyPhase(st, BodyPhase.Report, REPORT_TIMEOUT);
                    return false;

                case BodyPhase.Follow:
                    if (FollowStep(st.Follow, st))
                    {
                        Brain.AddObservation($"Stopped following {LookOf(ApparentId(st.Follow.Control))} and went back to report the body", Brain.Vector2Position, true);
                        SetBodyPhase(st, BodyPhase.Report, REPORT_TIMEOUT);
                    }
                    return false;

                case BodyPhase.Report:
                    return ReportBodyStep(body, st, st.PhaseUntil) && FinishBodyReaction(st);

                case BodyPhase.Leave:
                default:
                    return FinishBodyReaction(st);
            }
        }

        protected virtual void DecideBodyReaction(BodyReactionState st)
        {
            var scene = st.Scene;
            scene.Evaluate(w => CalculateChanceOfBeShapeshifter(w.Visible ? w.Control : null, w.Look), KnownDead);

            string situation = scene.Describe(LookOf, ShapeshiftDurationToWait);
            Brain.AddObservation(scene.Summary(LookOf), scene.Body.Position, true);
            LogManager.LogDebug($"[LLM-Assistence] [Body] {scene.Level} ({scene.Confidence:F2}) cues: {string.Join(",", scene.SceneCues)}");

            if (scene.Level == BodyConfidenceLevel.High)
            {
                SetBodyPhase(st, BodyPhase.Report, REPORT_TIMEOUT);
                return;
            }

            st.Call = InGameLlmCall<BodyLlmAnswer>.Start("body", BodyLlmSystemPrompt,
                BuildBodyLlmUserPrompt(scene, situation), LLM_BODY_TIMEOUT - 0.5f);

            if (st.Call != null)
            {
                StopMoving();
                SetBodyPhase(st, BodyPhase.AwaitLlm, LLM_BODY_TIMEOUT);
                return;
            }

            ApplyBodyReaction(st, FallbackBodyReaction(scene), "no LLM (dry run)");
        }

        protected virtual BodyReaction FallbackBodyReaction(BodyScene scene)
        {
            var shifter = scene.LikelyShapeshifter();
            float? duration = ShapeshiftDurationToWait;
            if (scene.Level == BodyConfidenceLevel.Low && shifter != null && duration.HasValue)
                return BodyReaction.Wait(Mathf.Min(duration.Value + 1f, 12f), $"Person {shifter.Label} may be a Shapeshifter");
            return BodyReaction.Report();
        }

        protected virtual void ApplyBodyReaction(BodyReactionState st, BodyReaction reaction, string source)
        {
            LogManager.LogDebug($"[LLM-Assistence] [Body] {source}: {reaction}");
            string why = string.IsNullOrWhiteSpace(reaction.Reason) ? "" : $" ({reaction.Reason})";
            string bodyLook = LookOf(st.Scene.Body.PlayerId);
            string text = reaction.Kind switch
            {
                BodyReactionKind.Wait => $"Decided to wait near the body of {bodyLook} for {Mathf.Clamp(reaction.Seconds, 1.5f, 15f):F0}s before reporting{why}",
                BodyReactionKind.Follow => $"Decided to follow Person {reaction.Person} before reporting the body of {bodyLook}{why}",
                BodyReactionKind.Leave => $"Walked away from the body of {bodyLook} without reporting it{why}",
                _ => null // the report itself is logged when it happens
            };
            if (text != null) Brain.AddObservation(text, st.Scene.Body.Position, true);

            switch (reaction.Kind)
            {
                case BodyReactionKind.Wait:
                    SetBodyPhase(st, BodyPhase.Wait, Mathf.Clamp(reaction.Seconds, 1.5f, 15f));
                    break;

                case BodyReactionKind.Follow:
                    var target = st.Scene.WitnessByLabel(reaction.Person);
                    if (target?.Control == null)
                    {
                        SetBodyPhase(st, BodyPhase.Report, REPORT_TIMEOUT);
                        break;
                    }
                    float seconds = Mathf.Clamp(reaction.Seconds, 2f, 15f);
                    SetBodyPhase(st, BodyPhase.Follow, seconds);
                    st.Follow = new FollowState { Control = target.Control, LastPos = target.LastPosition, Until = Time.time + seconds };
                    break;

                case BodyReactionKind.Leave:
                    WalkAwayFrom(st.Scene.Body.Position);
                    SetBodyPhase(st, BodyPhase.Leave, 0f);
                    break;

                default:
                    SetBodyPhase(st, BodyPhase.Report, REPORT_TIMEOUT);
                    break;
            }
        }

        protected static void SetBodyPhase(BodyReactionState st, BodyPhase phase, float seconds)
        {
            st.Phase = phase;
            st.PhaseStarted = Time.time;
            st.PhaseUntil = Time.time + seconds;
            st.NextRepath = 0f;
        }

        protected virtual bool FinishBodyReaction(BodyReactionState st)
        {
            st.Call?.Cancel();
            if (CurrentBodyReaction == st) CurrentBodyReaction = null;
            return true;
        }
    }
}
