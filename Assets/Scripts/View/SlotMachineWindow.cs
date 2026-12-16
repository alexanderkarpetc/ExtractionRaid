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
        readonly SlotPayline _payline = new SlotPayline();
        readonly Texture2D _vignette;
        readonly VisualElement _backdrop;
        const float FadeDuration = .25f;
        float _fadeTime;
        readonly Label _balance, _result;
        readonly VisualElement _jackpotRow, _tripleRow, _pairRow;
        VisualElement _paidRow;
        readonly Button _spin, _close;
        readonly Action _onClose;
        Action _restoreGameplayView;
        bool _waiting, _closed;
        SlotSpin _outcome;
        int _displayedBalance = -1;
        int _balanceFrom, _balanceTarget;
        float _balanceTime;
        SlotConfig _displayedConfig;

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
            var stage = root.Q("slot-stage");
            _preview = new SlotMachinePreview(Resources.Load<GameObject>("UI/SlotMachine/SlotMachinePreview"),
                root.Q("payouts"), stage);
            var screen = root.Q("slot-screen");
            _vignette = CreateVignette();
            _backdrop = new VisualElement { pickingMode = PickingMode.Ignore };
            _backdrop.AddToClassList("slot-backdrop");
            _backdrop.style.backgroundImage = _vignette;
            _backdrop.style.opacity = 0;
            screen.Insert(0, _backdrop);
            stage.style.backgroundImage = Background.FromRenderTexture(_preview.Texture);
            stage.Add(_payline);
            var layout = root.Q("slot-layout");
            screen.RegisterCallback<GeometryChangedEvent>(e =>
            {
                float scale = Mathf.Min(e.newRect.width / 1157f, e.newRect.height / 637f);
                layout.style.scale = new Scale(new Vector3(scale, scale, 1));
            });
            _balance = root.Q<Label>("slot-balance");
            _result = root.Q<Label>("slot-result");
            _spin = root.Q<Button>("slot-spin");
            var hit = _preview.ButtonRect();
            _spin.style.left = Length.Percent(hit.x * 100);
            _spin.style.top = Length.Percent(hit.y * 100);
            _spin.style.width = Length.Percent(hit.width * 100);
            _spin.style.height = Length.Percent(hit.height * 100);
            _close = root.Q<Button>("slot-close");

            _jackpotRow = root.Q("jackpot-row");
            _tripleRow = root.Q("triple-row");
            _pairRow = root.Q("pair-row");

            _spin.clicked += Request;
            _close.clicked += _onClose;
            Ready();
            SuspendGameplayView();
            _spin.Focus();
            UI.UiPanelHitTest.Invalidate();
            root.RegisterCallback<GeometryChangedEvent>(_ => UI.UiPanelHitTest.Invalidate());
        }

        void SuspendGameplayView()
        {
            // Leave the world camera rendering, but stop its independent cursor tracking.
            var camera = Camera.main;
            if (camera) Suspend(camera.GetComponent<RaidCameraController>());

            HideHud(UI.BattleHud.BattleHudOverlay.Instance);
            HideHud(UI.Hotbar.HotbarOverlay.Instance);
            HideHud(UI.Minimap.MinimapWindow.Instance);
            HideHud(UI.Controls.ControlsOverlay.Instance);
            Suspend(UI.Controls.ControlsOverlay.Instance);
            Suspend(Object.FindFirstObjectByType<MinimapPresenter>());
            Suspend(Object.FindFirstObjectByType<DeployArrowPresenter>());

            // Progress and status icons are children of the player's health bar.
            var player = Object.FindFirstObjectByType<PlayerView>();
            if (player) HideObject(player.GetComponentInChildren<WorldHealthBar>());
            HideObject(Object.FindFirstObjectByType<WorldStaminaRing>());
        }

        void HideHud(Component owner)
        {
            if (!owner || !owner.TryGetComponent<UIDocument>(out var document)) return;
            var root = document.rootVisualElement;
            if (root == null) return;
            // Some HUD presenters rewrite display every frame. Keep their bindings alive.
            var previous = root.style.visibility;
            root.style.visibility = Visibility.Hidden;
            _restoreGameplayView += () => root.style.visibility = previous;
        }

        void Suspend(Behaviour behaviour)
        {
            if (!behaviour || !behaviour.enabled) return;
            behaviour.enabled = false;
            _restoreGameplayView += () => { if (behaviour) behaviour.enabled = true; };
        }

        void HideObject(Component component)
        {
            if (!component || !component.gameObject.activeSelf) return;
            var target = component.gameObject;
            target.SetActive(false);
            _restoreGameplayView += () => { if (target) target.SetActive(true); };
        }

        static Texture2D CreateVignette()
        {
            const int size = 128;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = "Slot vignette",
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };
            var center = new Color(1, 1, 1, .70f);
            var rim = new Color(.48f, .56f, .64f, .82f);
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float u = 2f * x / (size - 1) - 1f;
                float v = 2f * y / (size - 1) - 1f;
                float edge = Mathf.SmoothStep(0, 1, (u * u + v * v) * .65f);
                pixels[y * size + x] = Color.Lerp(center, rim, edge);
            }
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            return texture;
        }

        static void SetAmount(Label label, long credits)
        {
            string value = credits.ToString("N0", System.Globalization.CultureInfo.InvariantCulture)
                .Replace(',', ' ');
            label.text = value + " CR";
            // Leave room for the caption even for a ten-digit wallet.
            bool wallet = label.name == "slot-balance";
            int extra = Mathf.Max(0, value.Length - (wallet ? 5 : 4));
            label.style.fontSize = (wallet ? 23f : 27f) * 8f / (8 + extra);
        }

        void ShowPaidRow(VisualElement row)
        {
            _paidRow?.RemoveFromClassList("paid");
            _paidRow = row;
            _paidRow?.AddToClassList("paid");
        }

        void AnimateBalance(int target)
        {
            _balanceFrom = _displayedBalance;
            _balanceTarget = target;
            _balanceTime = 0;
            if (_balanceFrom >= 0) return;
            _displayedBalance = target;
            SetAmount(_balance, target);
        }

        void TickBalance(float dt)
        {
            if (_displayedBalance == _balanceTarget) return;
            _balanceTime += dt;
            float duration = _balanceTarget > _balanceFrom ? .55f : .32f;
            double t = Mathf.SmoothStep(0, 1, _balanceTime / duration);
            int value = (int)Math.Round(_balanceFrom + (_balanceTarget - _balanceFrom) * t);
            if (value == _displayedBalance) return;
            _displayedBalance = value;
            SetAmount(_balance, value);
        }

        void Ready()
        {
            AnimateBalance(_wallet.Credits);
            var config = _session.SlotSettings;
            if (!SameSettings(config, _displayedConfig))
            {
                SetAmount(_jackpotRow.Q<Label>("jackpot"), (long)config.Jackpot * config.Bet);
                SetAmount(_tripleRow.Q<Label>("triple"), (long)config.Triple * config.Bet);
                SetAmount(_pairRow.Q<Label>("pair"), config.Bet);
            }
            bool wasInsufficient = _result.text == $"Need {_displayedConfig.Bet} CR to spin";
            _displayedConfig = config;
            bool enabled = SlotMachineSystem.CanSpin(_wallet, config);
            _spin.SetEnabled(enabled);
            if (!enabled && _wallet.Credits < config.Bet)
                _result.text = $"Need {config.Bet} CR to spin";
            else if (wasInsufficient) _result.text = "";
        }

        static bool SameSettings(SlotConfig a, SlotConfig b) =>
            a.Bet == b.Bet && a.Triple == b.Triple && a.Jackpot == b.Jackpot;

        void Request()
        {
            if (_waiting || _closed || _preview.Moving || !_session.RequestSpin(Resolve)) return;
            ShowPaidRow(null);
            _payline.Show(0);
            _waiting = true;
            _spin.SetEnabled(false);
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
            // The wallet has already settled. Reveal the payout only after the last stop.
            AnimateBalance(_wallet.Credits - _outcome.Payout);
            _preview.Spin(_outcome);
        }

        public void Tick()
        {
            // A slow import or first render should not skip a complete mechanical beat.
            float dt = Mathf.Min(Time.unscaledDeltaTime, 1f / 15f);
            TickBalance(dt);
            _payline.Tick(dt);
            if (_fadeTime < FadeDuration)
            {
                _fadeTime += Time.unscaledDeltaTime;
                _backdrop.style.opacity = Mathf.SmoothStep(0, 1, _fadeTime / FadeDuration);
            }
            bool moving = _preview.Moving;
            _preview.Tick(dt, _spin.enabledSelf && _spin.hasHoverPseudoState);
            if (_waiting || _preview.Moving) return;
            if (!moving)
            {
                if (_balanceTarget != _wallet.Credits || !SameSettings(_displayedConfig, _session.SlotSettings)) Ready();
                return;
            }
            int prize = _outcome.Payout;
            int winners = _outcome.WinningReels;
            _payline.Show(winners);
            if (prize == 0)
            {
                _result.text = "No match";
            }
            else
            {
                if (winners != 7)
                {
                    ShowPaidRow(_pairRow);
                    _preview.PlayRefund();
                    _result.text = "Pair";
                }
                else if (SlotMachineSystem.SymbolAt(_outcome.Left) == SlotMachineSystem.Symbol.Seven)
                {
                    ShowPaidRow(_jackpotRow);
                    _preview.PlayJackpot();
                    _result.text = $"JACKPOT / {prize} CR";
                }
                else
                {
                    ShowPaidRow(_tripleRow);
                    _preview.PlayWin();
                    _result.text = $"WIN / {prize} CR";
                }
            }
            Ready();
        }

        public void Dispose()
        {
            if (_closed) return;
            _closed = true;
            _restoreGameplayView?.Invoke();
            _restoreGameplayView = null;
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
            if (_vignette) Object.Destroy(_vignette);
            if (_panel) Object.Destroy(_panel);
        }
    }
}
