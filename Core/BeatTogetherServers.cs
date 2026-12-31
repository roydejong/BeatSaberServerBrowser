using System;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace ServerBrowser.Core
{
    internal static class BeatTogetherServers
    {
        internal const string DefaultName = "BeatTogether";

        // Only seed a new folder. Deleting a file should remove that entry permanently.
        internal static string? ImportOnce(string folder, string config, Action<string> warn)
        {
            if (Directory.Exists(folder)) return null;
            try
            {
                var legacy = File.Exists(config) ? JObject.Parse(File.ReadAllText(config)) : null;
                var servers = legacy?["Servers"] as JArray ?? new JArray();
                Directory.CreateDirectory(folder);
                int index = 0;
                foreach (var item in servers.OfType<JObject>())
                {
                    var name = (string?)item["ServerName"];
                    if (string.IsNullOrWhiteSpace(name) || name == "Official Servers") continue;
                    var safe = string.Concat(name.Select(c => Path.GetInvalidFileNameChars().Contains(c) ? '_' : c));
                    var file = Path.Combine(folder, $"{++index:00}-{safe}.json");
                    using var writer = new StreamWriter(new FileStream(file, FileMode.CreateNew, FileAccess.Write));
                    writer.WriteLine(item.ToString(Formatting.Indented));
                }
                if (index == 0)
                {
                    // Match the public server shipped by BeatTogether, without a plugin dependency.
                    var starter = new
                    {
                        name = DefaultName,
                        graphUrl = "http://master.beattogether.systems:8989",
                        statusUrl = "http://master.beattogether.systems/status",
                        maxPlayers = 20,
                        useSsl = false
                    };
                    var path = Path.Combine(folder, $"01-{DefaultName}.json");
                    using var writer = new StreamWriter(new FileStream(path, FileMode.CreateNew, FileAccess.Write));
                    writer.WriteLine(JsonConvert.SerializeObject(starter, Formatting.Indented));
                }
                return (string?)legacy?["SelectedServer"];
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is JsonException)
            {
                warn($"Master server setup failed: {ex.Message}");
                return null;
            }
        }
    }
}
