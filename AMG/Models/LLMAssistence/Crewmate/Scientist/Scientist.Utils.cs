namespace AMG.Models.LLMAssistence.Crewmate
{
    public sealed partial class ScientistAssistence
    {
        private ScientistRole GetScientistRole() => Brain.Agent?.Data?.Role?.TryCast<ScientistRole>();

        public static void OpenVitals(ScientistRole role) { if (!IsVitalsOpen(role)) role?.UseAbility(); }
        public static void CloseVitals(ScientistRole role) { if (IsVitalsOpen(role)) role?.minigame?.Close(); }
        public static bool CanOpenVitals(ScientistRole role) => role != null && !role.IsCoolingDown && role.currentCharge > 0f;
        public static bool IsVitalsOpen(ScientistRole role) => role?.minigame != null;
        public static float RemainingCooldown(ScientistRole role) => role?.currentCooldown ?? 0;
        public static float BatteryCharge(ScientistRole role) => role?.currentCharge ?? 0;
    }
}