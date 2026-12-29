using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using AMG.AI.Services.ChatService.Llm.Agents;
using AMG.Enums.LLMEnums;
using AMG.Interfaces;
using AMG.Models.LLMAssistence;
using AMG.Utilities;
using AmongUs.GameOptions;

namespace AMG.AI.Services.ChatService.Llm.LlmCommands
{
    [LlmCommand.Create(Name = "setBehaviour", Type = LlmCommandTypeEnum.Private_Action,
        Explanation = null, // Dynamic explanation
        AllowedModels = new[] { typeof(AllWorkAgent), typeof(DetectiveAgent) },
        ShowType = LlmCommandShowTypeEnum.MeetingLessInformation,
        LessExplanation = "Set the behaviour outside meetings, use the command with no args to get more information about usage")]
    public class SetBehaviour : CommandClass
    {
        public SetBehaviour()
        {
            GetExplanationNeedsContext = true;
        }

        public override (bool success, string message) Execute(LlmCommandContext ctx, string[] args)
        {
            if (ctx?.Brain?.Assistence == null)
                return (false, "Assistence system is unavailable.");

            if (args == null || args.Length == 0)
                return (true, GetFullExplanation(ctx));

            var assistence = ctx.Brain.Assistence;
            var isImpostor = ctx.Brain.IsImpostor;
            var role = ctx.Brain.Agent.Data.RoleType;

            var appliedChanges = new List<string>();
            var errors = new List<string>();

            foreach (var rawArg in args)
            {
                if (string.IsNullOrWhiteSpace(rawArg))
                    continue;

                if (rawArg.Equals("reset", StringComparison.OrdinalIgnoreCase))
                {
                    assistence.ResetRoundSettings();
                    appliedChanges.Add("Reset all behaviour settings to round defaults.");
                    continue;
                }

                var eqIndex = rawArg.IndexOf('=');
                if (eqIndex <= 0 || eqIndex == rawArg.Length - 1)
                {
                    errors.Add($"Invalid format '{rawArg}'. Expected 'key=value'.");
                    continue;
                }

                var key = rawArg[..eqIndex].Trim();
                var value = rawArg[(eqIndex + 1)..].Trim();

                if (!TryApplySetting(assistence, isImpostor, role, key, value, out var feedback))
                    errors.Add(feedback);
                else
                    appliedChanges.Add(feedback);
            }

            if (appliedChanges.Count > 0)
                assistence.ClampValues();

            if (appliedChanges.Count == 0 && errors.Count > 0)
                return (false, string.Join(" ", errors));

            var resultMessage = string.Join(" ", appliedChanges);
            if (errors.Count > 0)
                resultMessage += " | Warnings: " + string.Join(" ", errors);

            return (true, resultMessage);
        }

        public override string GetExplanation(LlmCommandContext ctx)
            => IslessInformation ? LessExplanation : GetFullExplanation(ctx);

        // The whole explanation, even while the meeting is on: the summary the agent writes when a meeting ends
        // Lets it change the behaviour and needs to know every parameter.
        public string GetFullExplanation(LlmCommandContext ctx)
        {
            var isImpostor = ctx.Brain.IsImpostor;
            var role = ctx.Brain.Agent.Data.RoleType;
            var a = ctx.Brain.Assistence;

            var sb = new StringBuilder();
            sb.AppendLine("Modifies your AI behaviour outside meetings. Pass one or more 'key=value' pairs separated by spaces, or 'reset' to restore defaults.");
            sb.AppendLine("Formats:");
            sb.AppendLine("- float (0.0 to 1.0): e.g. taskFocus=0.8");
            sb.AppendLine("- player list: comma-separated player IDs, or 'none' to clear. e.g. avoidPlayers=1,4");
            sb.AppendLine("- weighted player list: 'playerId:priority' (priority 0.0-1.0, defaults to 1.0), or 'none'. e.g. followPlayers=2:0.9,5:0.5");
            sb.AppendLine("- room list: comma-separated room names without spaces (e.g. Electrical,UpperEngine,o2), or 'none'.");
            sb.AppendLine("- weighted room list: 'Room:priority' (priority 0.0-1.0), or 'none'. e.g. taskRoomPriority=Admin:0.9,Storage:0.4");
            sb.AppendLine();
            sb.AppendLine($"Lists and targets expire as meetings go by: followPlayers, observePlayers, patrolRooms, observeVisualTasks, killTargets and shiftTarget last until the next meeting; avoidPlayers, avoidRooms, taskRoomPriority, trackPlayers, protectPlayers, investigatePlayers and investigateBodies last {LLMDefaultAssistence.LongLifetimeMeetings} meetings. Send them again to renew. Numbers, suspectPlayers, trustPlayers and ventUsage stay until you change them.");
            sb.AppendLine();
            sb.AppendLine("Available parameters:");

            // ---- Any role ----
            sb.AppendLine($"- taskFocus (float 0..1, current={a.TaskFocus:0.##}): Priority for completing tasks.");
            sb.AppendLine($"- fixSabotageDrive (float 0..1, current={a.FixSabotageDrive:0.##}): Urgency to fix active sabotages.");
            sb.AppendLine($"- riskTolerance (float 0..1, current={a.RiskTolerance:0.##}): Low = stays in groups and avoids isolated rooms/dead ends.");
            sb.AppendLine($"- exploreFocus (float 0..1, current={a.ExploreFocus:0.##}): Preference for visiting rooms not seen recently.");
            sb.AppendLine($"- buttonFocus (float 0..1, current={a.ButtonFocus:0.##}): Tendency to press the emergency button when suspicious.");
            sb.AppendLine($"- avoidPlayers (player list, current={FormatByteList(a.AvoidPlayers)}): Players to stay away from.");
            sb.AppendLine($"- followPlayers (weighted player list, current={FormatWeightedPlayerList(a.FollowPlayers)}): Players to stick close to.");
            sb.AppendLine($"- observePlayers (weighted player list, current={FormatWeightedPlayerList(a.ObservePlayers)}): Players to keep in sight without hugging.");
            sb.AppendLine($"- suspectPlayers (player list, current={FormatByteList(a.SuspectPlayers)}): Players considered suspicious.");
            sb.AppendLine($"- trustPlayers (player list, current={FormatByteList(a.TrustPlayers)}): Players considered trustworthy.");
            sb.AppendLine($"- avoidRooms (room list, current={FormatRoomList(a.AvoidRooms)}): Rooms to avoid entering.");
            sb.AppendLine($"- patrolRooms (room list, current={FormatRoomList(a.PatrolRooms)}): Rooms to patrol and linger around.");
            sb.AppendLine($"- taskRoomPriority (weighted room list, current={FormatWeightedRoomList(a.TaskRoomPriority)}): Preferred rooms for doing tasks.");
            sb.AppendLine($"- observeVisualTasks (visual task list, current={FormatTaskList(a.ObserveVisualTasks)}): Go and watch these visual tasks (scan, asteroids, trash, shields, vent), e.g. when someone calls everybody to see one. Ignored if the map does not have it or, for asteroids/trash/shields, if visual tasks are off. e.g. observeVisualTasks=scan,vent");

            // ---- Impostor only ----
            if (isImpostor)
            {
                var ventModes = string.Join(", ", Enum.GetNames(typeof(LLMVentUsage)));
                sb.AppendLine();
                sb.AppendLine("Impostor parameters:");
                sb.AppendLine($"- killFocus (float 0..1, current={a.KillFocus:0.##}): Aggressiveness in looking for kills.");
                sb.AppendLine($"- killTargets (weighted player list, current={FormatWeightedPlayerList(a.KillTargets)}): Priority targets to eliminate.");
                sb.AppendLine($"- killWitnessTolerance (int >= 0, current={a.KillWitnessTolerance}): Max witnesses allowed when killing (0 = only alone).");
                sb.AppendLine($"- fakeTaskFocus (float 0..1, current={a.FakeTaskFocus:0.##}): How much time to spend faking tasks.");
                sb.AppendLine($"- sabotageFocus (float 0..1, current={a.SabotageFocus:0.##}): Frequency of triggering sabotages.");
                sb.AppendLine($"- allowedSabotages (room list, current={FormatRoomList(a.AllowedSabotages)}): Systems allowed to sabotage.");
                sb.AppendLine($"- ventUsage ({ventModes}, current={a.VentUsage}): How vents should be used.");
                sb.AppendLine($"- stickWithPartner (float 0..1, current={a.StickWithPartner:0.##}): 0 = stay away from fellow impostor, 1 = stay close.");

                if (role == RoleTypes.Shapeshifter)
                {
                    var currentTarget = a.ShiftTarget.HasValue ? a.ShiftTarget.Value.ToString() : "none";
                    sb.AppendLine($"- shiftTarget (playerId or 'none', current={currentTarget}): Target player ID to shapeshift into.");
                    sb.AppendLine($"- shiftFocus (float 0..1, current={a.ShiftFocus:0.##}): Priority for using shapeshift.");
                }
            }
            else
            {
                // ---- Crewmate role-specific parameters ----
                if (role == RoleTypes.Engineer)
                {
                    var ventModes = string.Join(", ", Enum.GetNames(typeof(LLMVentUsage)));
                    sb.AppendLine($"- ventUsage ({ventModes}, current={a.VentUsage}): How vents should be used as Engineer.");
                }
                else if (role == RoleTypes.Tracker)
                {
                    sb.AppendLine($"- trackPlayers (weighted player list, current={FormatWeightedPlayerList(a.TrackPlayers)}): Priority players to track.");
                }
                else if (role == RoleTypes.Detective)
                {
                    sb.AppendLine($"- investigatePlayers (weighted player list, current={FormatWeightedPlayerList(a.InvestigatePlayers)}): Priority players to investigate.");
                    sb.AppendLine($"- investigateBodies (weighted player list, current={FormatWeightedPlayerList(a.InvestigateBodies)}): Dead players whose death to investigate about, by their playerId. You can pick multiple bodies.");
                    sb.AppendLine($"- detectiveNote (bodyId:Room:ImpostorType:in|by|maybe, current=[{string.Join(", ", a.DetectiveNotes)}]): Mark in your notes where a body was, what type of impostor you suspect (Viper, Shapeshifter, Phantom or Impostor) and whether the kill was in, by or maybe near that room. Send it when the chat says where a body was.");
                }
                else if (role == RoleTypes.GuardianAngel)
                {
                    sb.AppendLine($"- protectPlayers (weighted player list, current={FormatWeightedPlayerList(a.ProtectPlayers)}): Priority players to shield.");
                }
                else if (role == RoleTypes.Scientist)
                {
                    sb.AppendLine($"- vitalsCheckInterval (float seconds, current={a.VitalsCheckInterval:0.##}): Seconds between checking vitals.");
                }
            }

            sb.AppendLine();
            sb.AppendLine("Example: setBehaviour taskFocus=0.3 riskTolerance=0.2 followPlayers=2:0.9 avoidRooms=Electrical");
            return sb.ToString().TrimEnd();
        }

        private static bool TryParseDetectiveNote(string value, out string note)
        {
            note = null;
            var parts = value?.Split(':');
            if (parts == null || parts.Length != 4) return false;
            if (!byte.TryParse(parts[0], out _)) return false;
            if (!Enum.TryParse<SystemTypes>(parts[1], true, out var room)) return false;
            string[] impostorTypes = ["Viper", "Shapeshifter", "Phantom", "Impostor"];
            string impostorType = impostorTypes.FirstOrDefault(t => string.Equals(t, parts[2], StringComparison.OrdinalIgnoreCase));
            if (impostorType == null) return false;
            string relation = parts[3].ToLowerInvariant();
            if (relation != "in" && relation != "by" && relation != "maybe") return false;
            note = $"{parts[0]}:{room}:{impostorType}:{relation}";
            return true;
        }

        private bool TryApplySetting(
            ILLMAssistence a,
            bool isImpostor,
            RoleTypes role,
            string key,
            string value,
            out string message)
        {
            switch (key.ToLowerInvariant())
            {
                // ---- Any role ----
                case "taskfocus":
                    if (!TryParseFloat(value, out var taskFocus)) return InvalidValue(key, value, out message);
                    a.TaskFocus = taskFocus;
                    message = $"taskFocus={taskFocus:0.##}.";
                    return true;

                case "fixsabotagedrive":
                    if (!TryParseFloat(value, out var fixDrive)) return InvalidValue(key, value, out message);
                    a.FixSabotageDrive = fixDrive;
                    message = $"fixSabotageDrive={fixDrive:0.##}.";
                    return true;

                case "risktolerance":
                    if (!TryParseFloat(value, out var risk)) return InvalidValue(key, value, out message);
                    a.RiskTolerance = risk;
                    message = $"riskTolerance={risk:0.##}.";
                    return true;

                case "explorefocus":
                    if (!TryParseFloat(value, out var explore)) return InvalidValue(key, value, out message);
                    a.ExploreFocus = explore;
                    message = $"exploreFocus={explore:0.##}.";
                    return true;

                case "buttonfocus":
                    if (!TryParseFloat(value, out var button)) return InvalidValue(key, value, out message);
                    a.ButtonFocus = button;
                    message = $"buttonFocus={button:0.##}.";
                    return true;

                case "avoidplayers":
                    if (!TryParseByteList(value, out var avoidPlayers)) return InvalidValue(key, value, out message);
                    a.AvoidPlayers = avoidPlayers;
                    message = $"avoidPlayers=[{FormatByteList(avoidPlayers)}].";
                    return true;

                case "followplayers":
                    if (!TryParseWeightedPlayerList(value, out var followPlayers)) return InvalidValue(key, value, out message);
                    a.FollowPlayers = followPlayers;
                    message = $"followPlayers=[{FormatWeightedPlayerList(followPlayers)}].";
                    return true;

                case "observeplayers":
                    if (!TryParseWeightedPlayerList(value, out var observePlayers)) return InvalidValue(key, value, out message);
                    a.ObservePlayers = observePlayers;
                    message = $"observePlayers=[{FormatWeightedPlayerList(observePlayers)}].";
                    return true;

                case "suspectplayers":
                    if (!TryParseByteList(value, out var suspectPlayers)) return InvalidValue(key, value, out message);
                    a.SuspectPlayers = suspectPlayers;
                    message = $"suspectPlayers=[{FormatByteList(suspectPlayers)}].";
                    return true;

                case "trustplayers":
                    if (!TryParseByteList(value, out var trustPlayers)) return InvalidValue(key, value, out message);
                    a.TrustPlayers = trustPlayers;
                    message = $"trustPlayers=[{FormatByteList(trustPlayers)}].";
                    return true;

                case "avoidrooms":
                    if (!TryParseRoomList(value, out var avoidRooms)) return InvalidValue(key, value, out message);
                    a.AvoidRooms = avoidRooms;
                    message = $"avoidRooms=[{FormatRoomList(avoidRooms)}].";
                    return true;

                case "patrolrooms":
                    if (!TryParseRoomList(value, out var patrolRooms)) return InvalidValue(key, value, out message);
                    a.PatrolRooms = patrolRooms;
                    message = $"patrolRooms=[{FormatRoomList(patrolRooms)}].";
                    return true;

                case "taskroompriority":
                    if (!TryParseWeightedRoomList(value, out var taskRoomPriority)) return InvalidValue(key, value, out message);
                    a.TaskRoomPriority = taskRoomPriority;
                    message = $"taskRoomPriority=[{FormatWeightedRoomList(taskRoomPriority)}].";
                    return true;

                case "observevisualtasks":
                    if (!TryParseVisualTaskList(value, out var observeTasks)) return InvalidValue(key, value, out message);
                    a.ObserveVisualTasks = observeTasks;
                    message = $"observeVisualTasks=[{FormatTaskList(observeTasks)}].";
                    return true;

                // ---- Impostor only ----
                case "killfocus":
                    if (!isImpostor) return UnknownParameter(key, out message);
                    if (!TryParseFloat(value, out var killFocus)) return InvalidValue(key, value, out message);
                    a.KillFocus = killFocus;
                    message = $"killFocus={killFocus:0.##}.";
                    return true;

                case "killtargets":
                    if (!isImpostor) return UnknownParameter(key, out message);
                    if (!TryParseWeightedPlayerList(value, out var killTargets)) return InvalidValue(key, value, out message);
                    a.KillTargets = killTargets;
                    message = $"killTargets=[{FormatWeightedPlayerList(killTargets)}].";
                    return true;

                case "killwitnesstolerance":
                    if (!isImpostor) return UnknownParameter(key, out message);
                    if (!int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var witnessTol) || witnessTol < 0)
                        return InvalidValue(key, value, out message);
                    a.KillWitnessTolerance = witnessTol;
                    message = $"killWitnessTolerance={witnessTol}.";
                    return true;

                case "faketaskfocus":
                    if (!isImpostor) return UnknownParameter(key, out message);
                    if (!TryParseFloat(value, out var fakeTask)) return InvalidValue(key, value, out message);
                    a.FakeTaskFocus = fakeTask;
                    message = $"fakeTaskFocus={fakeTask:0.##}.";
                    return true;

                case "sabotagefocus":
                    if (!isImpostor) return UnknownParameter(key, out message);
                    if (!TryParseFloat(value, out var sabotageFocus)) return InvalidValue(key, value, out message);
                    a.SabotageFocus = sabotageFocus;
                    message = $"sabotageFocus={sabotageFocus:0.##}.";
                    return true;

                case "allowedsabotages":
                    if (!isImpostor) return UnknownParameter(key, out message);
                    if (!TryParseRoomList(value, out var allowedSabotages)) return InvalidValue(key, value, out message);
                    a.AllowedSabotages = allowedSabotages;
                    message = $"allowedSabotages=[{FormatRoomList(allowedSabotages)}].";
                    return true;

                case "stickwithpartner":
                    if (!isImpostor) return UnknownParameter(key, out message);
                    if (!TryParseFloat(value, out var stickPartner)) return InvalidValue(key, value, out message);
                    a.StickWithPartner = stickPartner;
                    message = $"stickWithPartner={stickPartner:0.##}.";
                    return true;

                // ---- Impostor OR Engineer ----
                case "ventusage":
                    if (!isImpostor && role != RoleTypes.Engineer) return UnknownParameter(key, out message);
                    if (!Enum.TryParse<LLMVentUsage>(value, true, out var ventUsage) || !Enum.IsDefined(typeof(LLMVentUsage), ventUsage))
                        return InvalidValue(key, value, out message);
                    a.VentUsage = ventUsage;
                    message = $"ventUsage={ventUsage}.";
                    return true;

                // ---- Shapeshifter (Impostor) ----
                case "shifttarget":
                    if (!isImpostor || role != RoleTypes.Shapeshifter) return UnknownParameter(key, out message);
                    if (IsClearKeyword(value))
                    {
                        a.ShiftTarget = null;
                        message = "shiftTarget=none.";
                        return true;
                    }
                    if (!byte.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var targetId))
                        return InvalidValue(key, value, out message);
                    a.ShiftTarget = targetId;
                    message = $"shiftTarget={targetId}.";
                    return true;

                case "shiftfocus":
                    if (!isImpostor || role != RoleTypes.Shapeshifter) return UnknownParameter(key, out message);
                    if (!TryParseFloat(value, out var shiftFocus)) return InvalidValue(key, value, out message);
                    a.ShiftFocus = shiftFocus;
                    message = $"shiftFocus={shiftFocus:0.##}.";
                    return true;

                // ---- Specific Crewmate roles ----
                case "trackplayers":
                    if (isImpostor || role != RoleTypes.Tracker) return UnknownParameter(key, out message);
                    if (!TryParseWeightedPlayerList(value, out var trackPlayers)) return InvalidValue(key, value, out message);
                    a.TrackPlayers = trackPlayers;
                    message = $"trackPlayers=[{FormatWeightedPlayerList(trackPlayers)}].";
                    return true;

                case "investigateplayers":
                    if (isImpostor || role != RoleTypes.Detective) return UnknownParameter(key, out message);
                    if (!TryParseWeightedPlayerList(value, out var investigatePlayers)) return InvalidValue(key, value, out message);
                    a.InvestigatePlayers = investigatePlayers;
                    message = $"investigatePlayers=[{FormatWeightedPlayerList(investigatePlayers)}].";
                    return true;

                case "investigatebodies":
                    if (isImpostor || role != RoleTypes.Detective) return UnknownParameter(key, out message);
                    if (!TryParseWeightedPlayerList(value, out var investigateBodies)) return InvalidValue(key, value, out message);
                    a.InvestigateBodies = investigateBodies;
                    message = $"investigateBodies=[{FormatWeightedPlayerList(investigateBodies)}].";
                    return true;

                case "detectivenote":
                    if (isImpostor || role != RoleTypes.Detective) return UnknownParameter(key, out message);
                    if (!TryParseDetectiveNote(value, out var detectiveNote)) return InvalidValue(key, value, out message);
                    a.DetectiveNotes.RemoveAll(note => note.StartsWith(detectiveNote.Split(':')[0] + ":"));
                    a.DetectiveNotes.Add(detectiveNote);
                    message = $"detectiveNote={detectiveNote}.";
                    return true;

                case "protectplayers":
                    if (isImpostor || role != RoleTypes.GuardianAngel) return UnknownParameter(key, out message);
                    if (!TryParseWeightedPlayerList(value, out var protectPlayers)) return InvalidValue(key, value, out message);
                    a.ProtectPlayers = protectPlayers;
                    message = $"protectPlayers=[{FormatWeightedPlayerList(protectPlayers)}].";
                    return true;

                case "vitalscheckinterval":
                    if (isImpostor || role != RoleTypes.Scientist) return UnknownParameter(key, out message);
                    if (!TryParseFloat(value, out var vitalsInterval) || vitalsInterval < 0f)
                        return InvalidValue(key, value, out message);
                    a.VitalsCheckInterval = vitalsInterval;
                    message = $"vitalsCheckInterval={vitalsInterval:0.##}s.";
                    return true;

                default:
                    return UnknownParameter(key, out message);
            }
        }

        #region Parsing & Formatting Helpers

        private static bool IsClearKeyword(string value) =>
            value.Equals("none", StringComparison.OrdinalIgnoreCase) ||
            value.Equals("clear", StringComparison.OrdinalIgnoreCase) ||
            value.Equals("null", StringComparison.OrdinalIgnoreCase);

        private static bool TryParseFloat(string input, out float result) =>
            float.TryParse(input, NumberStyles.Float, CultureInfo.InvariantCulture, out result);

        private static bool TryParseByteList(string input, out List<byte> result)
        {
            result = [];
            if (IsClearKeyword(input)) return true;

            foreach (var part in input.Split(',', StringSplitOptions.RemoveEmptyEntries))
            {
                if (!byte.TryParse(part.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var id))
                    return false;
                if (!result.Contains(id))
                    result.Add(id);
            }
            return true;
        }

        private static bool TryParseWeightedPlayerList(string input, out List<(byte playerId, float priority)> result)
        {
            result = [];
            if (IsClearKeyword(input)) return true;

            foreach (var part in input.Split(',', StringSplitOptions.RemoveEmptyEntries))
            {
                var pair = part.Trim().Split(':');
                if (pair.Length > 2) return false;

                if (!byte.TryParse(pair[0].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var id))
                    return false;

                var priority = 1.0f;
                if (pair.Length == 2 && !TryParseFloat(pair[1].Trim(), out priority))
                    return false;

                priority = Math.Clamp(priority, 0f, 1f);
                result.Add((id, priority));
            }
            return true;
        }

        private static bool TryParseRoomList(string input, out List<SystemTypes> result)
        {
            result = [];
            if (IsClearKeyword(input)) return true;

            foreach (var part in input.Split(',', StringSplitOptions.RemoveEmptyEntries))
            {
                if (!Utils.TryGetRoomFromText(part.Trim(), out var room))
                    return false;
                if (!result.Contains(room))
                    result.Add(room);
            }
            return true;
        }

        private static bool TryParseVisualTaskList(string input, out List<TaskTypes> result)
        {
            result = [];
            if (IsClearKeyword(input)) return true;

            foreach (var part in input.Split(',', StringSplitOptions.RemoveEmptyEntries))
            {
                if (!LLMDefaultAssistence.TryParseVisualTask(part, out var task))
                    return false;
                if (!result.Contains(task))
                    result.Add(task);
            }
            return true;
        }

        private static bool TryParseWeightedRoomList(string input, out List<(SystemTypes room, float priority)> result)
        {
            result = [];
            if (IsClearKeyword(input)) return true;

            foreach (var part in input.Split(',', StringSplitOptions.RemoveEmptyEntries))
            {
                var pair = part.Trim().Split(':');
                if (pair.Length > 2) return false;

                if (!Utils.TryGetRoomFromText(pair[0].Trim(), out var room))
                    return false;

                var priority = 1.0f;
                if (pair.Length == 2 && !TryParseFloat(pair[1].Trim(), out priority))
                    return false;

                priority = Math.Clamp(priority, 0f, 1f);
                result.Add((room, priority));
            }
            return true;
        }

        private static bool UnknownParameter(string key, out string message)
        {
            message = $"Unknown parameter '{key}'. Run 'setBehaviour' with no arguments to see valid parameters.";
            return false;
        }

        private static bool InvalidValue(string key, string value, out string message)
        {
            message = $"Invalid value '{value}' for '{key}'.";
            return false;
        }

        private static string FormatByteList(List<byte> list) =>
            list == null || list.Count == 0 ? "none" : string.Join(",", list);

        private static string FormatWeightedPlayerList(List<(byte playerId, float priority)> list) =>
            list == null || list.Count == 0 ? "none" : string.Join(",", list.Select(x => $"{x.playerId}:{x.priority:0.##}"));

        private static string FormatTaskList(List<TaskTypes> list) =>
            list == null || list.Count == 0 ? "none" : string.Join(",", list);

        private static string FormatRoomList(List<SystemTypes> list) =>
            list == null || list.Count == 0 ? "none" : string.Join(",", list);

        private static string FormatWeightedRoomList(List<(SystemTypes room, float priority)> list) =>
            list == null || list.Count == 0 ? "none" : string.Join(",", list.Select(x => $"{x.room}:{x.priority:0.##}"));

        #endregion
    }
}