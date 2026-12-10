using System.Linq;
using AMG.Utilities;
using AmongUs.GameOptions;
using UnityEngine;

namespace AMG.Models.LLMAssistence
{
    public partial class LLMDefaultAssistence
    {
        public float ShapeshifterSenseWeight = 0.12f;

        protected static bool ShapeshifterPossible
        {
            get
            {
                if (Utils.IsFreePlay) return true; // freeplay settings have 0 of every role, but you pick the role yourself
                var roles = GameOptionsManager.Instance?.currentNormalGameOptions?.RoleOptions;
                if (roles == null) return true;
                return roles.GetNumPerGame(RoleTypes.Shapeshifter) > 0 && roles.GetChancePerGame(RoleTypes.Shapeshifter) > 0;
            }
        }

        public float MaxShapeshifterChaseSeconds = 25f;
        protected float? ShapeshiftDurationToWait
        {
            get
            {
                float duration = GameOptionsManager.Instance?.CurrentGameOptions?.GetFloat(FloatOptionNames.ShapeshifterDuration) ?? 0f;
                if (duration <= 0f || duration > MaxShapeshifterChaseSeconds) return null;
                return duration;
            }
        }

        // 0..1, how much the agent thinks this LOOK (apparent player) is an impostor.
        protected virtual float ImpostorSuspicionOf(byte look)
        {
            float suspicion = 0.15f;
            if (SuspectPlayers.Contains(look)) suspicion = 0.7f;
            else if (TrustPlayers.Contains(look)) suspicion = 0.05f;

            if (VentsSeen.Any(v => v.ApparentId == look)) suspicion = Mathf.Max(suspicion, 0.85f);
            return suspicion;
        }

        // suspect = the player as the agent SEES him (the look). Looks at every character on screen with that look.
        protected virtual float CalculateChanceOfBeShapeshifter(AMGPlayerData suspect)
        {
            if (suspect == null) return 0f;

            var onScreen = (Brain.NearbyPlayersInVision ?? [])
                .Where(p => p != null && p.Data != null && !p.Data.IsDead && ApparentId(p) == suspect.PlayerId)
                .ToList();

            if (onScreen.Count == 0) return CalculateChanceOfBeShapeshifter(null, suspect.PlayerId);
            return onScreen.Max(p => CalculateChanceOfBeShapeshifter(p, suspect.PlayerId));
        }

        protected virtual float CalculateChanceOfBeShapeshifter(PlayerControl seen, byte look, float extra = 0f)
        {
            if (seen != null && SawTransform(seen)) return 1f;

            bool visualProof = seen != null && (KnownDead.Contains(look) || VisibleWithLook(look) > 1);
            if (!ShapeshifterPossible && !visualProof) return 0f;

            float chance = 0f;
            void Add(float p) => chance = 1f - (1f - chance) * (1f - Mathf.Clamp01(p));

            // looks like someone the agent knows is dead (e.g. copied the victim and killed him)
            if (seen != null && KnownDead.Contains(look)) Add(0.97f);

            // same person in two places at once: one of the two is the Shapeshifter (50/50 before anything else)
            if (seen != null && VisibleWithLook(look) > 1) Add(0.5f);
            else if (SawDuplicateRecently(look)) Add(0.35f);

            // was somewhere else a moment ago and could not have walked here (or used a vent)
            if (SawImpossibleTravel(look)) Add(0.55f);

            // the agent's own opinion of him
            Add(ImpostorSuspicionOf(look) * 0.3f);

            Add(extra);

            // feels a bad energy from a player who really is disguised
            if (seen != null && seen.CurrentOutfitType == PlayerOutfitType.Shapeshifted) Add(ShapeshifterSenseWeight);

            return chance;
        }
    }
}
