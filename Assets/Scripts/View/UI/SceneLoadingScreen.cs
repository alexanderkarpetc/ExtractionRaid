using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UIElements;

namespace View.UI
{
    public sealed class SceneLoadingScreen : MonoBehaviour
    {
        PanelSettings _panel;
        VisualElement _root;
        LoadingScreenArtwork _art;
        float _shown, _fade;

        public float Progress { get; set; }
        public float Elapsed { get; private set; }

        public void Show(string destination)
        {
            _panel = Instantiate(Resources.Load<PanelSettings>("UI/MainMenu/MainMenuPanelSettings"));
            _panel.scaleMode = PanelScaleMode.ScaleWithScreenSize;
            _panel.referenceResolution = new Vector2Int(1920, 1080);
            _panel.screenMatchMode = PanelScreenMatchMode.MatchWidthOrHeight;
            _panel.match = .5f;
            _panel.sortingOrder = 30000;
            var document = gameObject.AddComponent<UIDocument>();
            document.panelSettings = _panel;
            _root = document.rootVisualElement;
            _root.style.flexGrow = 1;
            _art = new LoadingScreenArtwork(_root, destination, LoadingScreenSettings.Load());
            UiPanelHitTest.Invalidate();
        }

        void Update()
        {
            float dt = Mathf.Min(Time.unscaledDeltaTime, .05f);
            Elapsed += dt;
            _shown = Mathf.MoveTowards(_shown, Progress, dt * (Progress >= 1 ? 4f : .85f));
            _art.Draw(Elapsed, _shown);
        }

        public bool FadeOut()
        {
            if (_shown < 1f) return false;
            _fade += Mathf.Min(Time.unscaledDeltaTime, .05f) * 4;
            _root.style.opacity = Mathf.Clamp01(1 - _fade);
            return _fade >= 1;
        }

        void OnDestroy()
        {
            UiPanelHitTest.Invalidate();
            _art?.Release();
            if (_panel) Destroy(_panel);
        }
    }

    // Shared by the runtime document and the editor preview.
    public sealed class LoadingScreenArtwork
    {
        readonly VisualElement _root, _fill;
        const float RailTop = .744f;
        readonly Image _sky, _atom;
        // The preview and game can share the same Resources textures.
        static int _users;
        bool _acquired;
        Texture2D _landscape, _clouds, _sunset, _pines, _rail;
        Material _motion;
        RenderTexture _frame;
        float _topCrop;
        readonly Label _percent, _destination;
        readonly LoadingScreenSettings.Layout _settings;
        int _lastPercent = -1;

        public LoadingScreenArtwork(VisualElement root, string destination, LoadingScreenSettings.Layout settings)
        {
            _root = root;
            _settings = settings;
            _root.styleSheets.Add(Resources.Load<StyleSheet>("UI/Loading/Loading"));
            _root.AddToClassList("journey");

            _sky = AddImage(null);
            _root.RegisterCallback<DetachFromPanelEvent>(_ => Release());
            _atom = AddImage(Resources.Load<Texture2D>("UI/Atomic/atom"));
            _atom.AddToClassList("atom");
            _destination = new Label(destination) { name = "destination" };
            _root.Add(_destination);
            _root.Add(new Label("LOADING") { name = "loading" });
            _percent = new Label { name = "percent" };
            _root.Add(_percent);
            var track = new VisualElement { name = "track" };
            _fill = new VisualElement { name = "progress" };
            track.Add(_fill);
            _root.Add(track);
            _root.RegisterCallback<GeometryChangedEvent>(Resize);
        }

        Image AddImage(Texture2D texture)
        {
            var image = new Image { image = texture, scaleMode = ScaleMode.StretchToFill };
            image.style.position = Position.Absolute;
            _root.Add(image);
            return image;
        }

        void Resize(GeometryChangedEvent evt)
        {
            // Keep the rail at the same height when cropping for wide or narrow panels.
            var size = evt.newRect.size;
            float width = Mathf.Max(size.x, size.y * 16f / 9);
            float height = width * 9f / 16;
            _topCrop = Mathf.Clamp((height - size.y) * RailTop / Mathf.Max(height, 1), 0, .19f);
            _sky.style.width = width;
            _sky.style.left = (size.x - width) * .5f;
            _sky.style.height = height;
            _sky.style.top = (size.y - height) * RailTop;
        }

        internal void Release()
        {
            if (!_acquired) return;
            _acquired = false;
            _sky.image = null;
            CoreUtils.Destroy(_frame);
            CoreUtils.Destroy(_motion);
            _frame = null;
            _motion = null;
            if (--_users == 0)
            {
                if (_landscape) Resources.UnloadAsset(_landscape);
                if (_clouds) Resources.UnloadAsset(_clouds);
                if (_sunset) Resources.UnloadAsset(_sunset);
                if (_pines) Resources.UnloadAsset(_pines);
                if (_rail) Resources.UnloadAsset(_rail);
            }
            _landscape = _clouds = _sunset = _pines = _rail = null;
        }

        public void Draw(float time, float progress, string destination = null)
        {
            if (destination != null) _destination.text = destination;
            int percent = Mathf.FloorToInt(progress * 100);
            if (_lastPercent != percent)
            {
                _lastPercent = percent;
                _percent.text = percent + "%";
                _fill.style.width = Length.Percent(progress * 100);
            }
            if (_root.panel != null) Animate(time);
        }

        void Animate(float time)
        {
            time *= _settings.Speed;
            _atom.style.rotate = new Rotate(Angle.Degrees(time * 85f));
            if (!_acquired)
            {
                _acquired = true;
                _users++;
                _landscape = Resources.Load<Texture2D>("UI/Loading/Valley");
                _clouds = Resources.Load<Texture2D>("UI/Loading/Clouds");
                _sunset = Resources.Load<Texture2D>("UI/Loading/Sunset");
                _pines = Resources.Load<Texture2D>("UI/Loading/Pines");
                _rail = Resources.Load<Texture2D>("UI/Loading/Rail");
                _sky.image = _landscape;
            }
            if (!_frame)
            {
                var shader = Resources.Load<Shader>("UI/Loading/ValleyMotion");
                if (!shader || !shader.isSupported) return;
                _motion = CoreUtils.CreateEngineMaterial(shader);
                _motion.SetTexture("_Clouds", _clouds);
                _motion.SetTexture("_Sunset", _sunset);
                _motion.SetTexture("_Pines", _pines);
                _motion.SetTexture("_Rail", _rail);
                // Match the visible 16:9 artwork to the display up to UHD.
                int width = Application.isPlaying
                    ? Mathf.Clamp(Mathf.Max(Screen.width, Mathf.CeilToInt(Screen.height * 16f / 9)), 1280, 3840)
                    : 3840;
                _motion.SetFloat("_Lod", Mathf.Log((float)_landscape.width / width, 2));
                _frame = new RenderTexture(width, Mathf.RoundToInt(width * 9f / 16), 0)
                {
                    hideFlags = HideFlags.HideAndDontSave,
                    wrapMode = TextureWrapMode.Clamp
                };
                _sky.image = _frame;
            }
            _motion.SetFloat("_TopCrop", _topCrop);
            _motion.SetVector("_Travel", new Vector4(time, time * _settings.Drift,
                time * _settings.RailSpeed, RailTop));
            var previous = RenderTexture.active;
            try { Graphics.Blit(_landscape, _frame, _motion); }
            finally { RenderTexture.active = previous; }
        }
    }
}
