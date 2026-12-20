using ApplicationCore;
using View.Audio;
using State;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;
using View.UI.Attachments;
using View.UI.Controls;
using View.UI.CraftingMockup;
using View.UI.EndOfRaid;
using View.UI.Inventory;
using View.UI.Progression;
using View.UI.WeaponBuilder;

namespace View.UI.PauseMenu
{
    /// <summary>
    /// In-raid pause overlay (UI Toolkit). Esc opens a centered popup with
    /// Resume / Settings / Exit-to-menu; Esc again (or Resume) closes it.
    ///
    /// While open the game is frozen (<see cref="Time.timeScale"/> = 0) and gameplay
    /// input is blocked. Own UIDocument host spawned by <see cref="AppBootstrap"/>,
    /// rendered above all HUD/modal panels (PanelSettings sort order 250).
    ///
    /// Esc is shared with every other modal/overlay, so the menu only *opens* when
    /// no other UI surface is up — those windows consume Esc to close themselves
    /// first. Visual language mirrors the MainMenu screen.
    /// </summary>
    // Runs BEFORE the modal/overlay presenters (which close themselves on Esc and may
    // flip their open-state the same frame). Reading their state first means one Esc
    // closes the top surface; a later Esc — with nothing else open — opens the menu.
    [DefaultExecutionOrder(-200)]
    [RequireComponent(typeof(UIDocument))]
    public partial class PauseMenuWindow : MonoBehaviour
    {
        public static PauseMenuWindow Instance { get; private set; }

        UIDocument _doc;
        VisualElement _root;
        Button _resumeBtn;
        Button _settingsBtn;
        Button _exitBtn;

        GraphicsPreferences _graphics;
        static readonly int[] FrameRates = { 30, 60, 75, 90, 120, 144, 165, 240, -1 };
        SliderInt _music, _effects;
        AudioSource _sample;
        float _nextSample;
        bool _settingsOpen;
        bool _isOpen;
        float _savedTimeScale = 1f;

        public bool IsOpen => _isOpen;

        void Awake()
        {
            Instance = this;
            BuildDocument();
        }

        void OnDestroy()
        {
            if (_settingsOpen) PlayerPrefs.Save();
            if (Instance == this) Instance = null;
            // Never leave the game frozen if we're torn down while paused.
            if (_isOpen) Time.timeScale = _savedTimeScale;
        }

        void Update()
        {
            if (_root == null) return;

            var kb = Keyboard.current;
            if (_capturing != null)
            {
                CaptureBinding(kb);
                return;
            }
            if (kb == null || !kb[Key.Escape].wasPressedThisFrame) return;

            if (_isOpen)
            {
                if (_settingsOpen) ShowSettings(false);
                else Resume();
            }
            else if (CanOpen())
            {
                Open();
            }
        }

        // ── Build ─────────────────────────────────────────────

        void BuildDocument()
        {
            var tree = Resources.Load<VisualTreeAsset>("UI/PauseMenu/PauseMenu");
            var styles = Resources.Load<StyleSheet>("UI/PauseMenu/PauseMenu");
            var panel = Resources.Load<PanelSettings>("UI/PauseMenu/PauseMenuPanelSettings");

            if (tree == null || panel == null)
            {
                Debug.LogError("[PauseMenu] Missing UXML or PanelSettings in Resources/UI/PauseMenu/.");
                return;
            }

            // Re-apply scale config in code — Unity caches PanelSettings asset edits
            // unreliably across domain reloads (renders tiny on 4K otherwise).
            // Mirrors ControlsOverlay / docs/ai/ui-styling.md.
            panel.scaleMode = PanelScaleMode.ScaleWithScreenSize;
            panel.referenceResolution = new Vector2Int(1920, 1080);
            panel.screenMatchMode = PanelScreenMatchMode.MatchWidthOrHeight;
            panel.match = 0.5f;

            _doc = GetComponent<UIDocument>();
            _doc.panelSettings = panel;
            _doc.visualTreeAsset = tree;

            _root = _doc.rootVisualElement;
            if (_root == null) return;

            if (styles != null && !_root.styleSheets.Contains(styles))
                _root.styleSheets.Add(styles);

            _root.style.flexGrow = 1;

            _resumeBtn = _root.Q<Button>("resumeBtn");
            _settingsBtn = _root.Q<Button>("settingsBtn");
            _exitBtn = _root.Q<Button>("exitBtn");

            if (_resumeBtn != null) _resumeBtn.clicked += Resume;
            if (_exitBtn != null) _exitBtn.clicked += OnExitClicked;
            _settingsBtn.clicked += () => ShowSettings(true);
            _root.Q<Button>("backBtn").clicked += () => ShowSettings(false);
            BuildControls();
            _root.Q<Button>("audioTab").clicked += () => SelectPage("audio");
            _root.Q<Button>("graphicsTab").clicked += () => SelectPage("graphics");
            _root.Q<Button>("applyBtn").clicked += () =>
            {
                _graphics.SaveAndApply();
                _root.Q<Button>("applyBtn").SetEnabled(false);
            };
            _music = _root.Q<SliderInt>("music");
            _effects = _root.Q<SliderInt>("effects");
            _music.RegisterValueChangedCallback(e =>
            {
                AudioPreferences.SetMusic(e.newValue);
                RefreshPercentages();
            });
            _effects.RegisterValueChangedCallback(e =>
            {
                AudioPreferences.SetEffects(e.newValue);
                RefreshPercentages();
                PreviewEffects();
            });

            // Hidden until Esc.
            _root.style.display = DisplayStyle.None;
        }

        // ── Open / close gating ───────────────────────────────

        /// <summary>
        /// True only when the pause menu may take Esc — there must be a live raid
        /// and no other modal/overlay open (those consume Esc to close themselves).
        /// </summary>
        static bool CanOpen()
        {
            if (!App.IsInitialized) return false;
            var player = App.Instance.RaidSession?.RaidState?.PlayerEntity;
            if (player == null) return false;

            if (player.IsInMenu) return false; // quests / notes / craft / deploy / npc
            if (InventoryWindow.Instance != null && InventoryWindow.Instance.IsOpen) return false;
            if (WeaponBuilderWindow.Instance != null && WeaponBuilderWindow.Instance.IsOpen) return false;
            if (AttachmentEditorWindow.Instance != null && AttachmentEditorWindow.Instance.IsOpen) return false;
            if (ControlsOverlay.Instance != null && ControlsOverlay.Instance.IsOpen) return false;
            if (EndOfRaidWindow.Instance != null && EndOfRaidWindow.Instance.IsVisible) return false;
            if (ProgressionWindow.Instance != null && ProgressionWindow.Instance.IsOpen) return false;
            if (CraftingMockupWindow.Instance != null && CraftingMockupWindow.Instance.IsVisible) return false;

            return true;
        }

        public void Open()
        {
            if (_isOpen || _root == null) return;
            _isOpen = true;

            _savedTimeScale = Time.timeScale;
            Time.timeScale = 0f;
            if (App.IsInitialized) App.Instance.SetGameplayInputBlocked(true);
            SetPausedFlag(true); // folds into IsInMenu → hotkeys can't open menus behind us

            _root.style.display = DisplayStyle.Flex;
        }

        public void Resume()
        {
            if (!_isOpen || _root == null) return;
            if (_settingsOpen) ShowSettings(false);
            _isOpen = false;

            Time.timeScale = _savedTimeScale;
            if (App.IsInitialized) App.Instance.SetGameplayInputBlocked(false);
            SetPausedFlag(false);

            _root.style.display = DisplayStyle.None;
        }

        void ShowSettings(bool show)
        {
            CancelCapture();
            _settingsOpen = show;
            _root.Q("buttons").style.display = show ? DisplayStyle.None : DisplayStyle.Flex;
            _root.Q("panel").EnableInClassList("pm-settings", show);
            _root.Q("settings").style.display = show ? DisplayStyle.Flex : DisplayStyle.None;
            _root.Q<Label>("heading").text = show ? "Settings" : "Paused";
            _root.Q<Label>("subtitle").text = "EXTRACTION RAID";
            if (show)
            {
                BuildGraphics();
                SelectPage("audio");
                _music.SetValueWithoutNotify(AudioPreferences.Music);
                _effects.SetValueWithoutNotify(AudioPreferences.Effects);
                RefreshPercentages();
                _music.Focus();
            }
            else
            {
                PlayerPrefs.Save();
                _settingsBtn.Focus();
            }
        }

        void SelectPage(string page)
        {
            CancelCapture();
            foreach (string tab in new[] { "audio", "graphics", "controls" })
            {
                _root.Q(tab).style.display = tab == page ? DisplayStyle.Flex : DisplayStyle.None;
                _root.Q(tab + "Tab").EnableInClassList("pm-selected", tab == page);
            }
            _root.Q("applyBtn").style.display = page == "graphics" ? DisplayStyle.Flex : DisplayStyle.None;
            _root.Q("resetBtn").style.display = page == "controls" ? DisplayStyle.Flex : DisplayStyle.None;
        }

        void BuildGraphics()
        {
            _graphics = GraphicsPreferences.Read();
            _root.Q("graphics").Clear();
            var sizes = GraphicsPreferences.Resolutions();
            if (!sizes.Contains(_graphics.Size)) _graphics.Size = sizes[sizes.Count - 1];
            AddOption("Resolution", sizes.IndexOf(_graphics.Size), sizes.Count,
                i => $"{sizes[i].x} × {sizes[i].y}", i => _graphics.Size = sizes[i]);
            AddOption("Display mode", _graphics.Fullscreen ? 1 : 0, 2,
                i => i == 1 ? "Fullscreen" : "Windowed", i => _graphics.Fullscreen = i == 1);
            string[] levels = { "Low", "Medium", "High" };
            AddOption("Graphics quality", _graphics.Quality, levels.Length,
                i => levels[i], i => _graphics.Quality = i);
            AddOption("FPS limit", System.Array.IndexOf(FrameRates, _graphics.Fps), FrameRates.Length,
                i => FrameRates[i] < 0 ? "Unlimited" : FrameRates[i].ToString(),
                i => _graphics.Fps = FrameRates[i]);
            _root.Q<Button>("applyBtn").SetEnabled(false);
        }

        void AddOption(string title, int index, int count, System.Func<int, string> format,
            System.Action<int> set)
        {
            var row = new VisualElement();
            row.AddToClassList("pm-option");
            var caption = new Label(title);
            caption.AddToClassList("pm-option-name");
            row.Add(caption);
            if (index < 0) index = count - 1;
            var value = new Label(format(index));
            value.AddToClassList("pm-option-value");
            void Step(int direction)
            {
                index = (index + direction + count) % count;
                set(index);
                value.text = format(index);
                _root.Q<Button>("applyBtn").SetEnabled(true);
            }
            var previous = new Button(() => Step(-1)) { text = "<" };
            var next = new Button(() => Step(1)) { text = ">" };
            previous.AddToClassList("pm-btn");
            next.AddToClassList("pm-btn");
            row.Add(previous);
            row.Add(value);
            row.Add(next);
            _root.Q("graphics").Add(row);
        }

        void RefreshPercentages()
        {
            _root.Q<Label>("musicPercent").text = $"{AudioPreferences.Music}%";
            _root.Q<Label>("effectsPercent").text = $"{AudioPreferences.Effects}%";
        }

        void PreviewEffects()
        {
            if (_sample == null)
            {
                _sample = gameObject.AddComponent<AudioSource>();
                _sample.playOnAwake = false;
                _sample.clip = Resources.Load<AudioClip>("Audio/UI/SlotStop");
            }
            _sample.volume = .44f * Dev.ViewCheats.Config.Audio.MasterSfx * AudioPreferences.EffectsGain;
            if (_sample.volume <= 0f || _sample.clip == null || Time.unscaledTime < _nextSample) return;
            _sample.Play();
            _nextSample = Time.unscaledTime + .18f;
        }

        static void SetPausedFlag(bool paused)
        {
            if (!App.IsInitialized) return;
            var player = App.Instance.RaidSession?.RaidState?.PlayerEntity;
            if (player != null) player.IsPaused = paused;
        }

        void OnExitClicked()
        {
            // Restore time before tearing the app down so the menu scene runs normally.
            Time.timeScale = 1f;
            _isOpen = false;
            AppBootstrap.QuitToMainMenu();
        }
    }
}
