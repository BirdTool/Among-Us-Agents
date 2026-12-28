using System.Collections.Generic;
using System.Linq;
using AMG.Models.Signals;
using AMG.Patches.Gameplay.Signals;
using AMG.Utilities;
using AmongUs.GameOptions;
using UnityEngine;

namespace AMG.Models.LLMAssistence
{
    public partial class LLMDefaultAssistence
    {
        public float SightingsInterval = 0.2f;
        public float RecentSightingWindow = 30f;
        public float ImpossibleTravelMemory = 20f;
        public float DuplicateMemory = 12f;
        public float TransformMemory = 60f;
        public float VentMemory = 15f;

        protected class Sighting
        {
            public PlayerControl Control;
            public Vector2 Position;
            public float Time;
        }

        protected class VentSighting
        {
            public byte? ApparentId; // null when nobody could be identified (invisible Phantom)
            public PlayerControl Control;
            public Vector2 Position;
            public float Time;
            public bool Leaving;
        }

        protected class TransformSighting
        {
            public PlayerControl Control;
            public byte From; // look before
            public byte To;   // look after
            public Vector2 Position;
            public float Time;
        }

        private float _nextSightingsTick;
        protected readonly Dictionary<byte, Sighting> _lastSeen = [];             // apparent id -> last sighting
        private readonly Dictionary<byte, float> _impossibleTravelAt = [];      // apparent id -> when
        private readonly Dictionary<byte, float> _duplicateLoggedAt = [];       // timeline throttle
        private readonly HashSet<byte> _deadWalkingLogged = [];                 // once per look per round
        private readonly Dictionary<byte, float> _duplicateSeenAt = [];         // apparent id -> when
        private readonly Dictionary<byte, byte> _lookOnScreen = [];
        protected readonly List<TransformSighting> TransformsSeen = [];
        protected readonly List<VentSighting> VentsSeen = [];
        protected readonly HashSet<byte> KnownDead = [];

        public static byte ApparentId(PlayerControl player)
        {
            if (player == null) return byte.MaxValue;
            if (player.CurrentOutfitType != PlayerOutfitType.Shapeshifted) return player.PlayerId;

            if (ImpostorAbilitySignals.TryGetPlayerShapeshiftTarget(player.PlayerId, out byte target)) return target;

            string shownName = player.CurrentOutfit?.PlayerName;
            foreach (var other in PlayerControl.AllPlayerControls)
            {
                if (other == null || other == player || other.Data == null) continue;
                if (other.Data.PlayerName == shownName) return other.PlayerId;
            }
            return player.PlayerId;
        }

        protected static string LookOf(byte apparentId)
        {
            var data = AMGPlayers.GetPlayer(apparentId);
            return data?.PlayerColour ?? $"player {apparentId}";
        }

        protected float MaxPlayerSpeed
        {
            get
            {
                float mod = GameOptionsManager.Instance?.CurrentGameOptions?.GetFloat(FloatOptionNames.PlayerSpeedMod) ?? 1f;
                float baseSpeed = Brain?.Agent?.MyPhysics != null ? Brain.Agent.MyPhysics.Speed : 2.5f;
                return baseSpeed * 1.75f * Mathf.Max(1f, mod) * 1.15f;
            }
        }

        protected virtual void SightingsTick()
        {
            if (Brain == null || Brain.Agent == null || Utils.IsMeeting || Utils.IsExiling) return;
            if (Time.time < _nextSightingsTick) return;
            _nextSightingsTick = Time.time + SightingsInterval;

            foreach (var body in Brain.NearbyBodiesInVision ?? [])
                if (body != null) KnownDead.Add(body.PlayerId);

            var visible = Brain.NearbyPlayersInVision ?? [];
            var byLook = new Dictionary<byte, List<PlayerControl>>();

            foreach (var player in visible)
            {
                if (player == null || player.Data == null || player.Data.IsDead) continue;
                byte look = ApparentId(player);

                if (_lookOnScreen.TryGetValue(player.PlayerId, out byte before) && before != look)
                {
                    OnSawTransform(player, before, look);
                    _lastSeen.Remove(before);
                }
                _lookOnScreen[player.PlayerId] = look;

                if (!byLook.TryGetValue(look, out var list)) byLook[look] = list = [];
                list.Add(player);
            }

            var onScreen = new HashSet<byte>(visible.Where(p => p != null).Select(p => p.PlayerId));
            foreach (var gone in _lookOnScreen.Keys.Where(id => !onScreen.Contains(id)).ToList())
                _lookOnScreen.Remove(gone);

            foreach (var (look, players) in byLook)
            {
                if (KnownDead.Contains(look) && _deadWalkingLogged.Add(look))
                {
                    Vector2 at = players[0].GetTruePosition();
                    AddObservation(null, look, at.GetClosestNode().Room, at,
                        $"Saw someone who looks like {LookOf(look)}, but {LookOf(look)} is dead: a disguised Shapeshifter", true, true);
                }

                if (players.Count > 1)
                {
                    _duplicateSeenAt[look] = Time.time;
                    if (!_duplicateLoggedAt.TryGetValue(look, out var logged) || Time.time - logged > DuplicateMemory)
                    {
                        _duplicateLoggedAt[look] = Time.time;
                        Vector2 at = players[0].GetTruePosition();
                        AddObservation(null, look, at.GetClosestNode().Room, at,
                            $"Saw {players.Count} players who all look like {LookOf(look)} at the same time: one of them is a disguised Shapeshifter", true, true);
                    }
                    continue;
                }

                var player = players[0];
                Vector2 pos = player.GetTruePosition();

                if (_lastSeen.TryGetValue(look, out var last))
                {
                    float dt = Time.time - last.Time;
                    float dist = Vector2.Distance(last.Position, pos);
                    // straight distance is the shortest possible route: if even that is too far, he could not walk it
                    if (dt < RecentSightingWindow && dist > MaxPlayerSpeed * dt + 1.0f)
                    {
                        if (!SawImpossibleTravel(look))
                            AddObservation(null, look, pos.GetClosestNode().Room, pos,
                                $"Saw {LookOf(look)} here, but {dt:F0}s ago {LookOf(look)} was in {last.Position.GetClosestNode().Room}: too far to walk (used a vent, or one of them is a disguised Shapeshifter)", false, true);
                        _impossibleTravelAt[look] = Time.time;
                    }
                }

                _lastSeen[look] = new Sighting { Control = player, Position = pos, Time = Time.time };
            }
        }

        protected virtual void OnSawTransform(PlayerControl player, byte from, byte to)
        {
            Vector2 pos = player.GetTruePosition();
            TransformsSeen.Add(new TransformSighting { Control = player, From = from, To = to, Position = pos, Time = Time.time });

            string text = $"Saw {LookOf(from)} SS into {LookOf(to)} (Shapeshifter)";
            AddObservation(null, to, pos.GetClosestNode().Room, pos, text, true, true);
        }

        public virtual void OnSawVent(VentSignal signal)
        {
            if (signal?.Player == null) return;
            VentsSeen.Add(new VentSighting
            {
                // The look witnesses saw; null for an invisible Phantom / unmatched disguise.
                ApparentId = signal.ApparentPlayer?.PlayerId,
                Control = signal.Player,
                Position = signal.Position,
                Time = Time.time,
                Leaving = signal.IsLeaving
            });
            VentsSeen.RemoveAll(v => Time.time - v.Time > VentMemory * 4f);
        }

        protected bool SawImpossibleTravel(byte look) => _impossibleTravelAt.TryGetValue(look, out var at) && Time.time - at <= ImpossibleTravelMemory;

        protected bool SawDuplicateRecently(byte look) => _duplicateSeenAt.TryGetValue(look, out var at) && Time.time - at <= DuplicateMemory;

        protected int VisibleWithLook(byte look)
            => (Brain.NearbyPlayersInVision ?? []).Count(p => p != null && p.Data != null && !p.Data.IsDead && ApparentId(p) == look);

        protected bool SawTransform(PlayerControl player, float since = float.NegativeInfinity)
            => player != null && TransformsSeen.Any(t => t.Control != null && t.Control.PlayerId == player.PlayerId
                                                         && t.Time >= since && Time.time - t.Time <= TransformMemory);

        protected VentSighting LastVentNear(Vector2 position, float radius, float maxAge)
            => VentsSeen.LastOrDefault(v => Time.time - v.Time <= maxAge && Vector2.Distance(v.Position, position) <= radius);

        protected virtual void ResetSightingsForMeeting()
        {
            _lastSeen.Clear();
            _impossibleTravelAt.Clear();
            _duplicateSeenAt.Clear();
            _duplicateLoggedAt.Clear();
            _deadWalkingLogged.Clear();
            _lookOnScreen.Clear();
            VentsSeen.Clear();
            TransformsSeen.RemoveAll(t => Time.time - t.Time > TransformMemory);

            foreach (var dead in AMGPlayers.DeadPlayers) KnownDead.Add(dead.PlayerId);
        }
    }
}
