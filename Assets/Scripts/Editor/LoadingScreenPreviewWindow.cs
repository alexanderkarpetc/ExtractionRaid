using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;
using View.UI;

namespace Editor
{
    public sealed class LoadingScreenPreviewWindow : EditorWindow
    {
        static readonly string[] Destinations = { "HIDEOUT", "RAID", "FACTORY ARENA", "MAIN MENU" };
        static readonly string[] Formats = { "16:9", "21:9", "4:3" };
        static readonly float[] Ratios = { 16f / 9, 21f / 9, 4f / 3 };
        [SerializeField] LoadingScreenSettings.Layout _draft;
        [SerializeField] bool _playing = true;
        [SerializeField] int _destination, _format, _progress = 55;
        [SerializeField] float _time;
        VisualElement _stage, _screen;
        LoadingScreenArtwork _art;
        double _last;

        [MenuItem("Raid/UI/Loading Screen Preview")]
        public static void Open()
        {
            var window = GetWindow<LoadingScreenPreviewWindow>("Loading Screen");
            window.minSize = new Vector2(720, 420);
            window.Show();
        }

        void CreateGUI()
        {
            _draft ??= JsonUtility.FromJson<LoadingScreenSettings.Layout>(JsonUtility.ToJson(LoadingScreenSettings.Load()));
            rootVisualElement.Clear();
            rootVisualElement.Add(new IMGUIContainer(Controls));
            _stage = new VisualElement();
            _stage.style.flexGrow = 1;
            _stage.style.overflow = Overflow.Hidden;
            _stage.style.backgroundColor = new Color(.05f, .06f, .06f);
            rootVisualElement.Add(_stage);
            _screen = new VisualElement();
            _screen.style.position = Position.Absolute;
            rootVisualElement.styleSheets.Add(Resources.Load<StyleSheet>("UI/Theme/_tokens"));
            _stage.Add(_screen);
            _art = new LoadingScreenArtwork(_screen, Destinations[_destination], _draft);
            _stage.RegisterCallback<GeometryChangedEvent>(_ => Fit());
            _screen.RegisterCallback<GeometryChangedEvent>(_ => Draw());
            _last = EditorApplication.timeSinceStartup;
            _stage.schedule.Execute(Tick).Every(16);
        }

        void Fit()
        {
            var size = _stage.contentRect.size;
            float ratio = Ratios[_format];
            float width = Mathf.Sqrt(1920 * 1080 * ratio);
            float height = width / ratio;
            float scale = Mathf.Min(size.x / width, size.y / height);
            _screen.style.width = width;
            _screen.style.height = height;
            _screen.style.left = (size.x - width) / 2;
            _screen.style.top = (size.y - height) / 2;
            _screen.style.scale = new Scale(new Vector3(scale, scale, 1));
        }

        void Tick()
        {
            double now = EditorApplication.timeSinceStartup;
            if (_playing)
            {
                _time += Mathf.Min(.05f, (float)(now - _last));
                Draw();
            }
            _last = now;
        }

        void Draw() => _art.Draw(_time, _progress / 100f, Destinations[_destination]);

        void Controls()
        {
            using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
            {
                if (GUILayout.Button(_playing ? "Pause" : "Play", EditorStyles.toolbarButton, GUILayout.Width(60)))
                    _playing = !_playing;
                if (GUILayout.Button("Frame +", EditorStyles.toolbarButton))
                {
                    _playing = false;
                    _time += 1f / (24 * _draft.Speed);
                }
                _destination = EditorGUILayout.Popup(_destination, Destinations, EditorStyles.toolbarPopup, GUILayout.Width(130));
                int format = EditorGUILayout.Popup(_format, Formats, EditorStyles.toolbarPopup, GUILayout.Width(70));
                if (format != _format) { _format = format; Fit(); }
                GUILayout.Space(10);
                GUILayout.Label("Progress %", GUILayout.Width(75));
                _progress = EditorGUILayout.IntSlider(_progress, 0, 100);
            }
            using (new EditorGUILayout.HorizontalScope())
            {
                Slider("Valley", ref _draft.Drift, 0f, .05f);
                Slider("Rail", ref _draft.RailSpeed, 0f, 1f);
                float speed = _draft.Speed;
                Slider("Speed", ref _draft.Speed, .1f, 2f);
                if (speed != _draft.Speed) _time *= speed / _draft.Speed;
                if (GUILayout.Button("Revert", GUILayout.Width(95)))
                {
                    JsonUtility.FromJsonOverwrite(JsonUtility.ToJson(LoadingScreenSettings.Load()), _draft);
                    Draw();
                }
                if (GUILayout.Button("Save to game", GUILayout.Width(95))) SaveLayout();
            }
            if (!GUI.changed) return;
            Draw();
        }

        static void Slider(string title, ref float value, float min, float max)
        {
            GUILayout.Label(title, GUILayout.Width(45));
            value = EditorGUILayout.Slider(value, min, max);
        }

        void SaveLayout()
        {
            var asset = Resources.Load<LoadingScreenSettings>(LoadingScreenSettings.Path);
            if (!asset)
            {
                asset = CreateInstance<LoadingScreenSettings>();
                AssetDatabase.CreateAsset(asset, "Assets/Resources/" + LoadingScreenSettings.Path + ".asset");
            }
            Undo.RecordObject(asset, "Change loading screen");
            asset.Values = JsonUtility.FromJson<LoadingScreenSettings.Layout>(JsonUtility.ToJson(_draft));
            EditorUtility.SetDirty(asset);
            AssetDatabase.SaveAssetIfDirty(asset);
            ShowNotification(new GUIContent("Loading screen saved"));
        }
    }
}
