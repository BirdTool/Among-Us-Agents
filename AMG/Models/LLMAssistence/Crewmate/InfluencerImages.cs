using System;
using System.Collections.Generic;
using System.Linq;

namespace AMG.Models.LLMAssistence.Crewmate
{
    public class InfluencerImage(string name, string description, string[] colours, string[] meanings)
    {
        public string Name { get; } = name;
        public string Description { get; } = description;
        public string[] Colours { get; } = colours;
        public string[] Meanings { get; } = meanings;

        public string Describe() =>
            $"{Name}: {Description}. Main colours: {string.Join(", ", Colours)}. It can mean: {string.Join("; ", Meanings)}.";
    }

    public static class InfluencerImages
    {
        public static readonly List<InfluencerImage> All =
        [
            new("Caution Sign", "A yellow triangular warning sign with an exclamation mark", ["Yellow"], ["an impostor is near", "warning, be careful"]),
            new("Ink Arrow", "A black paint arrow pointing down", ["Black"], ["below", "down"]),
            new("Vent", "A dark vent grate", ["Black", "Gray"], ["an impostor is in the vent", "avoid nearby vents"]),
            new("Ring", "A golden ring", ["Yellow", "Cyan"], ["yellow or cyan player"]),
            new("Kettle", "A kettle", ["Yellow", "Cyan", "Pink"], ["phantom", "yellow, cyan or pink player"]),
            new("TV", "A television set", ["Brown", "Tan", "Gray", "Black"], ["security room in combinations", "brown, tan, gray or black player"]),
            new("Rainbow", "A rainbow", ["Cyan"], ["colour in combinations", "cyan player"]),
            new("Checkbox", "Checkboxes, a checklist", ["Lime", "Red"], ["someone has died", "false accusation in combinations"]),
            new("Vitals", "A vitals monitor with heartbeats", ["Lime", "Red"], ["someone has died", "the player whose colour is shown in another image is dead", "scientist"]),
            new("Computer", "A radar/computer screen", ["Green", "Tan"], ["tracker", "top-right in combinations", "green or tan player"]),
            new("Scales", "A balance scale", ["Pink", "Cyan", "Yellow"], ["judge", "pink, cyan or yellow player"]),
            new("Broom", "A broom", ["Gray", "Brown"], ["storage in combinations", "gray or brown player"]),
            new("Question Mark", "A check mark and question marks", ["Lime", "Purple"], ["someone is lying", "purple or lime player"]),
            new("Eye", "An eye", ["Tan"], ["kill happened in Reactor or O2", "tan player"]),
            new("Emergency Button", "The red emergency button", ["Red"], ["call an emergency meeting", "red player"]),
            new("Stop Sign", "A red stop sign", ["Red", "White"], ["impostor is near", "stop moving", "red or white player"]),
            new("Plunger Bow", "A plunger with a bow", ["Red", "Coral", "Brown", "Tan"], ["dead body to the top-left", "red, coral, brown or tan player"]),
            new("Banana and Tomato", "A tomato and a banana", ["Red", "Banana"], ["red or banana player"]),
            new("Starfish", "A starfish", ["Yellow", "Banana", "Coral"], ["yellow, banana or coral player"]),
            new("Folder", "A folder", ["Yellow", "Brown", "Tan"], ["yellow, brown or tan player"]),
            new("Lightbulb", "A light bulb", ["Yellow", "Banana", "Pink", "Coral"], ["yellow, banana, pink or coral player"]),
            new("Birthday Cake", "A birthday cake", ["Banana", "Lime"], ["banana or lime player"]),
            new("Medkit", "A medical kit", ["Blue", "White"], ["kill happened in MedBay", "blue or white player"]),
            new("Bacon", "A bacon arrow pointing up", ["Coral", "Cyan"], ["above", "up", "coral or cyan player"]),
            new("Map", "A map", ["Gray"], ["top-right of the map", "locations in combinations"]),
            new("Ladder", "A ladder", ["Green", "Yellow", "Brown"], ["green, yellow or brown player"]),
            new("Wires", "Partially fixed or incorrect wires", ["Pink", "Rose"], ["impostor faked wires", "pink or rose player"]),
            new("Tic Tac Toe", "A tic-tac-toe board", ["Blue", "Yellow", "Brown"], ["blue, yellow or brown player"]),
            new("H2O", "Green water, H2O", ["Green"], ["viper", "O2 in combinations", "green player"]),
            new("Watch", "A wristwatch", ["Banana", "Tan", "Brown"], ["banana, tan or brown player"]),
            new("Arrow", "Black and white arrows", ["Black", "White", "Gray"], ["backwards", "black, white or gray player"]),
            new("Mountain", "A mountain with an eye", ["Yellow", "Gray", "Black"], ["admin in combinations", "yellow, gray or black player"]),
            new("Pizza", "A pizza arrow pointing right", ["Yellow", "Red"], ["to the right", "yellow or red player"]),
            new("Phone", "A phone with no signal", ["Cyan"], ["kill during comms sabotage", "dead body in Communications", "cyan player"]),
            new("Flag", "A pirate flag", ["Black"], ["black player", "someone with a pirate outfit"]),
            new("Acid Bones", "Bones dissolving in acid", ["Green"], ["viper kill", "the impostor whose colour is shown in another image is a viper"]),
            new("Painting", "A painting of an impostor", ["Black"], ["impostor", "the player whose colour is shown in another image", "black player"]),
            new("Mango", "A mango", ["Orange"], ["orange player"]),
            new("Bowling", "Bowling pins and ball", ["Purple"], ["purple player"]),
            new("Cooking", "A pan with eggs, cooking", ["Green", "Yellow", "Lime", "Orange", "Tan"], ["kitchen in combinations", "green, yellow, lime, orange or tan player"]),
            new("Rock Skipping", "A bouncing skipping rock", ["Blue", "Cyan", "Black", "Gray"], ["blue, cyan, black or gray player"]),
            new("Clouds", "Clouds with an arrow pointing left", ["Blue", "Cyan", "White"], ["to the left", "phantom", "blue, cyan or white player"]),
            new("Reverse", "A blue reverse arrow", ["Blue", "Cyan"], ["backwards", "blue or cyan player"]),
            new("Snake", "A black snake", ["Black"], ["viper", "black player"]),
            new("Broken Light Bulb", "A broken light bulb", ["Yellow"], ["kill happened during lights sabotage"]),
            new("Vacuum Cleaner", "A maroon vacuum cleaner", ["Maroon", "Red"], ["maroon or red player"]),
            new("Marshmallow", "A marshmallow", ["Brown", "Tan"], ["brown or tan player"]),
            new("Fire", "Fire flames", ["Yellow", "Orange", "Red"], ["yellow, orange or red player"]),
            new("Tree", "A tree and cloud", ["Green", "Yellow", "Black"], ["green, yellow or black player"]),
            new("Balloons", "Colourful balloons", ["Pink", "Orange", "Blue", "Cyan"], ["pink, orange, blue or cyan player"]),
            new("Shapeshifter", "A shapeshifter", ["Purple"], ["shapeshifter", "warn about a shapeshifter"]),
            new("Magnifying Glass", "A magnifying glass", ["Gray"], ["detective, interrogate"]),
            new("Notes", "Detective notes", ["Brown"], ["detective"]),
            new("Lightning", "A lightning bolt", ["Yellow"], ["shields in combinations", "yellow player"]),
            new("Chair", "A chair", ["Brown"], ["office or meeting room in combinations", "brown player"]),
            new("Fish", "A fish", ["Blue"], ["dock in combinations", "blue player"]),
            new("Saw", "A saw", ["Gray"], ["yellow impostor or impostor near in combinations"]),
            new("Stopwatch", "A stopwatch", ["Gray"], ["tracker", "impostor nearby in combinations"]),
            new("Wrench and Gavel", "A wrench and a gavel", ["Gray"], ["engineer and judge", "fix sabotage in combinations"]),
        ];

        private static readonly Dictionary<string, string> Aliases = new()
        {
            ["blackpaintarrow"] = "Ink Arrow",
            ["radar"] = "Computer",
            ["radarcomputer"] = "Computer",
            ["checkandquestionmarks"] = "Question Mark",
            ["goldenring"] = "Ring",
            ["scale"] = "Scales",
            ["greenwater"] = "H2O",
            ["blackwhitearrows"] = "Arrow",
            ["mountaineye"] = "Mountain",
            ["pizzaarrow"] = "Pizza",
            ["nosignalphone"] = "Phone",
            ["pirateflag"] = "Flag",
            ["acidbone"] = "Acid Bones",
            ["impostorpainting"] = "Painting",
            ["panweggs"] = "Cooking",
            ["bouncingrock"] = "Rock Skipping",
            ["cloudarrow"] = "Clouds",
            ["bluearrow"] = "Reverse",
            ["blacksnake"] = "Snake",
            ["maroonvacuum"] = "Vacuum Cleaner",
            ["treecloud"] = "Tree",
            ["cake"] = "Birthday Cake",
            ["vacuum"] = "Vacuum Cleaner",
            ["cloud"] = "Clouds",
            ["checkmarks"] = "Checkbox",
            ["checkboxes"] = "Checkbox",
        };

        private static string Normalize(string value)
        {
            if (string.IsNullOrWhiteSpace(value)) return "";
            string normalized = new string(value.Where(char.IsLetterOrDigit).ToArray()).ToLowerInvariant();
            if (normalized.StartsWith("message")) normalized = normalized["message".Length..];
            return normalized;
        }

        public static InfluencerImage Identify(string spriteOrAssetName)
        {
            string key = Normalize(spriteOrAssetName);
            if (key.Length == 0) return null;
            if (Aliases.TryGetValue(key, out string alias))
                key = Normalize(alias);
            return All.FirstOrDefault(image => Normalize(image.Name) == key);
        }

        public static string DescribeForLlm(string spriteOrAssetName)
        {
            var image = Identify(spriteOrAssetName);
            return image?.Describe()
                ?? $"Unknown influencer image '{spriteOrAssetName}'. Describe it only by its main colour: a mostly black image probably means the black player, a mostly yellow image probably means the yellow player, and so on.";
        }

        public static string DescribeCombinationForLlm(IEnumerable<string> spriteOrAssetNames)
        {
            var described = spriteOrAssetNames.Select(DescribeForLlm).ToList();
            return "Influencer message, " + described.Count + " image(s). One image can mean several things at once, mainly the colour of the impostor or player it points to, but also a warning, a direction, a room or a role. Read the images together: "
                + string.Join(" | ", described);
        }
    }
}

