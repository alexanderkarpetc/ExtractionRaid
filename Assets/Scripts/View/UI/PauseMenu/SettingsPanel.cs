using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;
using View.Audio;

namespace View.UI.PauseMenu
{
    internal sealed partial class SettingsPanel
    {
        readonly VisualElement _root;
        readonly System.Action<Button> _bindSound;
        GraphicsPreferences _graphics;
        static readonly int[] FrameRates = { 30, 60, 75, 90, 120, 144, 165, 240, -1 };
        SliderInt _master, _music, _effects, _ambience;

        public SettingsPanel(VisualElement root, System.Action back, System.Action previewEffects,
            System.Action<Button> bindSound = null)
        {
            _root = root;
            _bindSound = bindSound;
            _root.Q<Button>("backBtn").clicked += back;
            BuildControls();
            _root.Q<Button>("audioTab").clicked += () => SelectPage("audio");
            _root.Q<Button>("graphicsTab").clicked += () => SelectPage("graphics");
            _root.Q<Button>("applyBtn").clicked += () =>
            {
                _graphics.SaveAndApply();
                _root.Q<Button>("applyBtn").SetEnabled(false);
            };
            _master = _root.Q<SliderInt>("master");
            _music = _root.Q<SliderInt>("music");
            _effects = _root.Q<SliderInt>("effects");
            _ambience = _root.Q<SliderInt>("ambience");
            _master.RegisterValueChangedCallback(e =>
            {
                AudioPreferences.SetMaster(e.newValue);
                RefreshPercentages();
            });
            _music.RegisterValueChangedCallback(e =>
            {
                AudioPreferences.SetMusic(e.newValue);
                RefreshPercentages();
            });
            _effects.RegisterValueChangedCallback(e =>
            {
                AudioPreferences.SetEffects(e.newValue);
                RefreshPercentages();
                previewEffects();
            });
            _ambience.RegisterValueChangedCallback(e =>
            {
                AudioPreferences.SetAmbience(e.newValue);
                RefreshPercentages();
            });
        }

        public void Open()
        {
            BuildGraphics();
            SelectPage("audio");
            _master.SetValueWithoutNotify(AudioPreferences.Master);
            _music.SetValueWithoutNotify(AudioPreferences.Music);
            _effects.SetValueWithoutNotify(AudioPreferences.Effects);
            _ambience.SetValueWithoutNotify(AudioPreferences.Ambience);
            RefreshPercentages();
            _master.Focus();
        }

        public void Close()
        {
            CancelCapture();
            PlayerPrefs.Save();
        }

        public bool IsCapturing => _capturing != null;

        public bool CaptureInput()
        {
            if (_capturing == null) return false;
            CaptureBinding(Keyboard.current);
            return true;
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
            AddOption("Performance stats", (int)_graphics.Performance, 3,
                i => ((GraphicsPreferences.StatsMode)i).ToString(),
                i => _graphics.Performance = (GraphicsPreferences.StatsMode)i);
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
            _bindSound?.Invoke(previous);
            _bindSound?.Invoke(next);
            row.Add(previous);
            row.Add(value);
            row.Add(next);
            _root.Q("graphics").Add(row);
        }

        void RefreshPercentages()
        {
            _root.Q<Label>("masterPercent").text = $"{AudioPreferences.Master}%";
            _root.Q<Label>("musicPercent").text = $"{AudioPreferences.Music}%";
            _root.Q<Label>("effectsPercent").text = $"{AudioPreferences.Effects}%";
            _root.Q<Label>("ambiencePercent").text = $"{AudioPreferences.Ambience}%";
        }
    }
}
