using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Encodings.Web;
using System.Text.Json;
using AMG.Utilities;

namespace AMG.AI.LLM
{
    public class LlmLearning
    {
        public string Id { get; set; } = Guid.NewGuid().ToString("N")[..8];
        public DateTime CreatedAt { get; set; } = DateTime.Now;
        public int Round { get; set; }
        public string Agent { get; set; }

        public string Source { get; set; }

        public string DeveloperSaid { get; set; }

        public string Situation { get; set; }

        public string Learning { get; set; }
    }

    public static class LlmLearningStore
    {
        public const string FileName = "LlmLearnings.json";

        private static readonly object FileLock = new();

        private static readonly JsonSerializerOptions Options = new()
        {
            WriteIndented = true,
            Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
        };

        public static string FilePath => ModPaths.Data(FileName);

        public static bool TryAdd(LlmLearning learning, out string error)
        {
            error = null;

            try
            {
                lock (FileLock)
                {
                    var all = Load();
                    all.Add(learning);

                    string path = FilePath;
                    string tmp = path + ".tmp";
                    File.WriteAllText(tmp, JsonSerializer.Serialize(all, Options));

                    if (File.Exists(path)) File.Replace(tmp, path, null);
                    else File.Move(tmp, path);
                }

                return true;
            }
            catch (Exception e)
            {
                LogManager.LogError($"[LLM] Could not save the learning: {e}");
                error = e.Message;
                return false;
            }
        }

        private static List<LlmLearning> Load()
        {
            string path = FilePath;
            if (!File.Exists(path)) return [];

            try
            {
                return JsonSerializer.Deserialize<List<LlmLearning>>(File.ReadAllText(path), Options) ?? [];
            }
            catch (JsonException)
            {
                File.Copy(path, path + ".corrupt", true);
                return [];
            }
        }
    }
}
