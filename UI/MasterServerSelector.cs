using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using BeatSaberMarkupLanguage;
using BeatSaberMarkupLanguage.Attributes;
using BeatSaberMarkupLanguage.FloatingScreen;
using HMUI;
using MultiplayerCore.Patchers;
using ServerBrowser.Core;
using SiraUtil.Affinity;
using SiraUtil.Logging;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Zenject;

namespace ServerBrowser.UI
{
    internal sealed class MasterServerSelector : IInitializable, IDisposable, IAffinity
    {
        [Inject] private readonly NetworkConfigPatcher _network = null!;
        [Inject] private readonly MultiplayerModeSelectionFlowCoordinator _flow = null!;
        [Inject] private readonly JoiningLobbyViewController _joining = null!;
        [Inject] private readonly SiraLog _log = null!;

        private readonly MasterServer _official = new() { Name = "Official Servers" };
        private FloatingScreen _screen = null!;
        private MasterServer _current = null!;
        private bool _first = true;
        private MasterServer? _pending;
        private bool _returnToMainMenu;
        private bool _checking;
        private List<MasterServer> _servers = null!;
        [UIComponent("choice")] private Button _choice = null!;
        [Inject] private readonly Views.MasterServerSelectViewController _picker = null!;

        public void Initialize()
        {
            var imported = BeatTogetherServers.ImportOnce(MasterServer.Folder,
                Path.Combine(IPA.Utilities.UnityGame.UserDataPath, "BeatTogether.json"), message => _log.Warn(message));
            Reload();
            _current = _servers.FirstOrDefault(x => x.Name == (imported ?? Plugin.Config.SelectedMasterServer)) ?? _official;
            _log.Info($"Loaded {_servers.Count - 1} custom master servers. Selected: {_current.Name}");
            _screen = FloatingScreen.CreateFloatingScreen(new Vector2(90, 12), false,
                new Vector3(0, 3f, 4.35f), Quaternion.identity);
            _screen.gameObject.SetActive(false);
            _screen.GetComponent<CurvedCanvasSettings>().SetRadius(140);
            BSMLParser.Instance.Parse(
                "<horizontal child-align='MiddleCenter'><button id='choice' on-click='open' text='Master server' " +
                "pref-width='70' pref-height='9' hover-hint='Choose a master server'/></horizontal>",
                _screen.gameObject, this);
            UpdateLabel();
        }

        private void Reload()
        {
            _servers = MasterServer.Load(MasterServer.Folder, message => _log.Warn(message));
            _servers.Insert(0, _official);
        }

        private void UpdateLabel() =>
            _choice.GetComponentInChildren<TMP_Text>(true).text = _current.Name + "  ▾";

        [UIAction("open")]
        private void Open()
        {
            if (_flow.topViewController == null || _flow.topViewController.isInTransition) return;
            Reload();
            _picker.Populate(_servers, _current.Name, Select);
            _screen.gameObject.SetActive(false);
            _flow.ReplaceTopViewController(_picker, () => _flow.SetTitle("Select Master Server"),
                animationDirection: ViewController.AnimationDirection.Vertical);
        }

        private void Select(MasterServer server)
        {
            if (_picker.isInTransition || _flow.topViewController != _picker) return;
            // The picker occupies the mode selection slot. Switch directly to the
            // status check without briefly restoring the previous menu underneath it.
            _flow.DidDeactivate(false, false);
            _pending = server;
            _checking = true;
            Apply(server);
            _flow.DidActivate(false, true, false);
            _flow.ReplaceTopViewController(_joining, animationDirection: ViewController.AnimationDirection.Vertical);
        }

        [AffinityPrefix]
        [AffinityPatch(typeof(MultiplayerModeSelectionFlowCoordinator), "BackButtonWasPressed")]
        private bool Back(ViewController topViewController)
        {
            if (topViewController != _picker) return true;
            if (_picker.isInTransition) return false;
            var mode = _flow._multiplayerModeSelectionViewController;
            if (_returnToMainMenu)
                _flow.BackButtonWasPressed(mode);
            else
                _flow.ReplaceTopViewController(mode, animationDirection: ViewController.AnimationDirection.Vertical);
            return false;
        }

        [AffinityPostfix]
        [AffinityPatch(typeof(MultiplayerModeSelectionFlowCoordinator), "PresentMasterServerUnavailableErrorDialog")]
        private void Unavailable(MultiplayerUnavailableReason reason, long? maintenanceWindowEndTime)
        {
            // Keep the game's localized error and the status API's maintenance message.
            var dialog = _flow._simpleDialogPromptViewController;
            if (reason == MultiplayerUnavailableReason.MaintenanceMode &&
                maintenanceWindowEndTime is long end && end > 0 && end <= 253402300799L)
                dialog._messageText.text += "\n" + $"Expected end: {DateTimeOffset.FromUnixTimeSeconds(end).ToLocalTime():g}";
            _log.Info($"Master server unavailable: {(_pending ?? _current).Name} ({reason})");
            RollBack();
            _returnToMainMenu = true;
            dialog._didFinishAction = _ => Open();
        }

        private void RollBack()
        {
            _checking = false;
            if (_pending == null) return;
            _pending = null;
            Apply(_current);
        }

        private void Confirm()
        {
            _checking = false;
            _returnToMainMenu = false;
            if (_pending != null) _current = _pending;
            _pending = null;
            if (Plugin.Config.SelectedMasterServer != _current.Name)
                Plugin.Config.SelectedMasterServer = _current.Name;
            UpdateLabel();
        }

        // An unavailable custom status endpoint can yield no data on 1.47.0.
        // Keep the game on its error dialog instead of starting quick play setup.
        [AffinityPostfix]
        [AffinityPatch(typeof(MultiplayerUnavailableReasonMethods), "TryGetMultiplayerUnavailableReason")]
        private void HandleMissingStatus(MultiplayerStatusData? data, ref MultiplayerUnavailableReason reason,
            ref bool __result)
        {
            if (data != null || !_network.IsOverridingApi || !_flow.isActivated) return;
            reason = MultiplayerUnavailableReason.NetworkUnreachable;
            __result = true;
        }

        private void Apply(MasterServer server)
        {
            if (server == _official) _network.UseOfficialServer();
            else _network.UseCustomApiServer(server.GraphUrl, server.StatusUrl,
                server.MaxPlayers, null, !server.UseSsl);
        }

        [AffinityPrefix]
        [AffinityPatch(typeof(MultiplayerModeSelectionFlowCoordinator), "DidActivate")]
        private void Activate()
        {
            if (_screen == null) return;
            if (_first)
            {
                _first = false;
                Apply(_current);
            }
            _checking = true;
            _screen.gameObject.SetActive(false);
        }

        [AffinityPostfix]
        [AffinityPatch(typeof(MultiplayerModeSelectionFlowCoordinator), "TransitionDidFinish")]
        private void Position()
        {
            if (_screen == null || !_flow.isActivated || _flow.topViewController == null) return;
            if (_flow.topViewController == _flow._multiplayerModeSelectionViewController && _checking)
                Confirm();
            _screen.gameObject.SetActive(!_checking && _flow.topViewController == _flow._multiplayerModeSelectionViewController);
            var container = _flow.topViewController.transform.parent.parent;
            var scale = container.parent.localScale.y;
            _screen.transform.position = container.position + Vector3.up * (1.15f * scale);
            _screen.transform.localScale = container.localScale * scale;
            _choice.interactable = !_checking;
        }

        [AffinityPrefix]
        [AffinityPatch(typeof(MultiplayerModeSelectionFlowCoordinator), "DidDeactivate")]
        private void Deactivate()
        {
            RollBack();
            _returnToMainMenu = false;
            _screen?.gameObject.SetActive(false);
        }

        public void Dispose()
        {
            _picker.Release();
            if (_screen != null) UnityEngine.Object.Destroy(_screen.gameObject);
        }
    }
}
