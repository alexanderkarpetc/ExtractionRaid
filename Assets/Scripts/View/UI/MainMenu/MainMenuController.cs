using Save;
using View.UI.PauseMenu;
using View.Audio;
using UnityEngine;
using ApplicationCore;
using Cysharp.Threading.Tasks;
using UnityEngine.UIElements;

namespace View.UI.MainMenu
{
    /// <summary>
    /// Main menu screen built with UI Toolkit. Lives in the MainMenu scene as a
    /// standalone component — does not depend on App / AppBootstrap. Save state
    /// is read directly via <see cref="SaveManager"/>; the actual game systems
    /// initialize once the hideout loads (its own AppBootstrap takes over).
    /// </summary>
    [ExecuteAlways]
    [DefaultExecutionOrder(-100)]
    [RequireComponent(typeof(UIDocument))]
    public partial class MainMenuController : MonoBehaviour
    {
        const string ArenaSceneName = "FactoryArena";

        [SerializeField, InspectorName("Station Texture"), Tooltip("Optional station override. Leave empty for the original background.")]
        Texture2D background;

        [Header("Menu audio")]
        [SerializeField, InspectorName("Station Music")] AudioClip music;
        [SerializeField] AudioClip campMusic;
        [SerializeField] AudioClip selectionSound;
        [SerializeField] AudioClip pressSound;
        [SerializeField, Range(0, 1)] float musicVolume = .29f;
        [SerializeField, Range(0, 1)] float effectsVolume = MenuSounds.DefaultVolume;

        [Header("Camp ambience")]
        [SerializeField, Range(0, 1)] float campfireVolume = .56f;
        [SerializeField, Range(0, 1)] float breezeVolume = .21f;
        [SerializeField, Range(0, 1)] float canopyVolume = .25f;

        [Header("Station ambience")]
        [SerializeField, Range(0, 1)] float ambienceVolume = .25f;

        AudioSource _wind, _station, _campfire, _canopy;
        Backdrop _audioBackdrop;
        readonly System.Random _variation = new System.Random();
        AudioClip[] _birds, _steam, _rails;
        float _ambienceFade, _nextEvent, _eventGain;
        float _musicFade;
        int _lastEvent;

        AudioSource _musicSource, _effectsSource;
        MenuSounds _sounds;
        bool _leaving;
        SettingsPanel _settingsPanel;
        int _captureFrame = -1;

        AudioSource CreateMenuSource(bool loop)
        {
            var source = gameObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 0;
            source.loop = loop;
            source.ignoreListenerPause = true;
            return source;
        }

        void StartMenuAudio()
        {
            if (!_musicSource) _musicSource = CreateMenuSource(true);
            if (!_effectsSource) _effectsSource = gameObject.AddComponent<AudioSource>();
            _sounds = new MenuSounds(_root, _effectsSource, selectionSound, pressSound, effectsVolume);
            _sounds.Open();
            StartBackdropAudio();
        }

        void StartBackdropAudio()
        {
            StopAmbience();
            _audioBackdrop = backdrop;
            bool camp = backdrop == Backdrop.Camp;
            if (camp && !campMusic) campMusic = Resources.Load<AudioClip>("Audio/Music/CampHorizon");
            if (!camp && !music) music = Resources.Load<AudioClip>("Audio/Music/LastPlatform");
            _musicSource.Stop();
            _musicSource.clip = camp ? campMusic : music;
            _musicSource.volume = _musicFade = 0;
            if (_musicSource.clip) _musicSource.Play();
            _ambienceFade = 0;
            if (camp)
            {
                StartLoop(ref _wind, "Audio/Environment/Wind/wind_light_loop_b");
                StartLoop(ref _campfire, "Audio/Environment/Emitters/campfire_loop");
                StartLoop(ref _canopy, "Audio/Environment/Foliage/canopy_rustle_loop_b");
                _campfire.panStereo = .1f;
                _canopy.panStereo = -.18f;
                // Let the two equal-length forest loops drift apart.
                _canopy.pitch = .96f;
                return;
            }

            StartLoop(ref _wind, "Audio/Station/Wind");
            if (!_station) _station = CreateMenuSource(false);
            if (_birds == null)
            {
                _birds = LoadVariants("Birds", 3);
                _steam = LoadVariants("Steam", 2);
                _rails = LoadVariants("Rail", 2);
            }

            _lastEvent = -1;
            _nextEvent = Time.unscaledTime + Range(2, 4);
        }

        void StartLoop(ref AudioSource source, string path)
        {
            if (!source) source = CreateMenuSource(true);
            source.volume = 0;
            source.clip = Resources.Load<AudioClip>(path);
            if (source.clip) source.Play();
        }

        void StopAmbience()
        {
            StopSteam();
            if (_station) _station.Stop();
            if (_wind) _wind.Stop();
            if (_campfire) _campfire.Stop();
            if (_canopy) _canopy.Stop();
        }

        static AudioClip[] LoadVariants(string group, int count)
        {
            var clips = new AudioClip[count];
            for (int i = 0; i < count; i++)
                clips[i] = Resources.Load<AudioClip>($"Audio/Station/{group}{i}");
            return clips;
        }

        float Range(float min, float max) => Mathf.Lerp(min, max, (float)_variation.NextDouble());

        void UpdateAmbience()
        {
            _ambienceFade = Mathf.MoveTowards(_ambienceFade, _leaving ? 0 : 1,
                Time.unscaledDeltaTime * (_leaving ? 8f : .625f));
            float level = AudioPreferences.AmbienceGain * _ambienceFade;
            if (_audioBackdrop == Backdrop.Camp)
            {
                _wind.volume = breezeVolume * level;
                _campfire.volume = campfireVolume * level;
                _canopy.volume = canopyVolume * level;
                return;
            }
            _wind.volume = ambienceVolume * level;
            _station.volume = _wind.volume * _eventGain;
            if (_leaving || Time.unscaledTime < _nextEvent || _station.isPlaying) return;

            // Keep the tunnel quiet between sounds and avoid consecutive calls of the same kind.
            int kind = _lastEvent < 0 ? _variation.Next(2) : (_lastEvent + _variation.Next(1, 3)) % 3;
            _lastEvent = kind;
            var clips = kind == 0 ? _birds : kind == 1 ? _steam : _rails;
            float gain = kind == 0 ? .21f : kind == 1 ? .6f : .4f;
            _station.panStereo = kind == 0 ? Range(-.45f, .05f) : Range(.2f, .6f);
            _station.pitch = Range(.93f, 1.06f);
            int variant = _variation.Next(clips.Length);
            if (kind == 1) variant = SelectSteamPort(variant);
            _station.clip = clips[variant];
            _eventGain = gain * Range(.85f, 1.1f);
            _station.volume = _wind.volume * _eventGain;
            if (_station.clip) _station.Play();
            _nextEvent = Time.unscaledTime + Range(5.5f, 10f);
        }

        void Update()
        {
#if UNITY_EDITOR
            if (!Application.IsPlaying(gameObject)) return;
#endif
            if (_settingsPanel != null && _settingsPanel.CaptureInput())
                _captureFrame = Time.frameCount;
            if (!_musicSource) return;
            if (!_backplate || !_frameSprite || backdrop != _appliedBackdrop || NewYearChanged) SyncBackdrop(_root);
            if (_campMaterial && backdrop == Backdrop.Camp)
                _campMaterial.SetFloat("_Clock", Time.unscaledTime);
            if (_audioBackdrop != backdrop) StartBackdropAudio();
            UpdateAmbience();
            SyncSteam();
            _musicFade = Mathf.MoveTowards(_musicFade, _leaving ? 0 : musicVolume,
                Time.unscaledDeltaTime * (_leaving ? 8f : .65f));
            _musicSource.volume = _musicFade * AudioPreferences.MusicGain;
        }

        System.Collections.IEnumerator LeaveMenu(System.Action action)
        {
            if (_leaving) yield break;
            _leaving = true;
            _root.SetEnabled(false);
            // Keep the scene's listener alive for the click, even when timeScale is zero.
            yield return new WaitForSecondsRealtime(.17f);
            action();
        }

        UIDocument _doc;

        VisualElement _root;
        Button _continueBtn;
        Button _newGameBtn;
        Button _quitBtn;

        VisualElement _confirmOverlay;
        Label _confirmMessage;
        Button _confirmYes;
        Button _confirmNo;

        System.Action _pendingConfirmAction;

        VisualElement _buttons, _settings;
        Button _selected;

        void OnEnable()
        {
#if UNITY_EDITOR
            if (!Application.IsPlaying(gameObject))
            {
                // UIDocument builds its root after this early-running component is enabled.
                UnityEditor.EditorApplication.update += TickPreview;
                return;
            }
#endif
            BuildDocument();
            if (_continueBtn == null) return;
            RefreshButtons();
            Select(_continueBtn.enabledSelf ? _continueBtn : _newGameBtn);
            _buttons.schedule.Execute(() => _selected?.Focus());
        }

        void OnDisable()
        {
            RestorePanelClear();
            ReleaseBackdrop();
#if UNITY_EDITOR
            UnityEditor.EditorApplication.update -= TickPreview;
            if (_preview != null)
            {
                _preview.RemoveFromHierarchy();
                _preview = null;
            }
            if (_continueBtn == null) return;
#endif
            if (_settingsPanel != null && _settings.resolvedStyle.display == DisplayStyle.Flex) _settingsPanel.Close();
            _settingsPanel = null;
            StopAllCoroutines();
            StopAmbience();
            if (_musicSource) _musicSource.Stop();
            if (_effectsSource) _effectsSource.Stop();
            _sounds = null;
            _leaving = false;
            _pendingConfirmAction = null;
            _selected = null;
            _continueBtn = null;
            if (_doc != null) _doc.visualTreeAsset = null;
        }

        void Select(Button button)
        {
            if (!button.enabledInHierarchy || _selected == button) return;
            _selected?.RemoveFromClassList("selected");
            _selected = button;
            button.AddToClassList("selected");
        }

        void BindMenu()
        {
            _buttons = _root.Q("buttons");
            _settings = _root.Q("settings");
            _settingsPanel = new SettingsPanel(_settings.Q("settingsContent"), CloseSettings, _sounds.PreviewEffects, _sounds.Bind);
            ConfigureLayout(_root);
            _root.RegisterCallback<NavigationCancelEvent>(e =>
            {
                if (_captureFrame == Time.frameCount || _settingsPanel.IsCapturing)
                {
                    e.StopPropagation();
                    return;
                }
                if (_pendingConfirmAction != null) HideConfirm();
                else if (_settings.resolvedStyle.display == DisplayStyle.Flex) CloseSettings();
                else return;
                e.StopPropagation();
            });

            foreach (var button in _buttons.Query<Button>().ToList())
            {
                button.RegisterCallback<PointerEnterEvent>(_ => Select(button));
                button.RegisterCallback<FocusEvent>(_ => Select(button));
            }
            _root.Q<Button>("settingsBtn").clicked += () =>
            {
                _buttons.SetEnabled(false);
                _settings.style.display = DisplayStyle.Flex;
                _settingsPanel.Open();
            };
        }

        void CloseSettings()
        {
            _settingsPanel.Close();
            _settings.style.display = DisplayStyle.None;
            _buttons.SetEnabled(true);
            _selected?.Focus();
        }

        void ConfigureLayout(VisualElement root)
        {
            var buttons = root.Q("buttons");
            foreach (var button in buttons.Query<Button>().ToList())
                button.Q(className: "banner").generateVisualContent += DrawBanner;
            buttons.RegisterCallback<GeometryChangedEvent>(e =>
            {
                if (Mathf.Approximately(e.newRect.width, e.oldRect.width)) return;
                float scale = Mathf.Min(1, e.newRect.width / 420f);
                foreach (var button in buttons.Query<Button>().ToList())
                {
                    button.style.height = 82 * scale;
                    button.Q<Label>().style.fontSize = 56 * scale;
                }
            });
            root.Q("root").RegisterCallback<GeometryChangedEvent>(_ => SyncBackdrop(root));
            SyncBackdrop(root);
        }

        static void DrawBanner(MeshGenerationContext context)
        {
            var element = context.visualElement;
            float w = element.contentRect.width, h = element.contentRect.height;
            var p = context.painter2D;
            p.fillColor = element.resolvedStyle.color;
            p.BeginPath();
            p.MoveTo(Vector2.zero);
            p.LineTo(new Vector2(w, 0));
            p.LineTo(new Vector2(w - h * .56f, h));
            p.LineTo(new Vector2(0, h));
            p.ClosePath();
            p.Fill();
            p.fillColor = new Color32(22, 31, 31, 255);
            p.BeginPath();
            p.MoveTo(new Vector2(w - h, h * .3f));
            p.LineTo(new Vector2(w - .7f * h, h * .5f));
            p.LineTo(new Vector2(w - h, h * .7f));
            p.ClosePath();
            p.Fill();
        }

        void BuildDocument()
        {
            var tree = Resources.Load<VisualTreeAsset>("UI/MainMenu/MainMenu");
            var panel = Resources.Load<PanelSettings>("UI/MainMenu/MainMenuPanelSettings");

            if (tree == null || panel == null)
            {
                Debug.LogError("[MainMenu] Missing UXML or PanelSettings in Resources/UI/MainMenu/.");
                return;
            }

            UseCameraBackground(panel);
            panel.scaleMode = PanelScaleMode.ScaleWithScreenSize;
            panel.referenceResolution = new Vector2Int(1920, 1080);
            panel.screenMatchMode = PanelScreenMatchMode.MatchWidthOrHeight;
            panel.match = .5f;
            _doc = GetComponent<UIDocument>();
            _doc.panelSettings = panel;
            _doc.visualTreeAsset = tree;

            _root = _doc.rootVisualElement;
            _root.style.flexGrow = 1;

            _continueBtn = _root.Q<Button>("continueBtn");
            _newGameBtn = _root.Q<Button>("newGameBtn");
            _quitBtn = _root.Q<Button>("quitBtn");

            _confirmOverlay = _root.Q<VisualElement>("confirmOverlay");
            _confirmMessage = _root.Q<Label>("confirmMessage");
            _confirmYes = _root.Q<Button>("confirmYes");
            _confirmNo = _root.Q<Button>("confirmNo");

            StartMenuAudio();
            BindMenu();
            _continueBtn.clicked += OnContinueClicked;
            _newGameBtn.clicked += OnNewGameClicked;
            _quitBtn.clicked += OnQuitClicked;
            _root.Q<Button>("arenaBtn").clicked += () =>
                StartCoroutine(LeaveMenu(() => SceneTransition.Load(ArenaSceneName, "FACTORY ARENA").Forget()));
            _confirmYes.clicked += OnConfirmYes;
            _confirmNo.clicked += HideConfirm;

            HideConfirm();
        }

        void RefreshButtons()
        {
            if (_continueBtn == null) return;

            bool hasSave = SaveManager.HasSave();
            _continueBtn.SetEnabled(hasSave);
            _continueBtn.tooltip = hasSave ? "" : "No save found";
        }

        void OnContinueClicked()
        {
            if (!SaveManager.HasSave()) return;
            LoadHideout();
        }

        void OnNewGameClicked()
        {
            if (SaveManager.HasSave())
            {
                ShowConfirm(
                    "Starting a new game will permanently delete your current save. Continue?",
                    () =>
                    {
                        SaveManager.Delete();
                        LoadHideout();
                    });
            }
            else
            {
                LoadHideout();
            }
        }

        void OnQuitClicked()
        {
            ShowConfirm("Quit to desktop?", () => StartCoroutine(LeaveMenu(QuitApplication)));
        }

        void OnConfirmYes()
        {
            var action = _pendingConfirmAction;
            HideConfirm();
            action?.Invoke();
        }

        void ShowConfirm(string message, System.Action onYes)
        {
            _buttons.SetEnabled(false);
            _pendingConfirmAction = onYes;
            if (_confirmMessage != null) _confirmMessage.text = message;
            if (_confirmOverlay != null) _confirmOverlay.style.display = DisplayStyle.Flex;
            _confirmNo.Focus();
        }

        void HideConfirm()
        {
            _pendingConfirmAction = null;
            _confirmOverlay.style.display = DisplayStyle.None;
            _buttons.SetEnabled(true);
            _selected?.Focus();
        }

        void LoadHideout()
        {
            StartCoroutine(LeaveMenu(() => SceneTransition.Load(App.HideoutSceneName, "HIDEOUT").Forget()));
        }

        static void QuitApplication()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }
    }
}
