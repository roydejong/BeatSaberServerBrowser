using System;
using MultiplayerCore.Patchers;
using IPA.Utilities;
using ServerBrowser.Utils;
using SiraUtil.Logging;
using Zenject;
using Version = Hive.Versioning.Version;

namespace ServerBrowser.Core
{
    /// <summary>
    /// Integrates server browser ops with the game client and MultiplayerCore.
    /// </summary>
    // ReSharper disable once ClassNeverInstantiated.Global
    public class ServerBrowserClient : IInitializable
    {
        [Inject] private readonly SiraLog _log = null!;
        [Inject] private readonly PluginConfig _config = null!;
        [Inject] private readonly OculusStudios.Platform.Core.IPlatform _platform = null!;
        [Inject] private readonly NetworkConfigPatcher _patcher = null!;
        [Inject] private readonly INetworkConfig _networkConfig = null!;
        [Inject] private readonly BssbDataCollector _dataCollector = null!;

        public void Initialize()
        {
            LoadModdedStatus();
            LoadPlatformUserInfo();
        }

        #region Game Version

        public string GameVersionRaw => UnityGame.GameVersion.ToString();

        public string GameVersionNoSuffix
        {
            get
            {
                var raw = GameVersionRaw;
                var separatorIdx = raw.IndexOf('_');
                return separatorIdx > 0 ? raw.Substring(0, separatorIdx) : raw;
            }
        }

        #endregion
        
        #region Mod Status

        public Version? MultiplayerCoreVersion { get; private set; } = null;
        public Version? MultiplayerExtensionsVersion { get; private set; } = null;

        private void LoadModdedStatus()
        {
            MultiplayerCoreVersion = ModCheck.MultiplayerCore.InstalledVersion;
            MultiplayerExtensionsVersion = ModCheck.MultiplayerExtensions.InstalledVersion;

            _log.Debug($"Checked related mods (multiplayerCoreVersion={MultiplayerCoreVersion}, " +
                      $"multiplayerExtensionsVersion={MultiplayerExtensionsVersion?.ToString() ?? "Not installed"})");
        }

        #endregion

        #region Master Server

        public string MasterGraphUrl => _networkConfig.graphApiBaseUrl;

        public string MasterGraphHostname
        {
            get
            {
                try
                {
                    var uri = new Uri(MasterGraphUrl);
                    return uri.Host;
                }
                catch (UriFormatException)
                {
                    return MasterGraphUrl;
                }
            }
        }

        public bool UsingOfficialMaster => !_patcher.IsOverridingApi;

        public bool UsingBeatTogetherMaster => MasterGraphHostname.EndsWith(".beattogether.systems");

        public string MasterStatusUrl => _patcher.MasterServerStatusUrl ?? MasterGraphUrl.TrimEnd('/') + "/beat_saber_multiplayer_status";

        #endregion

        #region Server Name

        public string PreferredServerName => (!string.IsNullOrWhiteSpace(_config.ServerName)
            ? _config.ServerName
            : DefaultServerName)!;

        public string DefaultServerName => PlatformUserInfo is not null
            ? $"{PlatformUserInfo.userName}'s game"
            : "Untitled Beat Game";

        #endregion

        #region UserInfo

        public UserInfo? PlatformUserInfo { get; private set; } = null!;
        public UserInfo.Platform? Platform => PlatformUserInfo?.platform;
        public string PlatformKey => Platform?.ToString() ?? "unknown";

        private void LoadPlatformUserInfo()
        {
            try
            {
                var platform = _platform.key switch
                {
                    "steam" => UserInfo.Platform.Steam,
                    "oculus" or "oculus-mock" => UserInfo.Platform.Oculus,
                    "mock" => UserInfo.Platform.Test,
                    _ => throw new NotSupportedException($"Unsupported platform: {_platform.key}")
                };
                var user = _platform.user;
                PlatformUserInfo = new UserInfo(platform, user.userId.ToString(), user.displayName);
                _log.Debug($"Loaded platform user info (platform={PlatformUserInfo.platform}, " +
                           $"userName={PlatformUserInfo.userName}, platformUserId={PlatformUserInfo.platformUserId})");

                _dataCollector.Current.ReportingPlatformKey = PlatformKey;
            }
            catch (Exception ex)
            {
                _log.Error($"Failed to load platform user info: {ex}");
            }
        }

        #endregion
    }
}