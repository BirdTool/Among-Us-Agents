using AMG.Utilities;
using UnityEngine;

namespace AMG.Models.LLMAssistence
{
    public partial class LLMDefaultAssistence
    {
        protected virtual float CalculateChanceOfBeShapeshifter(AMGPlayerData suspect)
        {
            var control = suspect.Player;
            if (control == null) return 0f;

            float chance = 0f;
            void Add(float p) => chance = 1f - (1f - chance) * (1f - Mathf.Clamp01(p));

            // TODO

            return chance;
        }
    }
}