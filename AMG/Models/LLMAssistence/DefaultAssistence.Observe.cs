using System;
using System.Collections.Generic;
using System.Linq;
using AMG.Enums.ChatServiceEnums;
using AMG.Utilities;
using AMG.Utilities.MapUtils.TasksUtils;
using AmongUs.GameOptions;
using UnityEngine;

namespace AMG.Models.LLMAssistence
{
    public enum ObserveKind
    {
        Player,
        VisualTask,
        Crowd
    }

    public class ObserveTarget
    {
        public ObserveKind Kind { get; init; }
        public AMGPlayerData Player { get; init; }
        public TaskTypes? Task { get; init; }
        public Vector2 Position { get; init; }
        public SystemTypes Room { get; init; }
        // The LLM asked to go see it (e.g. someone called everybody to watch a visual in a meeting)
        public bool Explicit { get; init; }
    }

    // What the agent saw. The text also goes to the brain timeline, so the LLM can use it in a later meeting.
    public class ObservationRecord
    {
        public int Round { get; init; }
        public float Time { get; init; }
        public EvidenceEnum? Evidence { get; init; }
        public byte? PlayerId { get; init; }
        public SystemTypes Room { get; init; }
        public string Text { get; init; }
        // false = only a hint (e.g. possible fake task), never a proof
        public bool Certain { get; init; }
    }

    public partial class LLMDefaultAssistence
    {
        // ---- Tuning ----
        public int CrowdMinPlayers = 3;
        public float CrowdWatchSeconds = 4f;
        public float ExplicitObserveGiveUpSeconds = 15f; // waiting at a requested visual and nobody does it
        public float WatchConsoleRadius = 1.6f; // how close to the console a player must stand to count as doing the task
        public float ObserveArriveDistance = 3.5f;
        public float ConsoleConfirmSeconds = 1.7f; // same console this long = he used it
        public float ConsoleStepRadius = 2.0f;
        public float DownloadFirstCheckSeconds = 40f; // the ship starts before the received cargo shows up

        private class VisualTaskInfo(float watchSeconds, bool needsVisualOption, EvidenceEnum? evidence, string label)
        {
            public float WatchSeconds { get; } = watchSeconds;
            public bool NeedsVisualOption { get; } = needsVisualOption;
            public EvidenceEnum? Evidence { get; } = evidence;
            public string Label { get; } = label;
        }

        private static readonly Dictionary<TaskTypes, VisualTaskInfo> VisualTaskTable = new()
        {
            [TaskTypes.ClearAsteroids] = new(5f, true, EvidenceEnum.ClearedByAsteroids, "Clear Asteroids"),
            [TaskTypes.EmptyGarbage] = new(4f, true, EvidenceEnum.ClearedByTrash, "Empty Garbage"),
            [TaskTypes.PrimeShields] = new(4f, true, EvidenceEnum.ClearedByShields, "Prime Shields"),
            [TaskTypes.SubmitScan] = new(8f, false, EvidenceEnum.ClearedByMedbayScan, "Medbay Scan"),
            [TaskTypes.VentCleaning] = new(3f, false, null, "Vent Cleaning"),
        };

        private static readonly Dictionary<TaskTypes, (EvidenceEnum evidence, string label)> CommonTaskEvidence = new()
        {
            [TaskTypes.SwipeCard] = (EvidenceEnum.FakeAdminSwipe, "Swipe Card"),
            [TaskTypes.FixWiring] = (EvidenceEnum.FakeWires, "Fix Wiring"),
        };

        private static readonly Dictionary<string, TaskTypes> VisualTaskAliases = new(StringComparer.OrdinalIgnoreCase)
        {
            ["scan"] = TaskTypes.SubmitScan, ["submitscan"] = TaskTypes.SubmitScan,
            ["medbay"] = TaskTypes.SubmitScan, ["medbayscan"] = TaskTypes.SubmitScan,
            ["asteroids"] = TaskTypes.ClearAsteroids, ["clearasteroids"] = TaskTypes.ClearAsteroids,
            ["weapons"] = TaskTypes.ClearAsteroids,
            ["trash"] = TaskTypes.EmptyGarbage, ["garbage"] = TaskTypes.EmptyGarbage,
            ["emptygarbage"] = TaskTypes.EmptyGarbage,
            ["shields"] = TaskTypes.PrimeShields, ["primeshields"] = TaskTypes.PrimeShields,
            ["vent"] = TaskTypes.VentCleaning, ["cleanvent"] = TaskTypes.VentCleaning,
            ["ventcleaning"] = TaskTypes.VentCleaning,
        };

        public static bool TryParseVisualTask(string text, out TaskTypes task)
        {
            if (VisualTaskAliases.TryGetValue(text.Trim(), out task)) return true;
            task = default;
            return false;
        }

        private class WatchInfo(float start, Vector2 consolePosition, SystemTypes room)
        {
            public float Start { get; } = start;
            public Vector2 ConsolePosition { get; } = consolePosition;
            public SystemTypes Room { get; } = room;
        }

        private class ConsoleDwell(TaskConsoleInfo console, float start)
        {
            public TaskConsoleInfo Console { get; } = console;
            public float Start { get; } = start;
            public bool Confirmed { get; set; }
        }

        // ---- State ----
        public ObserveTarget CurrentObserveTarget { get; private set; }
        public List<ObservationRecord> Observations { get; } = [];

        private float _nextObserveTick;
        private readonly Dictionary<byte, Vector2> _observeLastPos = [];
        private readonly Dictionary<byte, float> _stationarySince = [];
        private readonly Dictionary<(byte player, TaskTypes task), WatchInfo> _watching = [];
        private readonly HashSet<(byte player, TaskTypes task, int round)> _reported = [];
        private readonly Dictionary<TaskTypes, float> _explicitArrivedAt = [];
        private readonly Dictionary<byte, ConsoleDwell> _consoleDwell = [];
        private readonly Dictionary<byte, uint> _wiresLastConsole = [];
        private readonly Dictionary<byte, uint> _downloadConsole = [];
        private readonly HashSet<byte> _uploadSeen = [];
        private readonly HashSet<(byte player, EvidenceEnum evidence, int round)> _reportedFakes = [];
        private float _nextCrowdRoll;
        private float _crowdUntil;
        private Vector2 _crowdCenter;
        private SystemTypes _crowdRoom;

        private static bool VisualTasksEnabled
            => GameOptionsManager.Instance?.CurrentGameOptions?.GetBool(BoolOptionNames.VisualTasks) ?? false;

        // Visual off => asteroids/garbage/shields are ignored. Map without that task => ignored (no consoles of it).
        public bool IsVisualTaskObservable(TaskTypes type)
        {
            if (!VisualTaskTable.TryGetValue(type, out var info)) return false;
            if (!TaskConsoleRegistry.IsInitialized || TaskConsoleRegistry.GetConsoles(type).Count == 0) return false;
            return !info.NeedsVisualOption || VisualTasksEnabled;
        }

        // The scan makes the character do a very specific walk animation, and only a real scan does it.
        // null = this build cannot tell yet, so the time standing on the scanner is used instead.
        private static bool? IsScanAnimationPlaying(PlayerControl player) => null;

        private void ObserveTick()
        {
            if (Brain == null || Utils.IsMeeting || Utils.IsExiling) return;
            if (Time.time < _nextObserveTick) return;
            _nextObserveTick = Time.time + IntervalTime;

            var visible = Brain.NearbyPlayersInVision ?? [];
            Vector2 myPos = Brain.Vector2Position;

            UpdateStationary(visible);
            TrackVisualTasks(visible, myPos);
            TrackConsoleSteps(visible);
            TrackCrowd(visible);
        }

        private void UpdateStationary(List<PlayerControl> visible)
        {
            var seen = new HashSet<byte>();
            foreach (var p in visible)
            {
                if (p == null) continue;
                seen.Add(p.PlayerId);
                Vector2 pos = p.GetTruePosition();

                if (_observeLastPos.TryGetValue(p.PlayerId, out var last) && Vector2.Distance(last, pos) < 0.12f)
                {
                    if (!_stationarySince.ContainsKey(p.PlayerId))
                        _stationarySince[p.PlayerId] = Time.time;
                }
                else
                {
                    _stationarySince.Remove(p.PlayerId);
                }
                _observeLastPos[p.PlayerId] = pos;
            }

            // out of sight: whatever was being watched starts over
            foreach (var id in _observeLastPos.Keys.Where(i => !seen.Contains(i)).ToList())
            {
                _observeLastPos.Remove(id);
                _stationarySince.Remove(id);
            }
        }

        private bool IsStationary(byte playerId, float seconds)
            => _stationarySince.TryGetValue(playerId, out var since) && Time.time - since >= seconds;

        private void TrackVisualTasks(List<PlayerControl> visible, Vector2 myPos)
        {
            var active = new HashSet<(byte, TaskTypes)>();

            foreach (var p in visible)
            {
                if (p == null || !IsStationary(p.PlayerId, 0.6f)) continue;
                Vector2 pos = p.GetTruePosition();

                foreach (var (type, info) in VisualTaskTable)
                {
                    if (!IsVisualTaskObservable(type)) continue;

                    var console = TaskConsoleRegistry.GetNearestConsole(type, pos);
                    if (console == null || Vector2.Distance(pos, console.Position) > WatchConsoleRadius) continue;
                    if (!Utils.CanSeeTheTarget(myPos, console.Position, 5.4f)) continue;

                    var key = (p.PlayerId, type);
                    active.Add(key);

                    if (!_watching.TryGetValue(key, out var watch))
                        _watching[key] = watch = new WatchInfo(Time.time, console.Position, console.Room);

                    if (Time.time - watch.Start >= info.WatchSeconds
                        && _reported.Add((p.PlayerId, type, Utils.Round.CurrentRoundNumber)))
                    {
                        ReportVisualTask(p, type, info, watch, visible);
                    }
                    break;
                }
            }

            foreach (var key in _watching.Keys.Where(k => !active.Contains(k)).ToList())
                _watching.Remove(key);
        }

        private void ReportVisualTask(PlayerControl player, TaskTypes type, VisualTaskInfo info, WatchInfo watch, List<PlayerControl> visible)
        {
            string who = DescribePlayer(player.PlayerId);
            float seconds = Time.time - watch.Start;
            string text;
            bool certain;

            switch (type)
            {
                case TaskTypes.SubmitScan:
                    var scanning = IsScanAnimationPlaying(player);
                    if (scanning == false) return; // standing on the pad without the animation proves nothing
                    certain = scanning == true;
                    text = certain
                        ? $"Saw {who} doing the Medbay scan animation, so the scan was real"
                        : $"Saw {who} on the Medbay scanner for {seconds:0}s (looked like a scan, animation not confirmed)";
                    break;

                case TaskTypes.VentCleaning:
                    certain = true;
                    var others = visible.Where(v => v != null && v.PlayerId != player.PlayerId)
                        .Select(v => DescribePlayer(v.PlayerId)).ToList();
                    text = $"Saw {who} cleaning a vent: anyone hiding inside would have been ejected"
                        + (others.Count > 0 ? $". In sight at the time: {string.Join(", ", others)}" : "");
                    break;

                default:
                    certain = false;
                    text = $"Saw {who} at the {info.Label} spot for {seconds:0}s with visual tasks on, the effect was visible";
                    break;
            }

            AddObservation(info.Evidence, player.PlayerId, watch.Room, watch.ConsolePosition, text, certain);

            // asked to come and see it: seen, so no need to keep waiting there
            if (_observeVisualTasks.Remove(type))
                _explicitArrivedAt.Remove(type);
        }

        // ---- Fake task hints ----
        private void TrackConsoleSteps(List<PlayerControl> visible)
        {
            if (Brain.IsImpostor || !TaskConsoleRegistry.IsInitialized) return;

            var seen = new HashSet<byte>();
            foreach (var p in visible)
            {
                if (p == null) continue;
                seen.Add(p.PlayerId);

                Vector2 pos = p.GetTruePosition();
                var (console, _) = TaskConsoleRegistry.GetNearestConsoleAnyType(pos);

                if (console == null || Vector2.Distance(pos, console.Position) > ConsoleStepRadius)
                {
                    _consoleDwell.Remove(p.PlayerId);
                    continue;
                }

                if (!_consoleDwell.TryGetValue(p.PlayerId, out var dwell)
                    || dwell.Console.ConsoleId != console.ConsoleId
                    || dwell.Console.TaskType != console.TaskType)
                {
                    _consoleDwell[p.PlayerId] = new ConsoleDwell(console, Time.time);
                    continue;
                }

                if (!dwell.Confirmed && Time.time - dwell.Start >= ConsoleConfirmSeconds)
                {
                    dwell.Confirmed = true;
                    OnConsoleStepConfirmed(p, console);
                }
            }

            foreach (var id in _consoleDwell.Keys.Where(i => !seen.Contains(i)).ToList())
                _consoleDwell.Remove(id);
        }

        private void OnConsoleStepConfirmed(PlayerControl player, TaskConsoleInfo console)
        {
            byte id = player.PlayerId;
            string who = DescribePlayer(id);
            var type = console.TaskType;

            if (CommonTaskEvidence.TryGetValue(type, out var common)
                && TaskConsoleRegistry.IsCommonTaskType(type)
                && !OwnsTask(type))
            {
                ReportFake(common.evidence, id, console,
                    $"Possibly faking a task: {who} was at the {common.label} console, but that common task is not one of mine " +
                    "and every crewmate has the same common tasks. Not certain: he may only have been passing by");
            }

            if (type == TaskTypes.FixWiring)
            {
                if (_wiresLastConsole.TryGetValue(id, out uint last) && last > console.ConsoleId)
                {
                    ReportFake(EvidenceEnum.FakeWiresOrder, id, console,
                        $"Possibly faking Fix Wiring: {who} went to wiring console {console.ConsoleId} after console {last}, " +
                        "but real wiring always goes in increasing order. Not certain");
                }
                _wiresLastConsole[id] = console.ConsoleId;
            }

            if (type == TaskTypes.UploadData
                && TaskConsoleRegistry.GetConsoles(TaskTypes.UploadData).Any(c => c.Room == SystemTypes.Admin))
            {
                bool isUpload = console.Room == SystemTypes.Admin;

                if (isUpload)
                {
                    bool nothingBefore = !_downloadConsole.ContainsKey(id) && !_uploadSeen.Contains(id);
                    float? sinceStart = Utils.SecondsSinceShipStart;
                    if (nothingBefore && sinceStart.HasValue && sinceStart.Value < DownloadFirstCheckSeconds)
                    {
                        ReportFake(EvidenceEnum.FakeDownload, id, console,
                            $"Possibly faking Upload Data: {who} uploaded in Admin in the first {DownloadFirstCheckSeconds:0}s of the match, " +
                            "without downloading anywhere first. Not certain");
                    }
                    _uploadSeen.Add(id);
                }
                else
                {
                    if (_uploadSeen.Contains(id))
                    {
                        ReportFake(EvidenceEnum.FakeDownload, id, console,
                            $"Possibly faking Upload Data: {who} downloaded after uploading in Admin, but the upload is always the last step. Not certain");
                    }
                    else if (_downloadConsole.TryGetValue(id, out uint firstDownload) && firstDownload != console.ConsoleId)
                    {
                        ReportFake(EvidenceEnum.FakeDownload, id, console,
                            $"Possibly faking Upload Data: {who} downloaded in two different places. Not certain");
                    }

                    if (!_downloadConsole.ContainsKey(id))
                        _downloadConsole[id] = console.ConsoleId;
                }
            }
        }

        private bool OwnsTask(TaskTypes type)
            => Brain.ArtificialTasks?.Any(t => t?.Task != null && t.Task.TaskType == type) ?? false;

        private void ReportFake(EvidenceEnum evidence, byte playerId, TaskConsoleInfo console, string text)
        {
            if (!_reportedFakes.Add((playerId, evidence, Utils.Round.CurrentRoundNumber))) return;
            AddObservation(evidence, playerId, console.Room, console.Position, text, false);
        }

        private void TrackCrowd(List<PlayerControl> visible)
        {
            if (visible.Count < CrowdMinPlayers || Time.time < _nextCrowdRoll || Time.time < _crowdUntil) return;
            _nextCrowdRoll = Time.time + 6f;

            if (UnityEngine.Random.value >= 0.25f + 0.35f * ExploreFocus) return;

            _crowdUntil = Time.time + CrowdWatchSeconds;
            Vector2 sum = Vector2.zero;
            foreach (var p in visible) sum += p.GetTruePosition();
            _crowdCenter = sum / visible.Count;
            _crowdRoom = _crowdCenter.GetClosestNode().Room;

            string names = string.Join(", ", visible.Select(p => DescribePlayer(p.PlayerId)));
            AddObservation(null, null, _crowdRoom, _crowdCenter, $"Saw {visible.Count} players together: {names}", true);
        }

        private void AddObservation(EvidenceEnum? evidence, byte? playerId, SystemTypes room, Vector2 position, string text, bool certain, bool important = false)
        {
            Observations.Add(new ObservationRecord
            {
                Round = Utils.Round.CurrentRoundNumber,
                Time = Time.time,
                Evidence = evidence,
                PlayerId = playerId,
                Room = room,
                Text = text,
                Certain = certain
            });
            Brain.AddObservation(text, position, important || evidence != null);
        }

        protected static string DescribePlayer(byte playerId)
        {
            var data = AMGPlayers.GetPlayer(playerId);
            return data == null ? $"player {playerId}" : $"{data.PlayerName} ({data.PlayerColour})";
        }

        // ---- Decision ----
        protected virtual LlmCalculatedDecision CalculateObserveDecision()
        {
            var candidates = new List<(ObserveTarget target, float score)>();
            AddObservePlayerCandidates(candidates);
            AddObserveVisualTaskCandidates(candidates);
            AddObserveCrowdCandidate(candidates);

            if (candidates.Count == 0)
            {
                CurrentObserveTarget = null;
                return null;
            }

            var (target, score) = candidates.OrderByDescending(c => c.score).First();

            score += DecisionsHelper.CalculateObserveDecision(Brain, this, target);

            if (_currentDecisionType == AgentDecisionType.Observe)
            {
                score += CurrentDecisionWeigh * 0.8f;

                if (Time.time - _lastDecisionChangeTime < CurrentDecisionMinimumTime && IsSameObserveTarget(CurrentObserveTarget, target))
                    score += CurrentDecisionWeigh * 0.5f;
            }

            CurrentObserveTarget = target;
            return new LlmCalculatedDecision(AgentDecisionType.Observe, () => true, Mathf.Clamp(score, 0f, 1f));
        }

        // Only players already in sight: the agent never goes looking for them.
        private void AddObservePlayerCandidates(List<(ObserveTarget, float)> candidates)
        {
            if (ObservePlayers == null || ObservePlayers.Count == 0) return;

            var visible = Brain.NearbyPlayersInVision;
            if (visible == null || visible.Count == 0) return;

            Vector2 myPos = Brain.Vector2Position;

            foreach (var (playerId, priority) in ObservePlayers)
            {
                if (priority <= 0.01f || (AvoidPlayers != null && AvoidPlayers.Contains(playerId))) continue;

                var control = visible.FirstOrDefault(p => p != null && p.PlayerId == playerId);
                var data = AMGPlayers.GetPlayer(playerId);
                if (control == null || data == null || !data.IsAlive) continue;

                Vector2 pos = control.GetTruePosition();
                float dist = Vector2.Distance(myPos, pos);

                float score = Mathf.Lerp(0.20f, 0.60f, Mathf.Clamp01(priority));
                if (dist < 1.8f) score -= 0.10f; // watching, not hugging
                if (CurrentObserveTarget?.Kind == ObserveKind.Player && CurrentObserveTarget.Player?.PlayerId == playerId)
                    score += 0.10f;

                candidates.Add((new ObserveTarget
                {
                    Kind = ObserveKind.Player,
                    Player = data,
                    Position = pos,
                    Room = pos.GetClosestNode().Room
                }, score));
            }
        }

        private void AddObserveVisualTaskCandidates(List<(ObserveTarget, float)> candidates)
        {
            Vector2 myPos = Brain.Vector2Position;

            if (ObserveVisualTasks != null)
            {
                foreach (var type in ObserveVisualTasks.ToList())
                {
                    if (!IsVisualTaskObservable(type)) continue;

                    var console = TaskConsoleRegistry.GetNearestConsole(type, myPos);
                    if (console == null) continue;

                    float dist = Vector2.Distance(myPos, console.Position);
                    float score;

                    if (dist <= ObserveArriveDistance)
                    {
                        if (!_explicitArrivedAt.TryGetValue(type, out float arrivedAt))
                            _explicitArrivedAt[type] = arrivedAt = Time.time;

                        // waited and nobody did it: stop asking
                        if (Time.time - arrivedAt > ExplicitObserveGiveUpSeconds)
                        {
                            _observeVisualTasks.Remove(type);
                            _explicitArrivedAt.Remove(type);
                            continue;
                        }
                        score = 0.50f;
                    }
                    else
                    {
                        score = 0.60f - Mathf.Clamp(dist * 0.006f, 0f, 0.20f);
                    }

                    candidates.Add((new ObserveTarget
                    {
                        Kind = ObserveKind.VisualTask,
                        Task = type,
                        Position = console.Position,
                        Room = console.Room,
                        Explicit = true
                    }, score));
                }
            }

            foreach (var ((playerId, type), watch) in _watching)
            {
                if (_reported.Contains((playerId, type, Utils.Round.CurrentRoundNumber))) continue;

                float progress = Mathf.Clamp01((Time.time - watch.Start) / VisualTaskTable[type].WatchSeconds);
                candidates.Add((new ObserveTarget
                {
                    Kind = ObserveKind.VisualTask,
                    Player = AMGPlayers.GetPlayer(playerId),
                    Task = type,
                    Position = watch.ConsolePosition,
                    Room = watch.Room
                }, 0.50f + progress * 0.15f));
            }
        }

        private void AddObserveCrowdCandidate(List<(ObserveTarget, float)> candidates)
        {
            if (Time.time >= _crowdUntil) return;

            candidates.Add((new ObserveTarget
            {
                Kind = ObserveKind.Crowd,
                Position = _crowdCenter,
                Room = _crowdRoom
            }, 0.30f + 0.10f * ExploreFocus));
        }

        private static bool IsSameObserveTarget(ObserveTarget a, ObserveTarget b)
            => a != null && b != null && a.Kind == b.Kind && a.Task == b.Task && a.Player?.PlayerId == b.Player?.PlayerId;
    }
}
