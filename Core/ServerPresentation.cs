using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace ServerBrowser.Core
{
    // One instance per opening. Local aliases often share a status endpoint and icon.
    internal sealed class ServerPresentation
    {
        private static readonly HttpClient Client = new()
        {
            Timeout = TimeSpan.FromSeconds(6),
            MaxResponseContentBufferSize = 2 * 1024 * 1024
        };
        private readonly Dictionary<string, Task<JObject>> _statuses = new();
        private readonly Dictionary<string, Task<byte[]>> _images = new();
        private readonly CancellationToken _token;
        private readonly Action<string> _warn;

        public ServerPresentation(CancellationToken token, Action<string> warn)
        {
            _token = token;
            _warn = warn;
        }

        private async Task<byte[]> Fetch(string url)
        {
            if (!MasterServer.ValidUrl(url)) throw new InvalidDataException("Invalid web address.");
            using var response = await Client.GetAsync(url, _token);
            response.EnsureSuccessStatusCode();
            return await response.Content.ReadAsByteArrayAsync();
        }

        private async Task<JObject> FetchStatus(string url) =>
            JObject.Parse(Encoding.UTF8.GetString(await Fetch(url)).TrimStart('\uFEFF'));

        private static string? Field(JObject obj, string key, int limit)
        {
            var value = obj.GetValue(key, StringComparison.OrdinalIgnoreCase);
            if (value?.Type != JTokenType.String) return null;
            var text = value.ToString().Trim();
            return text.Length <= limit && !text.Any(char.IsControl) ? text : null;
        }

        internal static string Availability(JObject status, long now)
        {
            var code = (int?)status["status"];
            if (code == 2) return "Offline";
            if (code == 0) return "Online";
            if (code != 1) return "Unknown";

            var start = (long?)(status["maintenance_start_time"] ?? status["maintenanceStartTime"]) ?? 0;
            var end = (long?)(status["maintenance_end_time"] ?? status["maintenanceEndTime"]) ?? 0;
            if (end <= now) return "Online";
            var until = DateTimeOffset.FromUnixTimeSeconds(end).ToLocalTime();
            if (start <= now) return $"Maintenance until {until:g}";
            var from = DateTimeOffset.FromUnixTimeSeconds(start).ToLocalTime();
            return $"Online · Maintenance {from:g} – {until:t}";
        }

        public async Task Update(MasterServer server)
        {
            if (!_statuses.TryGetValue(server.StatusUrl, out var task))
                _statuses.Add(server.StatusUrl, task = FetchStatus(server.StatusUrl));
            var status = await task;
            _token.ThrowIfCancellationRequested();
            server.Availability = Availability(status, DateTimeOffset.UtcNow.ToUnixTimeSeconds());
            var name = Field(status, "name", 128);
            var description = Field(status, "description", 512);
            var image = Field(status, "image_url", 2048) ?? Field(status, "imageUrl", 2048);
            if (!string.IsNullOrEmpty(image))
                image = Uri.TryCreate(new Uri(server.StatusUrl), image, out var url) &&
                    MasterServer.ValidUrl(url.AbsoluteUri) ? url.AbsoluteUri : null;

            // Never replace endpoints, TLS policy, party size or the user's local selection key.
            var document = JObject.Parse(server.Source);
            bool dirty = false;
            void Set(string key, string? value)
            {
                if (value == null) return;
                var existing = document.Property(key, StringComparison.OrdinalIgnoreCase);
                if ((existing?.Value.ToString() ?? "") == value) return;
                document[existing?.Name ?? key] = value;
                dirty = true;
            }
            Set("statusName", name);
            Set("description", description);
            Set("imageUrl", image);
            server.StatusName = name ?? server.StatusName;
            server.Description = description ?? server.Description;
            server.ImageUrl = image == "" ? null : image ?? server.ImageUrl;
            if (!dirty) return;
            var path = server.SourcePath;
            var temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                if (!File.Exists(path) || File.ReadAllText(path) != server.Source) return;
                File.WriteAllText(temp, document.ToString(Formatting.Indented));
                File.Replace(temp, path, null);
            }
            catch (Exception ex) { _warn($"Cannot save display info for {server.Name}: {ex.Message}"); }
            finally { if (File.Exists(temp)) File.Delete(temp); }
        }

        private static string IconStem(string url)
        {
            using var hash = SHA256.Create();
            var key = BitConverter.ToString(hash.ComputeHash(Encoding.UTF8.GetBytes(url))).Replace("-", "");
            return Path.Combine(MasterServer.Folder, "Icons", key);
        }

        private static readonly byte[] PngSignature = { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A };
        private static readonly string[] Extensions = { ".png", ".jpg", ".img" };

        private static string? ImageExtension(byte[] bytes)
        {
            if (bytes.Take(PngSignature.Length).SequenceEqual(PngSignature)) return ".png";
            if (bytes.Length >= 3 && bytes[0] == 0xFF && bytes[1] == 0xD8 && bytes[2] == 0xFF) return ".jpg";
            return null;
        }

        public byte[]? ReadIcon(string url) => ReadCachedIcon(IconStem(url));

        private byte[]? ReadCachedIcon(string stem)
        {
            try
            {
                foreach (var extension in Extensions)
                {
                    var path = stem + extension;
                    var file = new FileInfo(path);
                    if (!file.Exists || file.Length > Client.MaxResponseContentBufferSize) continue;
                    var bytes = File.ReadAllBytes(path);
                    var format = ImageExtension(bytes);
                    if (format == null) continue;
                    if (extension == ".img" && !File.Exists(stem + format))
                    {
                        // Migration is optional. A read-only cache still works offline.
                        try { File.Move(path, stem + format); }
                        catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
                        {
                            _warn($"Cannot rename cached server icon: {ex.Message}");
                        }
                    }
                    return bytes;
                }
                return null;
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                _warn($"Cannot read server icon: {ex.Message}");
                return null;
            }
        }

        public Task<byte[]> GetIcon(string url)
        {
            if (!_images.TryGetValue(url, out var task)) _images.Add(url, task = Fetch(url));
            return task;
        }

        public void SaveIcon(string url, byte[] bytes) => WriteCachedIcon(IconStem(url), bytes);

        private static void WriteCachedIcon(string stem, byte[] bytes)
        {
            var extension = ImageExtension(bytes);
            if (extension == null) return;
            var path = stem + extension;
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            var temp = path + ".tmp";
            File.WriteAllBytes(temp, bytes);
            if (File.Exists(path)) File.Replace(temp, path, null);
            else File.Move(temp, path);

            // The same URL can switch formats. Retire old copies only after a successful write.
            foreach (var other in Extensions)
                if (other != extension) File.Delete(stem + other);
        }
    }
}
