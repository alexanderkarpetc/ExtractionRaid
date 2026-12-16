using UnityEngine;
using UnityEngine.UIElements;

namespace View
{
    // Draw over the cached cabinet texture without rendering the 3D scene on every pulse.
    sealed class SlotPayline : VisualElement
    {
        int _winners;
        float _time;

        public SlotPayline()
        {
            name = "slot-payline";
            pickingMode = PickingMode.Ignore;
            this.StretchToParentSize();
            generateVisualContent += Draw;
        }

        public void Show(int winners)
        {
            _winners = winners;
            _time = 0;
            MarkDirtyRepaint();
        }

        public void Tick(float dt)
        {
            if (_winners == 0) return;
            _time += dt;
            MarkDirtyRepaint();
        }

        void Draw(MeshGenerationContext context)
        {
            // Coordinates in the preview camera's 1440px square, before stage scaling.
            float scale = contentRect.width / 1440f;
            if (!(scale > 0)) return;
            var pen = context.painter2D;
            const float y = 750;
            Arrow(pen, new Vector2(443, y) * scale, scale);
            Arrow(pen, new Vector2(970, y) * scale, -scale);
            float pulse = .5f + .5f * Mathf.Cos(_time * 8);
            for (int i = 0; i < 3; i++)
            {
                if ((_winners & (1 << i)) == 0) continue;
                Vector2 center = new Vector2(521 + i * 185, y) * scale;
                Vector2 half = new Vector2(67, 51) * scale;
                pen.BeginPath();
                pen.MoveTo(center - half);
                pen.LineTo(center + new Vector2(half.x, -half.y));
                pen.LineTo(center + half);
                pen.LineTo(center + new Vector2(-half.x, half.y));
                pen.ClosePath();
                pen.fillColor = new Color(1, .76f, .12f, .06f + pulse * .15f);
                pen.Fill();
                pen.lineJoin = LineJoin.Miter;
                for (int layer = 3; layer > 0; layer--)
                {
                    pen.lineWidth = scale * (layer * layer * 2 + 1);
                    pen.strokeColor = new Color(1, .65f, .04f, (.5f + pulse * .5f) / (layer * layer));
                    pen.Stroke();
                }
                pen.lineWidth = scale * 2;
                pen.strokeColor = new Color(1, .98f, .67f, .65f + pulse * .35f);
                pen.Stroke();
            }
        }

        static void Arrow(Painter2D pen, Vector2 tip, float scale)
        {
            pen.BeginPath();
            pen.MoveTo(tip);
            pen.LineTo(tip + new Vector2(-36, -23) * scale);
            pen.LineTo(tip + new Vector2(-36, 23) * scale);
            pen.ClosePath();
            pen.lineJoin = LineJoin.Round;
            pen.lineWidth = 9 * Mathf.Abs(scale);
            pen.strokeColor = new Color(.22f, .09f, .025f);
            pen.Stroke();
            pen.fillColor = new Color(.85f, .12f, .045f);
            pen.Fill();
            pen.lineWidth = 5 * Mathf.Abs(scale);
            pen.strokeColor = new Color(1, .81f, .33f);
            pen.Stroke();
        }
    }
}
