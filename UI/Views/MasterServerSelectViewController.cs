using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using HMUI;
using ServerBrowser.Assets;
using ServerBrowser.Core;
using ServerBrowser.UI.Toolkit;
using ServerBrowser.UI.Toolkit.Components;
using ServerBrowser.Util;
using SiraUtil.Logging;
using UnityEngine;
using UnityEngine.UI;
using Zenject;

namespace ServerBrowser.UI.Views
{
    internal sealed class MasterServerSelectViewController : ViewController
    {
        [Inject] private readonly LayoutBuilder _builder = null!;
        [Inject] private readonly SiraLog _log = null!;
        private readonly Dictionary<MasterServer, TkMasterServerCell> _cells = new();
        private readonly Dictionary<string, Sprite> _icons = new();
        private readonly HashSet<string> _checkedIcons = new();
        private CancellationTokenSource? _refresh;
        private MasterServer _selected = null!;
        private Action<MasterServer> _confirm = null!;
        private TkVerticalLayoutScrollView _scroll = null!;
        private LayoutContainer _content = null!;

        private void BuildLayout(LayoutContainer root)
        {
            root.GameObject.TryRemoveComponent<ContentSizeFitter>();
            root.GameObject.TryRemoveComponent<LayoutElement>();
            var rootRect = root.GameObject.GetComponent<RectTransform>();
            rootRect.offsetMin = new Vector2(35f, -35f);
            rootRect.offsetMax = new Vector2(-35f, 0f);
            rootRect.sizeDelta = new Vector2(-70f, 35f);

            var verticalSplit = root.AddVerticalLayoutGroup("VerticalSplit",
                expandChildHeight: true, expandChildWidth: true, childAlignment: TextAnchor.MiddleCenter);
            verticalSplit.PreferredWidth = 100f;

            _scroll = verticalSplit.AddVerticalLayoutScrollView();
            _scroll.SetScrollPerCellHeight(9f);

            _content = _scroll.Content!;
            _content.InsertMargin(-1f, 4f);

            var bottomHorizontal = verticalSplit.AddHorizontalLayoutGroup("BottomControls");
            bottomHorizontal.PreferredWidth = 90f;
            bottomHorizontal.PreferredHeight = 10f;

            var applyButton = bottomHorizontal.AddButton("Select server", true,
                preferredWidth: 40f, preferredHeight: 13f);

            applyButton.AddClickHandler(() => _confirm(_selected));
        }

        public void Populate(List<MasterServer> servers, string current, Action<MasterServer> confirm)
        {
            if (_content == null) BuildLayout(_builder.Init(this));
            Clear();
            _refresh = new CancellationTokenSource();
            _confirm = confirm;
            _selected = servers.FirstOrDefault(x => x.Name == current) ?? servers[0];
            var status = new ServerPresentation(_refresh.Token, message => _log.Warn(message));
            foreach (var server in servers)
            {
                var cell = _content!.AddMasterServerCell();
                _cells.Add(server, cell);
                cell.ClickedEvent += Highlight;
                Draw(server);
                if (server != servers[0]) Refresh(server, status, _refresh.Token);
            }
            Highlight(_selected);
            _scroll.ScrollToTop(false);
        }

        private void Highlight(MasterServer selected)
        {
            _selected = selected;
            foreach (var pair in _cells) pair.Value.SetIsSelected(pair.Key == selected);
        }

        private void Draw(MasterServer server)
        {
            bool official = string.IsNullOrEmpty(server.GraphUrl);
            string title = server.Name;
            if (!string.IsNullOrWhiteSpace(server.StatusName) && server.StatusName != title)
                title += " · " + server.StatusName;
            string description = official ? "Beat Saber Official Multiplayer (OST/DLC Only)"
                : string.IsNullOrWhiteSpace(server.Description) ? server.GraphUrl.Split(new[] { "://" }, 2,
                    StringSplitOptions.None).Last().TrimEnd('/') : server.Description;
            var icon = official ? Sprites.OfficialServerIcon : Sprites.PlaceholderSabers;
            if (server.ImageUrl != null && _icons.TryGetValue(server.ImageUrl, out var cached)) icon = cached;
            if (!official) description = server.Availability + "  ·  " + description;
            _cells[server].SetData(server, title, description, icon);
        }

        private async void Refresh(MasterServer server, ServerPresentation status, CancellationToken token)
        {
            try
            {
                if (server.ImageUrl != null && !_icons.ContainsKey(server.ImageUrl))
                    SetIcon(server, status.ReadIcon(server.ImageUrl));
                try { await status.Update(server); }
                catch (Exception ex) when (!token.IsCancellationRequested)
                {
                    server.Availability = "Unreachable";
                    _log.Debug($"Using saved status for {server.Name}: {ex.Message}");
                }
                token.ThrowIfCancellationRequested();
                Draw(server);
                var url = server.ImageUrl;
                if (url == null || !_checkedIcons.Add(url)) return;
                var previous = status.ReadIcon(url);
                if (!_icons.ContainsKey(url)) SetIcon(server, previous);
                var bytes = await status.GetIcon(url);
                token.ThrowIfCancellationRequested();
                if (previous != null && previous.SequenceEqual(bytes) && _icons.ContainsKey(url)) return;
                if (SetIcon(server, bytes)) status.SaveIcon(url, bytes);
            }
            catch (OperationCanceledException) when (token.IsCancellationRequested) { }
            catch (Exception ex) { _log.Warn($"Could not refresh {server.Name}: {ex.Message}"); }
        }

        private bool SetIcon(MasterServer server, byte[]? bytes)
        {
            if (bytes == null || server.ImageUrl == null) return false;
            var sprite = Sprites.LoadSpriteRaw(bytes);
            if (sprite == null) return false;
            if (_icons.TryGetValue(server.ImageUrl, out var old))
            {
                Destroy(old.texture);
                Destroy(old);
            }
            _icons[server.ImageUrl] = sprite;
            foreach (var entry in _cells.Keys.Where(x => x.ImageUrl == server.ImageUrl)) Draw(entry);
            _log.Debug($"Loaded master server icon for {server.Name}");
            return true;
        }

        private void Clear()
        {
            _refresh?.Cancel();
            _refresh?.Dispose();
            _refresh = null;
            foreach (var cell in _cells.Values)
            {
                cell.GameObject.SetActive(false);
                Destroy(cell.GameObject);
            }
            _cells.Clear();
            _checkedIcons.Clear();
        }

        public override void DidDeactivate(bool removedFromHierarchy, bool screenSystemDisabling)
        {
            base.DidDeactivate(removedFromHierarchy, screenSystemDisabling);
            _refresh?.Cancel();
        }

        internal void Release()
        {
            Clear();
            foreach (var icon in _icons.Values)
            {
                Destroy(icon.texture);
                Destroy(icon);
            }
            _icons.Clear();
        }
    }
}
