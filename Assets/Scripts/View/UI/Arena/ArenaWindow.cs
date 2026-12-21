using System.Collections.Generic;
using System.Text;
using Adapters;
using ApplicationCore;
using Session;
using State;
using UnityEngine;
using UnityEngine.UIElements;
using View.UI.Attachments;
using View.UI.Inventory;

namespace View.UI.Arena
{
    /// <summary>
    /// Arena front end: connect → pick a side → score, kill feed, respawn and result.
    /// Shows <see cref="ArenaSession.State"/> and forwards clicks; holds no rules.
    /// </summary>
    [RequireComponent(typeof(UIDocument))]
    public class ArenaWindow : MonoBehaviour
    {
        const float FeedSeconds = 8f;
        const float FriendsRefreshSeconds = 3f;
        const int SortingOrder = 110; // above the HUD, below pause (250)

        PanelSettings _panel;
        VisualElement _hud, _connect, _teams, _feed, _center;
        Label _blueScore, _redScore, _target, _status, _blueRoster, _redRoster;
        Label _centerTitle, _centerText, _results;
        Button _hostBtn, _joinBtn, _steamBtn;
        VisualElement _invites;
        ScrollView _friends;
        TextField _address;
        int _feedKey;
        float _nextFriendsAt;
        readonly HashSet<ulong> _invited = new();

        void Awake()
        {
            var tree = Resources.Load<VisualTreeAsset>("UI/Arena/Arena");
            var styles = Resources.Load<StyleSheet>("UI/Arena/Arena");
            var template = Resources.Load<PanelSettings>("UI/PauseMenu/PauseMenuPanelSettings");
            if (tree == null || template == null)
            {
                Debug.LogError("[ArenaWindow] Missing UI/Arena/Arena.uxml or the PanelSettings template.");
                enabled = false;
                return;
            }

            // A copy, so the sort order does not leak into the pause menu.
            _panel = Instantiate(template);
            _panel.name = "ArenaPanelSettings (runtime)";
            _panel.sortingOrder = SortingOrder;
            _panel.scaleMode = PanelScaleMode.ScaleWithScreenSize;
            _panel.referenceResolution = new Vector2Int(1920, 1080);
            _panel.screenMatchMode = PanelScreenMatchMode.MatchWidthOrHeight;
            _panel.match = 0.5f;

            var document = GetComponent<UIDocument>();
            document.panelSettings = _panel;
            document.visualTreeAsset = tree;

            var root = document.rootVisualElement;
            root.style.flexGrow = 1;
            root.pickingMode = PickingMode.Ignore;
            if (styles != null && !root.styleSheets.Contains(styles)) root.styleSheets.Add(styles);

            _hud = root.Q("hud");
            _connect = root.Q("connect");
            _teams = root.Q("teams");
            _feed = root.Q("feed");
            _center = root.Q("center");
            _blueScore = root.Q<Label>("blueScore");
            _redScore = root.Q<Label>("redScore");
            _target = root.Q<Label>("target");
            _status = root.Q<Label>("status");
            _blueRoster = root.Q<Label>("blueRoster");
            _redRoster = root.Q<Label>("redRoster");
            _centerTitle = root.Q<Label>("centerTitle");
            _centerText = root.Q<Label>("centerText");
            _results = root.Q<Label>("results");
            _address = root.Q<TextField>("address");
            _hostBtn = root.Q<Button>("hostBtn");
            _joinBtn = root.Q<Button>("joinBtn");
            _steamBtn = root.Q<Button>("steamBtn");
            _invites = root.Q("invites");
            _friends = root.Q<ScrollView>("friends");

            _steamBtn.clicked += () => App.Instance.Arena?.HostSteamGame();
            _hostBtn.clicked += () => App.Instance.Arena?.HostGame();
            _joinBtn.clicked += () => App.Instance.Arena?.JoinGame(_address.value);
            root.Q<Button>("menuBtn").clicked += AppBootstrap.QuitToMainMenu;
            root.Q<Button>("leaveBtn").clicked += () => App.Instance.Arena?.LeaveGame();
            root.Q<Button>("blueBtn").clicked += () => App.Instance.Arena?.PickTeam(ArenaTeam.Blue);
            root.Q<Button>("redBtn").clicked += () => App.Instance.Arena?.PickTeam(ArenaTeam.Red);

            Show(_hud, false);
            Show(_teams, false);
        }

        void OnDestroy()
        {
            if (_panel != null) Destroy(_panel);
        }

        void Update()
        {
            var arena = App.IsInitialized ? App.Instance.Arena : null;
            var raid = App.IsInitialized ? App.Instance.RaidSession?.RaidState : null;
            if (arena?.State == null || raid == null) return;

            var state = arena.State;
            bool picked = state.LocalTeam != ArenaTeam.None;
            Show(_connect, !arena.IsOnline);
            Show(_teams, arena.IsOnline && !picked);
            Show(_hud, arena.IsOnline && picked);

            if (!arena.IsOnline)
            {
                bool idle = arena.LinkStatus == ArenaLinkStatus.Offline;
                _hostBtn.SetEnabled(idle);
                _joinBtn.SetEnabled(idle);
                _steamBtn.SetEnabled(idle);
                _invited.Clear();
                _nextFriendsAt = 0f;
                _status.text = arena.StatusText;
            }
            else if (!picked)
            {
                _blueRoster.text = Roster(state, ArenaTeam.Blue, withStats: false);
                _redRoster.text = Roster(state, ArenaTeam.Red, withStats: false);
                Show(_invites, arena.CanInvite);
                if (arena.CanInvite) RefreshFriends(arena);
            }
            else
            {
                RefreshHud(state, raid);
            }

            if (raid.PlayerEntity == null) CloseGameplayWindows();
        }

        void RefreshFriends(ArenaSession arena)
        {
            if (Time.unscaledTime < _nextFriendsAt) return;
            _nextFriendsAt = Time.unscaledTime + FriendsRefreshSeconds;

            _friends.Clear();
            foreach (var friend in arena.OnlineFriends())
            {
                var row = new VisualElement();
                row.AddToClassList("ar-friend");
                row.Add(new Label(friend.InGame ? $"{friend.Name} (in game)" : friend.Name)
                    { enableRichText = false });

                ulong id = friend.Id;
                var button = new Button { text = "INVITE" };
                button.AddToClassList("ar-btn");
                button.clicked += () =>
                {
                    if (arena.Invite(id)) _invited.Add(id);
                    _nextFriendsAt = 0f;
                };
                if (_invited.Contains(id))
                {
                    button.text = "SENT";
                    button.SetEnabled(false);
                }
                row.Add(button);
                _friends.Add(row);
            }
            if (_friends.childCount == 0) _friends.Add(new Label("No friends online."));
        }

        void RefreshHud(ArenaState state, RaidState raid)
        {
            _blueScore.text = state.BlueScore.ToString();
            _redScore.text = state.RedScore.ToString();
            _target.text = $"TO {state.TargetScore}";
            RefreshFeed(state, raid.ElapsedTime);

            if (state.Phase == ArenaPhase.Ended)
            {
                ShowCenter(
                    state.Winner == ArenaTeam.Blue ? "BLUE TEAM WINS" : "RED TEAM WINS",
                    $"Next match in {SecondsLeft(state.RestartAt, raid.ElapsedTime)}",
                    Roster(state, ArenaTeam.Blue, true) + "\n" + Roster(state, ArenaTeam.Red, true),
                    state.Winner);
            }
            else if (raid.PlayerEntity == null && raid.ElapsedTime < state.RespawnAt)
            {
                ShowCenter("YOU DIED", $"Respawn in {SecondsLeft(state.RespawnAt, raid.ElapsedTime)}",
                    "", ArenaTeam.None);
            }
            else
            {
                Show(_center, false);
            }
        }

        void ShowCenter(string title, string text, string results, ArenaTeam tint)
        {
            Show(_center, true);
            _centerTitle.text = title;
            _centerText.text = text;
            _results.text = results;
            _centerTitle.EnableInClassList("ar-blue-text", tint == ArenaTeam.Blue);
            _centerTitle.EnableInClassList("ar-red-text", tint == ArenaTeam.Red);
        }

        // Rebuilt only when a line appears or expires.
        void RefreshFeed(ArenaState state, float now)
        {
            int key = 17;
            foreach (var entry in state.KillFeed)
                if (now - entry.Time < FeedSeconds) key = key * 31 + entry.Time.GetHashCode();
            if (key == _feedKey) return;
            _feedKey = key;

            _feed.Clear();
            foreach (var entry in state.KillFeed)
            {
                if (now - entry.Time >= FeedSeconds) continue;

                var row = new VisualElement { pickingMode = PickingMode.Ignore };
                row.AddToClassList("ar-feed-row");
                if (!string.IsNullOrEmpty(entry.Killer))
                {
                    row.Add(FeedLabel(entry.Killer, TeamClass(entry.KillerTeam)));
                    row.Add(FeedLabel("killed", "ar-neutral-text"));
                }
                row.Add(FeedLabel(entry.Victim, TeamClass(entry.VictimTeam)));
                if (string.IsNullOrEmpty(entry.Killer)) row.Add(FeedLabel("died", "ar-neutral-text"));
                if (entry.Points > 0) row.Add(FeedLabel($"+{entry.Points}", "ar-feed-points"));
                _feed.Add(row);
            }
        }

        static Label FeedLabel(string text, string className)
        {
            var label = new Label(text) { pickingMode = PickingMode.Ignore, enableRichText = false };
            label.AddToClassList(className);
            return label;
        }

        static string TeamClass(ArenaTeam team) => team switch
        {
            ArenaTeam.Blue => "ar-blue-text",
            ArenaTeam.Red => "ar-red-text",
            _ => "ar-neutral-text",
        };

        static string Roster(ArenaState state, ArenaTeam team, bool withStats)
        {
            var text = new StringBuilder();
            foreach (var player in state.Players)
            {
                if (player.Team != team) continue;
                if (text.Length > 0) text.Append('\n');
                text.Append(player.Name);
                if (withStats)
                    text.Append($": {player.PlayerKills} players, {player.BotKills} bots, {player.Deaths} deaths");
            }
            return text.ToString();
        }

        static int SecondsLeft(float at, float now) => Mathf.Max(0, Mathf.CeilToInt(at - now));

        // These windows are driven by the live player and would hang open after death.
        static void CloseGameplayWindows()
        {
            if (AttachmentEditorWindow.Instance != null && AttachmentEditorWindow.Instance.IsOpen)
                AttachmentEditorWindow.Instance.Close();
            if (InventoryWindow.Instance != null && InventoryWindow.Instance.IsOpen)
                InventoryWindow.Instance.Close();
        }

        static void Show(VisualElement element, bool visible)
        {
            element.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
        }
    }
}
