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
        int _materialHash;
        float _speed;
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
            _art = new LoadingScreenArtwork(_screen, Destinations[_destination]);
            _speed = Speed;
            _materialHash = MaterialHash;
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

        float Speed => _art.Source ? _art.Source.GetFloat("_Speed") : 1;
        int MaterialHash => _art.Source ? _art.Source.ComputeCRC() : 0;

        void Tick()
        {
            double now = EditorApplication.timeSinceStartup;
            // Also detect undo, edits from a second Inspector and paused changes.
            int hash = MaterialHash;
            bool changed = hash != _materialHash;
            if (changed)
            {
                _materialHash = hash;
                float speed = Speed;
                if (_speed > 0 && speed > 0) _time *= _speed / speed;
                _speed = speed;
                _art.RefreshMaterial();
                Repaint();
            }
            if (_playing) _time += Mathf.Min(.05f, (float)(now - _last));
            if (_playing || changed) Draw();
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
                    _time += 1f / (24 * Mathf.Max(.01f, Speed));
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
                var material = _art.Source;
                if (!material)
                {
                    GUILayout.Label("Missing ValleyMotion material");
                    return;
                }
                if (GUILayout.Button("Material", GUILayout.Width(85)))
                {
                    Selection.activeObject = material;
                    EditorGUIUtility.PingObject(material);
                }
                Slider(material, "Valley", "_Drift", -.1f, .1f);
                Slider(material, "Pines", "_PineDrift", -.4f, .4f);
                Slider(material, "Rail", "_RailSpeed", -2f, 2f);
                Slider(material, "Speed", "_Speed", 0f, 3f);
                if (GUILayout.Button("Save material", GUILayout.Width(110)))
                {
                    AssetDatabase.SaveAssetIfDirty(material);
                    ShowNotification(new GUIContent("Material saved"));
                }
            }
            if (GUI.changed) Draw();
        }

        static void Slider(Material material, string title, string property, float min, float max)
        {
            GUILayout.Label(title, GUILayout.Width(45));
            EditorGUI.BeginChangeCheck();
            float value = EditorGUILayout.Slider(material.GetFloat(property), min, max);
            if (!EditorGUI.EndChangeCheck()) return;
            Undo.RecordObject(material, "Change loading screen " + title);
            material.SetFloat(property, value);
            EditorUtility.SetDirty(material);
        }
    }
}
