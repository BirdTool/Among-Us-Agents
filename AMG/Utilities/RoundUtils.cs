using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace AMG.Utilities
{
    public static partial class Utils
    {
        public static class Round
        {
            private static readonly List<GameRound> Rounds = [];

            public static GameRound CurrentRound => Rounds.Count > 0 ? Rounds.Last() : null;
            public static List<RoundDeadBody> CurrentRoundDeadBodies => CurrentRound?.Bodies;
            public static int CurrentRoundNumber => CurrentRound?.Number ?? -1;

            public static GameRound DiscussedRound
                => (IsMeeting || IsExiling) && Rounds.Count >= 2 ? Rounds[^2] : CurrentRound;
            public static int DiscussedRoundNumber => DiscussedRound?.Number ?? -1;

            public static void AddRound()
            {
                int roundNumber = Rounds.Count + 1;
                Rounds.Add(new GameRound { Number = roundNumber });
            }

            public static void AddDeadBody(RoundDeadBody body)
            {
                if (CurrentRound == null) return;
                CurrentRound.Bodies.Add(body);
            }

            public static void RemoveNonDeadBodies()
            {
                if (CurrentRoundDeadBodies == null || CurrentRoundDeadBodies.Count == 0) return;
                foreach (var body in CurrentRoundDeadBodies.ToList())
                {
                    var player = GameData.Instance?.GetPlayerById(body.PlayerId);
                    if (player == null || !player.IsDead) CurrentRoundDeadBodies.Remove(body);
                }
            }

            public static void ClearRounds()
            {
                Rounds.Clear();
            }
        }
    }

    public class GameRound
    {
        public int Number;
        public List<RoundDeadBody> Bodies = [];
        public byte? MeetingCalledBy; // who reported a body or pressed the button to end this round (the meeting screen shows it)
    }

    public class RoundDeadBody
    {
        public byte PlayerId { get; set; }
        public byte? ReportedByPlayerId { get; set; } = null;
        public float TimeOfDeath { get; set; } = Time.time;
        public float? TimeOfReport { get; set; } = null;
        public Vector2 Position { get; set; }
        public bool IsViper { get; set; } = false;
        
        public bool DiedDuringMeeting { get; set; } = false;

        public float TimeBetweenDeathAndReport => TimeOfReport.HasValue ? TimeOfReport.Value - TimeOfDeath : -1f;
        public float TimeSinceDeath => Time.time - TimeOfDeath;

        public float TimeOfDissolve => GameOptionsManager.Instance.CurrentGameOptions.GetFloat(AmongUs.GameOptions.FloatOptionNames.ViperDissolveTime);
        public bool IsDissolved => IsViper && TimeOfDeath + TimeOfDissolve <= Time.time;
    }
}