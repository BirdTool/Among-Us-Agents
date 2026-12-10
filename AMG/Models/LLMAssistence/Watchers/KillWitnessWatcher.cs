using System;
using System.Collections.Generic;
using System.Linq;
using AMG.Models.Signals;
using AMG.Utilities;
using UnityEngine;

namespace AMG.Models.LLMAssistence
{
    public partial class LLMDefaultAssistence
    {
        public float ChaseShapeshifterThreshold = 0.6f;
        protected const float KILL_BODY_LOOKUP_SECONDS = 1.5f;
        protected const float KILL_CHASE_FRESH_SECONDS = 2f; // older than this, the killer is gone: just report
        protected const float TIME_TO_REACT_KILL = 0.9f;
        protected const float DISTURB_TIME_TO_REACT_KILL = 1.2f;

        protected class SeenKill
        {
            public PlayerControl Actor;   // the character on screen that killed
            public byte KillerLook;       // how he looked
            public byte VictimId;
            public int OtherWitnesses;    // alive people in sight besides killer and victim
            public float Time;
        }

        protected enum KillPhase { React, Chase, Report }

        protected class KillReactionState(SeenKill kill, RoundDeadBody body) : MoveState
        {
            public SeenKill Kill { get; } = kill;
            public RoundDeadBody Body { get; } = body;
            public KillPhase Phase;
            public KillPhase AfterReaction; // what it does once the reaction time is over
            public float PhaseUntil;
            public float ChaseSeconds;
            public FollowState Chase;
        }

        private readonly Queue<SeenKill> _pendingKills = new();
        private readonly HashSet<byte> _killBodies = [];
        protected KillReactionState CurrentKillReaction { get; private set; }

        protected bool HasPendingKill => _pendingKills.Count > 0;
        protected bool IsKillBody(byte playerId) => _killBodies.Contains(playerId);

        protected void ResetKillReactions()
        {
            _pendingKills.Clear();
            _killBodies.Clear();
            CurrentKillReaction = null;
        }

        public virtual void OnSawKill(KillSignal signal)
        {
            if (signal?.Actor == null || signal.Target == null) return;

            byte killer = signal.Actor.PlayerId, victim = signal.Target.PlayerId;
            int others = (Brain.NearbyPlayersInVision ?? []).Count(p =>
                p != null && p.Data != null && !p.Data.IsDead && p.PlayerId != killer && p.PlayerId != victim);

            KnownDead.Add(victim);
            _killBodies.Add(victim);
            _pendingKills.Enqueue(new SeenKill
            {
                Actor = signal.Actor,
                KillerLook = ApparentId(signal.Actor),
                VictimId = victim,
                OtherWitnesses = others,
                Time = Time.time
            });
        }

        protected virtual bool InterruptForKill()
        {
            if (!HasPendingKill || CurrentBodyReaction == null) return false;
            LogManager.LogDebug("[LLM-Assistence] [Kill] interrupting the body reaction");
            CancelBodyReaction(true);
            return true;
        }

        protected virtual Func<bool> KillWitnessWatcher()
        {
            if (!HasPendingKill) return null;
            if (Brain.IsDead || Brain.IsImpostor)
            {
                _pendingKills.Clear();
                return null;
            }

            var kill = _pendingKills.Peek();
            var body = Utils.Round.CurrentRoundDeadBodies?.FirstOrDefault(b => b != null && b.PlayerId == kill.VictimId);
            if (body == null)
            {
                if (Time.time - kill.Time > KILL_BODY_LOOKUP_SECONDS)
                {
                    _pendingKills.Dequeue();
                    _killBodies.Remove(kill.VictimId);
                }
                return null;
            }
            _pendingKills.Dequeue();
            Brain.CancelCurrentTask();

            float extra = 0f;
            if (kill.OtherWitnesses >= 2) extra = 0.35f;        // killed in front of everyone: only a disguise makes that safe
            if (kill.KillerLook == kill.VictimId) extra = 0.95f; // looked like the victim himself

            float chance = CalculateChanceOfBeShapeshifter(kill.Actor, kill.KillerLook, extra);
            float? duration = ShapeshiftDurationToWait;
            bool fresh = Time.time - kill.Time <= KILL_CHASE_FRESH_SECONDS;

            var st = new KillReactionState(kill, body);
            CurrentKillReaction = st;

            // the reaction time counts from the moment it saw the kill, not from when the body got registered
            float reaction = Utils.GetDisturbTime(TIME_TO_REACT_KILL, DISTURB_TIME_TO_REACT_KILL);
            st.Phase = KillPhase.React;
            st.PhaseUntil = kill.Time + reaction;

            if (fresh && chance >= ChaseShapeshifterThreshold && duration.HasValue)
            {
                st.AfterReaction = KillPhase.Chase;
                // he copied someone at most `duration` seconds before the kill: the disguise ends before that
                st.ChaseSeconds = Mathf.Max(1f, duration.Value + 2f - (Time.time - kill.Time) - reaction);
                Brain.AddObservation($"The killer who looks like {LookOf(kill.KillerLook)} is probably a disguised Shapeshifter ({chance:P0}): chasing him until he reverts", body.Position, true);
            }
            else
            {
                st.AfterReaction = KillPhase.Report;
            }

            LogManager.LogDebug($"[LLM-Assistence] [Kill] killer look {LookOf(kill.KillerLook)}, shapeshifter {chance:F2}, " +
                                $"duration {(duration.HasValue ? duration.Value.ToString("F0") : "inf")} -> {st.Phase}");

            return () => StepKillReaction(st);
        }

        protected virtual bool StepKillReaction(KillReactionState st)
        {
            if (CurrentKillReaction != st) return true; // reset by a meeting
            if (Utils.IsMeeting || Brain.IsDead || st.Body.ReportedByPlayerId != null || st.Body.IsDissolved)
                return FinishKillReaction(st);

            switch (st.Phase)
            {
                case KillPhase.React:
                    StopMoving();
                    if (Time.time < st.PhaseUntil) return false;

                    st.NextRepath = 0f;
                    if (st.AfterReaction == KillPhase.Chase)
                    {
                        st.Phase = KillPhase.Chase;
                        st.Chase = new FollowState
                        {
                            Control = st.Kill.Actor,
                            LastPos = st.Kill.Actor.GetTruePosition(),
                            Started = st.Kill.Time, // a vent/revert right after the kill still counts
                            Until = Time.time + st.ChaseSeconds
                        };
                    }
                    else
                    {
                        st.Phase = KillPhase.Report;
                        st.PhaseUntil = Time.time + REPORT_TIMEOUT;
                    }
                    return false;

                case KillPhase.Chase:
                    if (FollowStep(st.Chase, st))
                    {
                        if (!SawTransform(st.Chase.Control, st.Chase.Started)) // a revert is already in the timeline (Sightings)
                            Brain.AddObservation($"Stopped chasing the killer who looks like {LookOf(st.Kill.KillerLook)} (did not see him revert)", Brain.Vector2Position, true);
                        st.Phase = KillPhase.Report;
                        st.PhaseUntil = Time.time + REPORT_TIMEOUT;
                        st.NextRepath = 0f;
                    }
                    return false;

                case KillPhase.Report:
                default:
                    return ReportBodyStep(st.Body, st, st.PhaseUntil) && FinishKillReaction(st);
            }
        }

        protected virtual bool FinishKillReaction(KillReactionState st)
        {
            if (CurrentKillReaction == st) CurrentKillReaction = null;
            return true;
        }
    }
}
