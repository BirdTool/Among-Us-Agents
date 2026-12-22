using UnityEngine;

namespace AMG.Utilities
{
    public static class PostMeetingGrace
    {
        public const float SettleSeconds = 4f;
        private const float ReportPendingSeconds = 3f;
        public const float QuickMeetingSeconds = 10f;
        public const float SimultaneousKillSeconds = 1f;

        private static float _reportPendingUntil;
        private static bool _wasBusy;

        public static float LastEndedAt { get; private set; } = float.NegativeInfinity;
        public static float LastMeetingGapSeconds { get; private set; } = float.PositiveInfinity;
        public static bool LastMeetingWasQuick => LastMeetingGapSeconds <= QuickMeetingSeconds;

        private static bool SpawnMinigameActive
            => Utils.IsAirshipMap && SpawnInMinigame.Instance != null && SpawnInMinigame.Instance.isActiveAndEnabled;

        public static bool IsBusy => Utils.IsMeeting || Utils.IsExiling || SpawnMinigameActive || Time.time < _reportPendingUntil;

        public static bool IsSettling => !IsBusy && Time.time - LastEndedAt < SettleSeconds;
        public static bool IsUnreliable => IsBusy || IsSettling;

        public static void MarkReport() => _reportPendingUntil = Time.time + ReportPendingSeconds;

        public static void Tick()
        {
            bool busy = IsBusy;
            if (_wasBusy && !busy) LastEndedAt = Time.time;
            _wasBusy = busy;
        }

        public static void OnMeetingStart() => LastMeetingGapSeconds = Time.time - LastEndedAt;

        public static void Reset()
        {
            _reportPendingUntil = 0f;
            _wasBusy = false;
            LastEndedAt = float.NegativeInfinity;
            LastMeetingGapSeconds = float.PositiveInfinity;
        }
    }
}
