using UnityEngine;
using UnityEngine.UIElements;

namespace View.UI.Extraction
{
    [DefaultExecutionOrder(-100)]
    [RequireComponent(typeof(UIDocument))]
    public class ExtractionHudWindow : MonoBehaviour
    {
        public enum HudMode { Progress, Interrupted, Complete }

        public static ExtractionHudWindow Instance { get; private set; }

        UIDocument _doc;
        VisualElement _root;
        VisualElement _widget;
        VisualElement _ringCanvas;
        Label _seconds;
        Label _secondsSuffix;
        Label _stateLabel;
        Label _zoneName;
        Label _hint;

        HudMode _mode = HudMode.Progress;
        float _progress01;
        bool _isVisible;

        void Awake()
        {
            Instance = this;
            BuildDocument();
            HideImmediate();
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        void BuildDocument()
        {
            var tree = Resources.Load<VisualTreeAsset>("UI/Extraction/ExtractionHud");
            var styles = Resources.Load<StyleSheet>("UI/Extraction/ExtractionHud");
            var panel = Resources.Load<PanelSettings>("UI/Extraction/ExtractionHudPanelSettings");

            if (tree == null || panel == null)
            {
                Debug.LogError("[ExtractionHud] Missing UXML or PanelSettings in Resources/UI/Extraction/.");
                return;
            }

            _doc = GetComponent<UIDocument>();
            panel.scaleMode = PanelScaleMode.ScaleWithScreenSize;
            panel.referenceResolution = new Vector2Int(1920, 1080);
            panel.screenMatchMode = PanelScreenMatchMode.MatchWidthOrHeight;
            panel.match = 0.5f;
            _doc.panelSettings = panel;
            _doc.visualTreeAsset = tree;

            _root = _doc.rootVisualElement;
            if (styles != null && !_root.styleSheets.Contains(styles))
                _root.styleSheets.Add(styles);

            _root.style.flexGrow = 1;
            _root.pickingMode = PickingMode.Ignore;

            _widget = _root.Q<VisualElement>("widget");
            _ringCanvas = _root.Q<VisualElement>("ringCanvas");
            _seconds = _root.Q<Label>("seconds");
            _secondsSuffix = _root.Q<Label>("secondsSuffix");
            _stateLabel = _root.Q<Label>("stateLabel");
            _zoneName = _root.Q<Label>("zoneName");
            _hint = _root.Q<Label>("hint");

            if (_ringCanvas != null)
                _ringCanvas.generateVisualContent += OnGenerateRing;
        }

        /// <summary>
        /// Show or update the widget. <paramref name="progress01"/> is 0..1 for the
        /// ring fill; <paramref name="zoneName"/> is the label under the state line.
        /// </summary>
        public void Show(HudMode mode, float progress01, float remainingSeconds, string zoneName)
        {
            if (_root == null) return;

            if (!_isVisible || mode != _mode) ApplyMode(mode);
            _mode = mode;
            _progress01 = Mathf.Clamp01(progress01);
            _secondsSuffix.style.display = mode == HudMode.Progress ? DisplayStyle.Flex : DisplayStyle.None;

            switch (mode)
            {
                case HudMode.Progress:
                    _seconds.text = Mathf.CeilToInt(remainingSeconds).ToString();
                    _stateLabel.text = "EXTRACTING";
                    _hint.text = "Stay in the zone to extract.";
                    break;
                case HudMode.Interrupted:
                    _seconds.text = "!";
                    _stateLabel.text = "INTERRUPTED";
                    _hint.text = "Re-enter the zone to restart.";
                    break;
                case HudMode.Complete:
                    _progress01 = 1f;
                    _seconds.text = "";
                    _stateLabel.text = "EXTRACTED";
                    _hint.text = "Returning to hideout…";
                    break;
            }

            _zoneName.text = zoneName ?? "";
            _zoneName.style.display = string.IsNullOrWhiteSpace(zoneName) ? DisplayStyle.None : DisplayStyle.Flex;
            _ringCanvas?.MarkDirtyRepaint();

            _root.style.display = DisplayStyle.Flex;
            _isVisible = true;
        }

        public void Hide() => HideImmediate();

        public bool IsVisible => _isVisible;

        void HideImmediate()
        {
            if (_root != null) _root.style.display = DisplayStyle.None;
            _isVisible = false;
        }

        void ApplyMode(HudMode mode)
        {
            if (_widget == null) return;
            _widget.RemoveFromClassList("is-progress");
            _widget.RemoveFromClassList("is-interrupted");
            _widget.RemoveFromClassList("is-complete");
            _widget.AddToClassList(mode switch
            {
                HudMode.Interrupted => "is-interrupted",
                HudMode.Complete    => "is-complete",
                _                   => "is-progress",
            });
        }

        void OnGenerateRing(MeshGenerationContext ctx)
        {
            var rect = _ringCanvas.contentRect;
            float radius = Mathf.Min(rect.width, rect.height) * 0.5f - 6f;
            if (radius <= 0f) return;

            var painter = ctx.painter2D;
            var center = rect.center;
            var accent = _ringCanvas.resolvedStyle.color;
            painter.lineWidth = 7f;
            painter.lineCap = LineCap.Butt;

            // Keep the dial divisions fixed as the leading edge advances.
            const float step = 15f;
            const float gap = 3f;
            float sweep = _mode == HudMode.Interrupted ? 360f : _progress01 * 360f;
            for (float angle = 0; angle < 360f; angle += step)
            {
                float start = angle - 90f + gap * 0.5f;
                float length = step - gap;
                float filled = Mathf.Clamp(sweep - angle, 0f, length);
                if (filled < length)
                {
                    painter.strokeColor = new Color(accent.r, accent.g, accent.b, 0.18f);
                    painter.BeginPath();
                    painter.Arc(center, radius, start, start + length);
                    painter.Stroke();
                }
                if (filled <= 0f) continue;
                painter.strokeColor = accent;
                painter.BeginPath();
                painter.Arc(center, radius, start, start + filled);
                painter.Stroke();
            }

            if (_mode != HudMode.Complete) return;
            painter.lineCap = LineCap.Round;
            painter.BeginPath();
            painter.MoveTo(center + new Vector2(-19f, 0f));
            painter.LineTo(center + new Vector2(-6f, 13f));
            painter.LineTo(center + new Vector2(20f, -14f));
            painter.Stroke();
        }
    }
}
