using System;
using System.Linq;
using IgnoranceCore;
using MultiplayerCore.Players;
using ServerBrowser.Models;
using ServerBrowser.Models.Enums;
using SiraUtil.Affinity;
using SiraUtil.Logging;
using Zenject;

namespace ServerBrowser.Core
{
    /// <summary>
    /// Collects server and lobby data from the multiplayer session, so it can be relayed to the server browser.
    /// </summary>
    // ReSharper disable once ClassNeverInstantiated.Global
    public class BssbDataCollector : IInitializable, IDisposable, IAffinity
    {
        [Inject] private readonly SiraLog _log = null!;
        [Inject] private readonly IBeatSaberMultiplayerSessionManager _multiplayerSession = null!;
        [Inject] private readonly ServerBrowserClient _serverBrowserClient = null!;
        [Inject] private readonly MpPlayerManager _mpPlayerManager = null!;

        // The create-form preference is not permission to publish a room joined by code.
        private BssbServer? _browserJoin;
        private bool _announceCreatedParty;
        internal bool AnnounceThisParty { get; set; }
        internal bool JoinedBrowserListing { get; private set; }

        internal void PrepareParty(bool announceCreatedParty = false, BssbServer? listing = null)
        {
            _browserJoin = listing;
            _announceCreatedParty = announceCreatedParty;
        }

        public bool SessionActive { get; private set; }
        public BssbServerDetail Current { get; private set; } = new();
        public MultiplayerResultsData? LastResults { get; private set; } = null;

        public event EventHandler? DataChanged;
        public event EventHandler<BssbServerDetail>? SessionEstablished;
        public event EventHandler? SessionEnded;

        public void Initialize()
        {
            _multiplayerSession.connectedEvent += HandleSessionConnected;
            _multiplayerSession.disconnectedEvent += HandleSessionDisconnected;
            _multiplayerSession.playerConnectedEvent += HandlePlayerConnected;
            _multiplayerSession.playerDisconnectedEvent += HandlePlayerDisconnected;
            _mpPlayerManager.PlayerConnectedEvent += HandleExtendedPlayerConnected;
        }

        public void Dispose()
        {
            _multiplayerSession.connectedEvent -= HandleSessionConnected;
            _multiplayerSession.disconnectedEvent -= HandleSessionDisconnected;
            _multiplayerSession.playerConnectedEvent -= HandlePlayerConnected;
            _multiplayerSession.playerDisconnectedEvent -= HandlePlayerDisconnected;
            _mpPlayerManager.PlayerConnectedEvent -= HandleExtendedPlayerConnected;
        }

        internal void TriggerDataChanged()
        {
            DataChanged?.Invoke(this, EventArgs.Empty);
        }

        private void HandleSessionConnected()
        {
            _log.Info($"Multiplayer session connected (syncTime={_multiplayerSession.syncTime})");

            SessionActive = true;

            var listing = _browserJoin;
            JoinedBrowserListing = listing != null && !listing.IsDirectConnect && !Current.IsQuickPlay
                && !string.IsNullOrEmpty(listing.ServerCode) && listing.ServerCode == Current.ServerCode
                && !string.IsNullOrEmpty(listing.MasterGraphUrl)
                && listing.MasterGraphUrl?.TrimEnd('/') == Current.MasterGraphUrl?.TrimEnd('/');
            AnnounceThisParty = _announceCreatedParty || JoinedBrowserListing;
            PrepareParty();

            if (JoinedBrowserListing && !string.IsNullOrWhiteSpace(listing?.Name))
                Current.Name = listing!.Name;
            else if (IsPartyLeader)
                Current.Name = _serverBrowserClient.PreferredServerName;

            HandlePlayerConnected(_multiplayerSession.connectionOwner);
            HandlePlayerConnected(_multiplayerSession.localPlayer);

            foreach (var connectedPlayer in _multiplayerSession.connectedPlayers)
            {
                if (!connectedPlayer.isConnected || connectedPlayer.isKicked)
                    continue;

                HandlePlayerConnected(connectedPlayer);
            }

            if (Current.IsBeatTogetherHost)
                _log.Info("Detected a BeatTogether host");
            else if (Current.IsBeatUpServerHost)
                _log.Info("Detected a BeatUpServer host");
            else if (Current.IsBeatNetHost)
                _log.Info("Detected a BeatNet host");
            else if (Current.IsAwsGameLiftHost)
                _log.Info("Detected an Amazon GameLift host");

            Current.ServerTypeCode = DetermineServerType();

            SessionEstablished?.Invoke(this, Current);
        }

        private void HandleSessionDisconnected(DisconnectedReason reason)
        {
            if (!SessionActive)
                return;

            _log.Info($"Multiplayer session disconnected (reason={reason})");

            SessionActive = false;

            SessionEnded?.Invoke(this, EventArgs.Empty);
            AnnounceThisParty = false;
            JoinedBrowserListing = false;
            PrepareParty();
        }

        private void HandlePlayerConnected(IBeatSaberConnectedPlayer player)
        {
            if (ContainsPlayer(player.userId))
                return;

            _log.Info($"Player connected (sortIndex={player.sortIndex}, userId={player.userId}, "
                      + $"userName={player.userName}, isMe={player.isMe}, isConnectionOwner={player.isConnectionOwner}, "
                      + $"currentLatency={player.currentLatency})");

            var bssbServerPlayer = BssbServerPlayer.FromConnectedPlayer(player);
            bssbServerPlayer.IsPartyLeader = (Current.ManagerId == player.userId);

            if (bssbServerPlayer.IsMe)
            {
                bssbServerPlayer.PlatformType = _serverBrowserClient.PlatformKey;
                bssbServerPlayer.PlatformUserId = _serverBrowserClient.PlatformUserInfo?.platformUserId;
            }
            else
            {
                var extendedPlayerInfo = _mpPlayerManager.GetPlayer(bssbServerPlayer.UserId!);

                if (extendedPlayerInfo != null)
                {
                    bssbServerPlayer.PlatformType = extendedPlayerInfo.Platform.ToString();
                    bssbServerPlayer.PlatformUserId = extendedPlayerInfo.PlatformId;
                }
            }

            Current.Players.Add(bssbServerPlayer);

            DataChanged?.Invoke(this, EventArgs.Empty);
        }

        private void HandlePlayerDisconnected(IConnectedPlayer player)
        {
            _log.Info($"Player disconnected (userId={player.userId}, userName={player.userName})");

            var playerToRemove = Current.Players.FirstOrDefault(p => p.UserId == player.userId);

            if (playerToRemove == null)
                return;

            Current.Players.Remove(playerToRemove);

            DataChanged?.Invoke(this, EventArgs.Empty);
        }

        private void HandleExtendedPlayerConnected(IConnectedPlayer basePlayer, MpPlayerData extendedPlayerInfo)
        {
            var dataPlayer = Current.Players.FirstOrDefault(p => p.UserId == basePlayer.userId);

            if (dataPlayer is null)
                return;

            dataPlayer.PlatformType = extendedPlayerInfo.Platform.ToString();
            dataPlayer.PlatformUserId = extendedPlayerInfo.PlatformId;
        }

        private string DetermineServerType()
        {
            if (Current.IsOfficial)
                return Current.IsQuickPlay ? "vanilla_quickplay" : "vanilla_dedicated";

            if (Current.IsBeatTogetherHost)
                return Current.IsQuickPlay ? "beattogether_quickplay" : "beattogether_dedicated";

            if (Current.IsBeatUpServerHost)
                return Current.IsQuickPlay ? "beatupserver_quickplay" : "beatupserver_dedicated";
            
            if (Current.IsBeatNetHost)
                return Current.IsQuickPlay ? "beatnet_quickplay" : "beatnet_custom";

            return "unknown";
        }

        public bool ContainsPlayer(string userId) => Current.Players.Any(p => p.UserId == userId);

        public bool IsPartyLeader =>
            !string.IsNullOrEmpty(Current.ManagerId) && _multiplayerSession.localPlayer.userId == Current.ManagerId;

        [AffinityPostfix]
        [AffinityPatch(typeof(GameLiftConnectionManager), "HandleConnectToServerSuccess")]
        private void HandleGameLiftPreConnect(string playerSessionId, string hostName, int port, string gameSessionId,
            string secret, string code, BeatmapLevelSelectionMask selectionMask, GameplayServerConfiguration configuration)
        {
            // nb: HandleConnectToServerSuccess means handshake is complete, and we are about to reconnect to the
            //  dedicated server for the actual multiplayer session - we're not yet actually successfully connected.

            _log.Info($"Game will connect to GameLift session (playerSessionId={playerSessionId}, "
                      + $"hostName={hostName}, " 
                      + $"port={port}, "
                      + $"gameSessionId/remoteUserId={gameSessionId}, "
                      + $"secret={secret}, code={code}, "
                      + $"maxPlayerCount={configuration.maxPlayerCount}, "
                      + $"discoveryPolicy={configuration.discoveryPolicy}, "
                      + $"gameplayServerMode={configuration.gameplayServerMode}, "
                      + $"songSelectionMode={configuration.songSelectionMode})");

            // https://docs.aws.amazon.com/gamelift/latest/apireference/API_PlayerSession.html

            // playerSessionId is "psess-{GUID}"
            //  A unique identifier for a player session.

            // gameSessionId is an AWS identifier (ARN) starting with "arn:aws:gamelift:" and equals the dedi's user id
            //  A unique identifier for the game session that the player session is connected to.

            Current.ServerCode = code;
            Current.RemoteUserId = gameSessionId;
            Current.RemoteUserName = null;
            Current.HostSecret = (string.IsNullOrEmpty(secret) ? gameSessionId : secret);
            Current.ManagerId = null;
            Current.PlayerLimit = configuration.maxPlayerCount;
            Current.GameplayMode = configuration.gameplayServerMode;
            Current.MasterGraphUrl = _serverBrowserClient.MasterGraphUrl;
            Current.MasterStatusUrl = _serverBrowserClient.MasterStatusUrl;
            Current.EndPoint = new DnsEndPoint(hostName, port);
            Current.LobbyDifficulty = selectionMask.difficulties.ToBssbDifficulty();

            Current.Key = null;
            Current.Name = null;
            Current.LobbyState = null;
            Current.MultiplayerCoreVersion = _serverBrowserClient.MultiplayerCoreVersion;
            Current.MultiplayerExtensionsVersion = _serverBrowserClient.MultiplayerExtensionsVersion;

            Current.Level = null;
            Current.Players.Clear();

            Current.ServerTypeCode = DetermineServerType();

            DataChanged?.Invoke(this, EventArgs.Empty);
        }

        [AffinityPostfix]
        [AffinityPatch(typeof(LobbyGameStateController), "StartMultiplayerLevel")]
        private void HandleStartMultiplayerLevel(ILevelGameplaySetupData gameplaySetupData,
            IBeatmapLevelData beatmapLevelData, Action beforeSceneSwitchCallback, LobbyGameStateController __instance)
        {
            var levelId = gameplaySetupData.beatmapKey.levelId;
            var beatmapLevel = __instance._beatmapLevelsModel.GetBeatmapLevel(levelId)!;
            
            var beatmapDifficulty = gameplaySetupData.beatmapKey.difficulty;
            var beatmapCharacteristic = gameplaySetupData.beatmapKey.characteristic;
            var gameplayModifiers = gameplaySetupData.gameplayModifiers;
            
            _log.Info($"Starting multiplayer level (" +
                      $"levelID={levelId}, " +
                      $"songName={beatmapLevel.songName}, " +
                      $"songSubName={beatmapLevel.songSubName}, " +
                      $"songAuthorName={beatmapLevel.songAuthorName}, " +
                      $"difficulty={beatmapDifficulty}, " +
                      $"characteristic={beatmapCharacteristic}, " +
                      $"modifiers={gameplayModifiers}" +
                      $")");

            Current.Level = BssbServerLevel.FromLevelStartData(beatmapLevel, beatmapDifficulty, gameplayModifiers,
                beatmapCharacteristic.SerializedName());

            if (Current.Level.Difficulty.HasValue && Current.LobbyDifficulty != BssbDifficulty.All)
                Current.LobbyDifficulty = Current.Level.Difficulty.Value.ToBssbDifficulty();
            
            Current.LevelDifficulty = beatmapDifficulty.ToBssbDifficulty();

            DataChanged?.Invoke(this, EventArgs.Empty);
        }

        [AffinityPrefix]
        [AffinityPatch(typeof(IgnoranceClient), "ThreadWorker")]
        private void PrefixIgnoranceClientThread(IgnoranceClient __instance)
        {
            if (__instance.UseSsl)
            {
                _log.Info("Ignorance connection encryption enabled (enet_dtls)");
                Current.EncryptionMode = "enet_dtls";
            }
            else
            {
                _log.Info("Ignorance connection encryption is disabled");
                Current.EncryptionMode = "none";
            }
        }

        [AffinityPostfix]
        [AffinityPatch(typeof(LobbyPlayersDataModel), "SetPlayerIsPartyOwner")]
        private void HandleSetPlayerIsPartyOwner(string userId, bool isPartyOwner)
        {
            if (!isPartyOwner)
                return;

            Current.ManagerId = userId;

            foreach (var player in Current.Players)
            {
                var wasPartyLeader = player.IsPartyLeader;
                player.IsPartyLeader = (player.UserId == userId);

                if (!wasPartyLeader && player.IsPartyLeader)
                {
                    var isLocalPlayer = _multiplayerSession.localPlayer.userId == player.UserId;

                    _log.Info($"Party leader changed to (userId={player.UserId}, " +
                              $"userName={player.UserName}, isMe={isLocalPlayer})");

                    if (isLocalPlayer && String.IsNullOrEmpty(Current.Name))
                        // Set server name if it wasn't set at session start (workaround for BeatTogether hosts)
                        Current.Name = _serverBrowserClient.PreferredServerName;
                }
            }

            DataChanged?.Invoke(this, EventArgs.Empty);
        }

        [AffinityPostfix]
        [AffinityPatch(typeof(MultiplayerController), "PerformSongStartSync")]
        private void HandleSongStartSync(MultiplayerPlayerStartState localPlayerSyncState,
            MultiplayerController __instance)
        {
            var sessionGameId = __instance._sessionGameId;

            _log.Info($"Multiplayer song started (sessionGameId={sessionGameId}, " +
                      $"localPlayerSyncState={localPlayerSyncState})");

            if (Current.Level is not null)
                Current.Level.SessionGameId = sessionGameId;

            DataChanged?.Invoke(this, EventArgs.Empty);
        }

        [AffinityPostfix]
        [AffinityPatch(typeof(MultiplayerLevelScenesTransitionSetupData), "Finish")]
        private void HandleMultiplayerLevelFinish(MultiplayerResultsData resultsData)
        {
            LastResults = resultsData;
            TriggerDataChanged();
        }
    }
}