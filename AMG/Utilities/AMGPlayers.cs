using System.Collections.Generic;
using System.Linq;
using AmongUs.GameOptions;
using UnityEngine;

namespace AMG.Utilities
{
    public static class AMGPlayers
    {
        private static List<AMGPlayerData> Players { get; set; } = [];
        private static readonly List<MeetingResult> _meetings = [];
        private static int _meetingCounter;

        // Called when a meeting starts, so its result gets the right number even if it is reported twice.
        public static void BeginMeeting() => _meetingCounter++;

        public static IReadOnlyList<MeetingResult> Meetings => _meetings;

        public static List<AMGPlayerData> SetAllPlayers()
        {
            Players.Clear();
            _meetings.Clear();
            _meetingCounter = 0;
            foreach (PlayerControl player in PlayerControl.AllPlayerControls)
            {
                if (player != null && player.Data != null)
                {
                    Players.Add(new AMGPlayerData(player));
                }
            }
            return Players;
        }

        // No Freeplay os jogadores nascem depois do ShipStatus.Start, então registramos sob demanda.
        public static AMGPlayerData Register(PlayerControl player)
        {
            if (player == null || player.Data == null) return null;

            Players.RemoveAll(p => p.PlayerId == player.PlayerId);
            var data = new AMGPlayerData(player);
            Players.Add(data);
            return data;
        }

        public static List<AMGPlayerData> AlivePlayers => [.. Players.Where(p => p.IsAlive)];
        public static List<AMGPlayerData> DeadPlayers => [.. Players.Where(p => p.IsDead)];
        public static List<AMGPlayerData> AllPlayers => Players;

        public static List<AMGPlayerData> Crewmates => [.. Players.Where(p => !IsImpostorRole(p.CurrentRole))];
        public static List<AMGPlayerData> Impostors => [.. Players.Where(p => IsImpostorRole(p.CurrentRole))];

        public static bool ConfirmEjects
            => GameOptionsManager.Instance != null
               && GameOptionsManager.Instance.CurrentGameOptions.GetBool(BoolOptionNames.ConfirmImpostor);

        public static MeetingResult RecordMeetingResult(NetworkedPlayerInfo exiled, bool tie, bool wasOverruled = false)
        {
            // One result per meeting. If the game reports the same meeting twice (e.g. an overrule after the vote),
            // the later report replaces the earlier one instead of counting as a new meeting.
            int number = _meetingCounter > 0 ? _meetingCounter : _meetings.Count + 1;
            var existing = _meetings.FirstOrDefault(m => m.Number == number);
            if (existing != null)
            {
                _meetings.Remove(existing);
                if (existing.EjectedId is byte oldId && GetPlayer(oldId) is { } old)
                {
                    old.HasBeenEjected = false;
                    old.EjectedInMeeting = null;
                    old.EjectedWasImpostor = null;
                }
            }

            bool confirm = ConfirmEjects;
            var result = new MeetingResult
            {
                Number = number,
                Overruled = wasOverruled,
                Tie = tie,
                // a Judge ruling can eject someone even when the votes were tied
                EjectedId = exiled != null && (wasOverruled || !tie) ? exiled.PlayerId : null,
                ConfirmEjects = confirm,
                EjectedWasImpostor = confirm && exiled != null && (wasOverruled || !tie) && exiled.Role != null ? exiled.Role.IsImpostor : null,
            };
            _meetings.Add(result);

            if (result.EjectedId is byte id)
            {
                var data = GetPlayer(id);
                if (data != null)
                {
                    data.HasBeenEjected = true;
                    data.EjectedInMeeting = result.Number;
                    data.EjectedWasImpostor = result.EjectedWasImpostor;
                }
            }
            return result;
        }

        public static AMGPlayerData GetPlayer(byte playerId) => Players.FirstOrDefault(p => p.PlayerId == playerId);
        public static AMGPlayerData GetPlayer(PlayerControl player) => player == null ? null : GetPlayer(player.PlayerId);

        private static bool IsImpostorRole(RoleTypes role)
        {
            return role == RoleTypes.Impostor || role == RoleTypes.Viper || role == RoleTypes.Shapeshifter || role == RoleTypes.Phantom || role == RoleTypes.ImpostorGhost;
        }
    }

    public class MeetingResult
    {
        public int Number { get; init; }
        public bool Tie { get; init; }
        public bool Overruled { get; init; }
        public byte? EjectedId { get; init; }
        public bool ConfirmEjects { get; init; }
        public bool? EjectedWasImpostor { get; init; }
    }

    public class AMGPlayerData
    {
        private RoleTypes _lastKnownRole;

        public AMGPlayerData(PlayerControl player)
        {
            PlayerId = player.PlayerId;
            _name = player.Data.PlayerName;
            _colour = Utils.Colours.ColourOf(player);
            ClientId = player.GetClientId();
            FirstRole = player.Data.Role != null ? player.Data.Role.Role : RoleTypes.Crewmate;
            _lastKnownRole = FirstRole;
        }

        public byte PlayerId { get; }

        private string _name;
        public string PlayerName
        {
            get
            {
                string live = Data?.PlayerName;
                if (!string.IsNullOrEmpty(live)) _name = live;
                return _name;
            }
        }

        private string _colour;
        public string PlayerColour
        {
            get
            {
                var outfit = Data?.DefaultOutfit;
                if (outfit != null)
                {
                    string live = Utils.Colours.ColourOfId(outfit.ColorId);
                    if (live.Length > 0) _colour = live;
                }
                return _colour;
            }
        }
        public int ClientId { get; }
        public RoleTypes FirstRole { get; }

        // The PlayerControl is destroyed when the player leaves, so it is looked up each time instead of stored.
        public PlayerControl Player => Utils.Players.GetPlayerByPlayerId(PlayerId);

        public NetworkedPlayerInfo Data => GameData.Instance?.GetPlayerById(PlayerId);

        public RoleTypes CurrentRole
        {
            get
            {
                if (Data != null && Data.Role != null) _lastKnownRole = Data.Role.Role;
                return _lastKnownRole;
            }
        }

        public bool Left => Data == null || Data.Disconnected;
        public bool IsAlive => Data != null && !Data.IsDead && !Data.Disconnected;
        public bool IsDead => Data != null && Data.IsDead;

        public Vector2? Vector2Position => Player?.GetTruePosition();
        public Vector2 Vector2PosNotNull => Player.GetTruePosition();

        public bool HasBeenEjected { get; set; } = false;
        public int? EjectedInMeeting { get; set; }
        // only filled when "Confirm Ejects" was on
        public bool? EjectedWasImpostor { get; set; }

        // What EVERY player at the table knows about this player: safe to give to the LLM.
        public string PublicStatus
        {
            get
            {
                if (Left) return IsDead || HasBeenEjected ? "left the game (already dead)" : "left the game (disconnected, out of the game)";
                if (!IsDead) return "alive";
                if (!HasBeenEjected) return "dead (killed)";

                string meeting = EjectedInMeeting.HasValue ? $" in meeting #{EjectedInMeeting}" : string.Empty;
                return EjectedWasImpostor switch
                {
                    true => $"dead (ejected{meeting}, WAS an Impostor)",
                    false => $"dead (ejected{meeting}, was NOT an Impostor)",
                    _ => $"dead (ejected{meeting}, role not revealed)",
                };
            }
        }

        public readonly List<PlayerRoomTracker> PlayerRoomHistory = [];

        public void AddRoomHistory()
        {
            PlayerRoomHistory.Add(new PlayerRoomTracker(Player.GetTruePosition().GetClosestNode().Room, Utils.Round.CurrentRound.Number) { Position = Player.GetTruePosition() });
        }
    }

    public class PlayerRoomTracker(SystemTypes room, int round)
    {
        public SystemTypes Room = room;
        public int Round = round;
        public Vector2 Position;
        public float Time = (float)Utils.SecondsSinceShipStart;
    }
}
