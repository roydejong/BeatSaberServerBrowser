using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json;

namespace ServerBrowser.Core
{
    internal sealed class MasterServer
    {
        public static string Folder => Path.Combine(IPA.Utilities.UnityGame.UserDataPath, "ServerBrowser", "MasterServers");

        [JsonIgnore] internal string Availability { get; set; } = "Checking…";
        public string Name { get; set; } = "";
        public string GraphUrl { get; set; } = "";
        public string StatusUrl { get; set; } = "";
        internal const int DefaultMaxPlayers = 8;
        public int MaxPlayers { get; set; } = DefaultMaxPlayers;
        public bool UseSsl { get; set; } = true;
        [JsonIgnore] internal string SourcePath { get; private set; } = "";
        [JsonIgnore] internal string Source { get; private set; } = "";
        public string? StatusName { get; set; }
        public string? ImageUrl { get; set; }
        public string Description { get; set; } = "";

        // Also accept an individual server object copied from BeatTogether.json.
        [JsonProperty] private string ServerName { set => Name = value; }
        [JsonProperty] private string ApiUrl { set => GraphUrl = value; }
        [JsonProperty] private string StatusUri { set => StatusUrl = value; }
        [JsonProperty] private int MaxPartySize { set => MaxPlayers = value; }
        [JsonProperty] private bool DisableSsl { set => UseSsl = !value; }

        public override string ToString() => Name;

        internal static bool ValidUrl(string value) =>
            Uri.TryCreate(value, UriKind.Absolute, out var uri) &&
            (uri.Scheme == "http" || uri.Scheme == "https") &&
            uri.UserInfo.Length == 0 && uri.Fragment.Length == 0;

        public static List<MasterServer> Load(string folder, Action<string> warn)
        {
            var servers = new List<MasterServer>();
            var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "Official Servers" };
            try
            {
                Directory.CreateDirectory(folder);
                foreach (var file in Directory.GetFiles(folder, "*.json").OrderBy(x => x, StringComparer.OrdinalIgnoreCase))
                {
                    try
                    {
                        var source = File.ReadAllText(file);
                        var server = JsonConvert.DeserializeObject<MasterServer>(source);
                        if (server == null || string.IsNullOrWhiteSpace(server.Name) ||
                            server.Name.Any(char.IsControl) || server.Name.Contains("<") ||
                            !ValidUrl(server.GraphUrl) || !ValidUrl(server.StatusUrl) ||
                            server.MaxPlayers < 2 || server.MaxPlayers > 254)
                            throw new InvalidDataException("Check name, graphUrl, statusUrl and maxPlayers (2-254).");

                        server.Name = server.Name.Trim();
                        if (!names.Add(server.Name))
                            throw new InvalidDataException("Duplicate or reserved server name.");
                        server.SourcePath = file;
                        server.Source = source;
                        if (string.IsNullOrWhiteSpace(server.ImageUrl)) server.ImageUrl = null;
                        servers.Add(server);
                    }
                    catch (Exception ex) when (ex is InvalidDataException || ex is IOException || ex is UnauthorizedAccessException || ex is JsonException)
                    {
                        warn($"Skipping {Path.GetFileName(file)}: {ex.Message}");
                    }
                }
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                warn($"Cannot load master servers: {ex.Message}");
            }
            return servers;
        }
    }
}
