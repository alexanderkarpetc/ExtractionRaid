using UnityEngine;
using UnityEngine.UIElements;

namespace View.UI.Compare
{
    /// <summary>
    /// Header strip saying where an item sits. Equipped items get a green strip with a checkmark,
    /// everything else a neutral one. Shared by the item tooltip and the weapon compare panel.
    /// </summary>
    public sealed class ItemSourceBanner : VisualElement
    {
        readonly VisualElement _check;
        readonly Label _label;

        public ItemSourceBanner()
        {
            var sheet = Resources.Load<StyleSheet>("UI/Compare/ItemSourceBanner");
            if (sheet != null) styleSheets.Add(sheet);

            AddToClassList("src-banner");
            pickingMode = PickingMode.Ignore;

            // Drawn rather than typed: the UI fonts are not guaranteed to contain a checkmark glyph.
            _check = new VisualElement { pickingMode = PickingMode.Ignore };
            _check.AddToClassList("src-banner-check");
            _check.generateVisualContent += DrawCheck;
            Add(_check);

            _label = new Label { pickingMode = PickingMode.Ignore };
            _label.AddToClassList("src-banner-label");
            Add(_label);
        }

        public void Set(string text, bool equipped)
        {
            _label.text = text;
            _check.style.display = equipped ? DisplayStyle.Flex : DisplayStyle.None;
            EnableInClassList("src-banner--equipped", equipped);
        }

        static void DrawCheck(MeshGenerationContext ctx)
        {
            var r = ctx.visualElement.contentRect;
            if (r.width <= 0f || r.height <= 0f) return;

            var p = ctx.painter2D;
            p.strokeColor = ctx.visualElement.resolvedStyle.color;
            p.lineWidth = 3f;
            p.lineCap = LineCap.Round;
            p.lineJoin = LineJoin.Round;
            p.BeginPath();
            p.MoveTo(new Vector2(r.width * 0.12f, r.height * 0.55f));
            p.LineTo(new Vector2(r.width * 0.40f, r.height * 0.82f));
            p.LineTo(new Vector2(r.width * 0.88f, r.height * 0.22f));
            p.Stroke();
        }
    }
}
