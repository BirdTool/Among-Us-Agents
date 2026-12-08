using AMG.Enums;
using AMG.Models;

namespace AMG.AI.Tools
{
    public static partial class DefaultTags
    {
        public static class States
        {
            public static AgentTag Wandering => new()
            {
                Tag = "Wandering",
                ColourHex = "#00FFFF",
                Size = "80%",
                Identifier = IdentifierEnum.State
            };

            public static AgentTag Stopped => new()
            {
                Tag = "Stopped",
                ColourHex = "#be0000",
                Size = "80%",
                Identifier = IdentifierEnum.State
            };

            public static AgentTag Navigating => new()
            {
                Tag = "Navigating",
                ColourHex = "#00FF00",
                Size = "80%",
                Identifier = IdentifierEnum.State
            };

            public static AgentTag SmartWandering => new()
            {
                Tag = "Wandering",
                ColourHex = "#ff57df",
                Size = "80%",
                Identifier = IdentifierEnum.State
            };

            public static AgentTag DoingTask => new()
            {
                Tag = "Doing Task",
                ColourHex = "#fd7200",
                Size = "80%",
                Identifier = IdentifierEnum.State
            };

            public static AgentTag Calculating => new()
            {
                Tag = "Calculating",
                ColourHex = "#ff3636",
                Size = "80%",
                Identifier = IdentifierEnum.State
            };

            public static AgentTag FixingSabotage => new()
            {
                Tag = "Fixing Sabotage",
                ColourHex = "#ff0000",
                Size = "80%",
                Identifier = IdentifierEnum.State
            };

            public static AgentTag InVent => new()
            {
                // It's not visible
                Tag = "In Vent",
                ColourHex = "#ffffffff",
                Size = "80%",
                Identifier = IdentifierEnum.State
            };

            public static AgentTag Observing => new()
            {
                Tag = "Observing",
                ColourHex = "#3006a3ff",
                Size = "80%",
                Identifier = IdentifierEnum.State
            };

            public static AgentTag FollowingPlayer => new()
            {
                Tag = "Following",
                ColourHex = "#005f00ff",
                Size = "80%",
                Identifier = IdentifierEnum.State
            };
        }

        public static class Emotions
        {
            public static AgentTag Neutral => new()
            {
                Tag = "Neutral",
                ColourHex = "#FFFFFF",
                Size = "50%",
                Identifier = IdentifierEnum.Emotion
            };

            public static AgentTag Happy => new()
            {
                Tag = "Happy",
                ColourHex = "#FFD700",
                Size = "50%",
                Identifier = IdentifierEnum.Emotion
            };

            public static AgentTag Sad => new()
            {
                Tag = "Sad",
                ColourHex = "#1E90FF",
                Size = "50%",
                Identifier = IdentifierEnum.Emotion
            };

            public static AgentTag Angry => new()
            {
                Tag = "Angry",
                ColourHex = "#FF0000",
                Size = "50%",
                Identifier = IdentifierEnum.Emotion
            };

            public static AgentTag Scared => new()
            {
                Tag = "Scared",
                ColourHex = "#8A2BE2",
                Size = "50%",
                Identifier = IdentifierEnum.Emotion
            };

            public static AgentTag Confused => new()
            {
                Tag = "Confused",
                ColourHex = "#FF69B4",
                Size = "50%",
                Identifier = IdentifierEnum.Emotion
            };

            public static AgentTag Confident => new()
            {
                Tag = "Confident",
                ColourHex = "#32CD32",
                Size = "50%",
                Identifier = IdentifierEnum.Emotion
            };
        }

        public static class Thoughts
        {
            public static AgentTag Calculating => new()
            {
                Tag = "Calculating route...",
                ColourHex = "#00BFFF",
                Size = "65%",
                Identifier = IdentifierEnum.Think
            };

            public static AgentTag Stuck => new()
            {
                Tag = "Stuck!",
                ColourHex = "#DC143C",
                Size = "65%",
                Identifier = IdentifierEnum.Think
            };

            public static AgentTag AmBeingChased => new()
            {
                Tag = "I'm being chased!",
                ColourHex = "#ff2f00ff",
                Size = "65%",
                Identifier = IdentifierEnum.Think,
                ExpiresAt = 20
            };

            public static AgentTag LookingForPlayer => new()
            {
                Tag = "Looking for player...",
                ColourHex = "#0070f3ff",
                Size = "65%",
                Identifier = IdentifierEnum.Think,
                ExpiresAt = 20
            };
        }

        public static class LLMDebugTags
        {
            public static AgentTag WalkingTo(SystemTypes room) => new()
            {
                Tag = $"Walking to <color=#ff3636>{room}</color>",
                ColourHex = "#00d904ff",
                Size = "75%",
                Identifier = IdentifierEnum.LLMWalking
            };

            public static AgentTag ActiveDecision(Models.LLMAssistence.AgentDecisionType decision, float score) => new()
            {
                Tag = $"Decision: {decision} ({score:0.00})",
                ColourHex = "#00e5ffff",
                Size = "50%",
                Identifier = IdentifierEnum.Think
            };

            public static AgentTag DecisionState(Models.LLMAssistence.AgentDecisionType decision) => new()
            {
                Tag = decision == Models.LLMAssistence.AgentDecisionType.None ? "Idle" : $"{decision}",
                ColourHex = "#ffd000ff",
                Size = "70%",
                Identifier = IdentifierEnum.State
            };

            public static AgentTag DecisionChanged(Models.LLMAssistence.AgentDecisionType from, Models.LLMAssistence.AgentDecisionType to) => new()
            {
                Tag = $"Decision: {from} -> {to}",
                ColourHex = "#00e5ffff",
                Size = "45%",
                Identifier = IdentifierEnum.LLMDebug
            };

            public static AgentTag PathSet(SystemTypes room, int waypointCount) => new()
            {
                Tag = $"Path -> {room} ({waypointCount} nodes)",
                ColourHex = "#80ff80ff",
                Size = "45%",
                Identifier = IdentifierEnum.LLMDebug
            };

            public static AgentTag PathCompleted => new()
            {
                Tag = "Path Reached",
                ColourHex = "#aaffaaff",
                Size = "45%",
                Identifier = IdentifierEnum.LLMDebug
            };

            public static AgentTag PathReset(string reason) => new()
            {
                Tag = $"Path Reset ({reason})",
                ColourHex = "#ff9900ff",
                Size = "45%",
                Identifier = IdentifierEnum.LLMDebug
            };

            public static AgentTag EvadingObstacle => new()
            {
                Tag = "Evading Obstacle",
                ColourHex = "#ff6600ff",
                Size = "45%",
                Identifier = IdentifierEnum.LLMDebug
            };

            public static AgentTag StuckOnPath => new()
            {
                Tag = "Stuck! Resetting Path",
                ColourHex = "#ff3333ff",
                Size = "50%",
                Identifier = IdentifierEnum.LLMDebug
            };

            public static AgentTag TaskStarted(string taskName) => new()
            {
                Tag = $"Task Started: {taskName}",
                ColourHex = "#ffaa00ff",
                Size = "45%",
                Identifier = IdentifierEnum.LLMDebug
            };

            public static AgentTag TaskCompleted(string taskName) => new()
            {
                Tag = $"Task Done: {taskName}",
                ColourHex = "#55ff55ff",
                Size = "45%",
                Identifier = IdentifierEnum.LLMDebug
            };

            public static AgentTag TaskCancelled(string taskName) => new()
            {
                Tag = $"Task Cancelled: {taskName}",
                ColourHex = "#ff5555ff",
                Size = "45%",
                Identifier = IdentifierEnum.LLMDebug
            };
        }
    }
}