using System;
using Session;
using Systems;
using UnityEngine;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

namespace View
{
    public sealed class SlotMachineWindow : IDisposable
    {
        readonly RaidSession _session;
        readonly Player _wallet;
        readonly GameObject _host;
        readonly PanelSettings _panel;
        readonly SlotMachinePreview _preview;
        readonly RenderTexture _backdrop;
        readonly Label _balance, _result, _tip;
        readonly Button _spin, _close;
        readonly Action _onClose;
        bool _waiting, _closed;
        SlotSpin _outcome;
        int _displayedBalance = -1;

        public SlotMachineWindow(RaidSession session, Player wallet, Action onClose)
        {
            _session = session;
            _wallet = wallet;
            _onClose = onClose;
            _panel = Object.Instantiate(Resources.Load<PanelSettings>("UI/Dialogue/NpcDialoguePanelSettings"));
            _panel.scaleMode = PanelScaleMode.ScaleWithScreenSize;
            _panel.referenceResolution = new Vector2Int(1920, 1080);
            _panel.screenMatchMode = PanelScreenMatchMode.MatchWidthOrHeight;
            _panel.match = .5f;
            _panel.sortingOrder = 201; // Above the deploy arrow, below pause.
            _host = new GameObject("Slot Machine");
            var doc = _host.AddComponent<UIDocument>();
            doc.panelSettings = _panel;
            doc.visualTreeAsset = Resources.Load<VisualTreeAsset>("UI/SlotMachine/SlotMachine");
            var root = doc.rootVisualElement;
            root.style.flexGrow = 1;
            _preview = new SlotMachinePreview(Resources.Load<GameObject>(
                "Environment/Prefabs/Props/Household/ER_SlotMachine_A"));
            var screen = root.Q("slot-screen");
            _backdrop = CaptureRoom(Camera.main);
            if (_backdrop) screen.style.backgroundImage = Background.FromRenderTexture(_backdrop);
            var stage = root.Q("slot-stage");
            stage.style.backgroundImage = Background.FromRenderTexture(_preview.Texture);
            screen.RegisterCallback<GeometryChangedEvent>(e =>
            {
                // Keep the button hot spot in model space even on ultrawide panels.
                float size = Mathf.Min(e.newRect.height, e.newRect.width * .59f);
                stage.style.width = size;
                stage.style.height = size;
            });
            _tip = root.Q<Label>("slot-tip");
            _balance = root.Q<Label>("slot-balance");
            _result = root.Q<Label>("slot-result");
            _spin = root.Q<Button>("slot-spin");
            _close = root.Q<Button>("slot-close");
            var config = session.SlotSettings;
            root.Q<Label>("jackpot").text = $"{config.Jackpot * config.Bet} CR";
            root.Q<Label>("triple").text = $"{config.Triple * config.Bet} CR";
            root.Q<Label>("slot-guide").text = $"One spin costs {config.Bet} CR. Match symbols on the center row.";
            _spin.clicked += Request;
            _close.clicked += _onClose;
            Ready();
            _spin.Focus();
            UI.UiPanelHitTest.Invalidate();
            root.RegisterCallback<GeometryChangedEvent>(_ => UI.UiPanelHitTest.Invalidate());
        }

        // One soft, low-resolution world frame behind the modal, without the gameplay HUD.
        static RenderTexture CaptureRoom(Camera source)
        {
            if (!source) return null;
            const int height = 180;
            int width = Mathf.Max(1, Mathf.RoundToInt(height * source.aspect));
            var room = new RenderTexture(width, height, 0)
            {
                filterMode = FilterMode.Bilinear
            };
            var camera = new GameObject("Slot backdrop").AddComponent<Camera>();
            camera.CopyFrom(source);
            camera.enabled = false;
            var frame = RenderTexture.GetTemporary(width * 4, height * 4, 24);
            var half = RenderTexture.GetTemporary(width * 2, height * 2);
            var previous = RenderTexture.active;
            try
            {
                camera.targetTexture = frame;
                camera.Render();
                Graphics.Blit(frame, half);
                Graphics.Blit(half, room);
            }
            finally
            {
                camera.targetTexture = null;
                RenderTexture.active = previous;
                RenderTexture.ReleaseTemporary(half);
                RenderTexture.ReleaseTemporary(frame);
                Object.Destroy(camera.gameObject);
            }
            return room;
        }

        void Ready()
        {
            _displayedBalance = _wallet.Credits;
            _balance.text = $"Balance   {_displayedBalance:N0} CR";
            bool enabled = SlotMachineSystem.CanSpin(_wallet, _session.SlotSettings);
            _spin.SetEnabled(enabled);
            _tip.text = enabled ? $"Spin  ·  {_session.SlotSettings.Bet} CR" : "Unavailable";
            if (!enabled && _displayedBalance < _session.SlotSettings.Bet)
                _result.text = $"Need {_session.SlotSettings.Bet} CR to spin";
        }

        void Request()
        {
            if (_waiting || _closed || _preview.Moving || !_session.RequestSpin(Resolve)) return;
            _waiting = true;
            _spin.SetEnabled(false);
            _tip.text = "Spinning...";
            _result.text = "";
        }

        void Resolve(SlotSpin? spin)
        {
            if (_closed) return;
            _waiting = false;
            if (!spin.HasValue)
            {
                _result.text = "Spin cancelled";
                Ready();
                return;
            }
            _outcome = spin.Value;
            _preview.Spin(_outcome);
        }

        public void Tick()
        {
            bool moving = _preview.Moving;
            _preview.Tick(Time.unscaledDeltaTime, _spin.enabledSelf && _spin.hasHoverPseudoState);
            if (_waiting || _preview.Moving) return;
            if (!moving)
            {
                if (_displayedBalance != _wallet.Credits) Ready();
                return;
            }
            var config = _session.SlotSettings;
            int prize = _outcome.Payout;
            _result.text = prize == 0 ? "No match" : prize == config.Bet ? "Pair   /   Bet returned"
                : prize == config.Bet * config.Jackpot ? $"JACKPOT   /   {prize} CR" : $"WIN   /   {prize} CR";
            Ready();
        }

        public void Dispose()
        {
            if (_closed) return;
            _closed = true;
            _spin.clicked -= Request;
            _close.clicked -= _onClose;
            // During scene teardown Unity can destroy either root before the presenter.
            if (_host)
            {
                _host.SetActive(false);
                Object.Destroy(_host);
            }
            UI.UiPanelHitTest.Invalidate();
            _preview.Dispose();
            if (_backdrop) Object.Destroy(_backdrop);
            if (_panel) Object.Destroy(_panel);
        }
    }
}
