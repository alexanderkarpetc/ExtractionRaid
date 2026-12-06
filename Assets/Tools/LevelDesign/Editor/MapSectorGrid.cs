using System;
using System.Globalization;
using System.Text;
using UnityEngine;

namespace LevelDesign.Editor
{
    public sealed class MapSectorGrid
    {
        public readonly Rect Area;
        public readonly float Size;
        public readonly int Columns, Rows;
        public int Count => Columns * Rows;

        public MapSectorGrid(Rect area, float size)
        {
            Area = area;
            Size = size;
            double cols = Math.Ceiling((double)area.width / size);
            double rows = Math.Ceiling((double)area.height / size);
            if (!(size > 0 && cols >= 1 && rows >= 1 && cols * rows <= 4096))
                throw new ArgumentException("Choose positive bounds and a sector size giving at most 4096 sectors.");
            Columns = (int)cols;
            Rows = (int)rows;
        }

        public string Id(int index)
        {
            int col = index % Columns + 1;
            string letters = "";
            while (col > 0)
            {
                col--;
                letters = (char)('A' + col % 26) + letters;
                col /= 26;
            }
            return letters + (index / Columns + 1).ToString(CultureInfo.InvariantCulture);
        }

        public Rect Bounds(int index)
        {
            if ((uint)index >= Count) throw new ArgumentOutOfRangeException(nameof(index));
            int col = index % Columns, row = index / Columns;
            return Rect.MinMaxRect(Area.xMin + col * Size, Mathf.Max(Area.yMin, Area.yMax - (row + 1) * Size),
                Mathf.Min(Area.xMax, Area.xMin + (col + 1) * Size), Area.yMax - row * Size);
        }

        public Rect SubsectorBounds(int index, int part)
        {
            if (part < 1 || part > 4) throw new ArgumentOutOfRangeException(nameof(part));
            var parent = Bounds(index);
            float width = parent.width * 0.5f, height = parent.height * 0.5f;
            int column = (part - 1) % 2, row = (part - 1) / 2;
            return new Rect(parent.xMin + column * width, parent.yMax - (row + 1) * height, width, height);
        }

        public string SubsectorId(int index, int part)
        {
            SubsectorBounds(index, part);
            return Id(index) + "-" + part.ToString(CultureInfo.InvariantCulture);
        }

        // Screen and SVG coordinates grow down from the north-west corner.
        public Rect DisplayRect(int index, Rect display)
        {
            var cell = Bounds(index);
            return new Rect(display.x + (cell.xMin - Area.xMin) / Area.width * display.width,
                display.y + (Area.yMax - cell.yMax) / Area.height * display.height,
                cell.width / Area.width * display.width, cell.height / Area.height * display.height);
        }

        public string OverviewSvg(int width, int height)
        {
            var svg = new StringBuilder();
            svg.AppendLine($"<svg xmlns='http://www.w3.org/2000/svg' xmlns:xlink='http://www.w3.org/1999/xlink' viewBox='0 0 {width} {height}'>");
            svg.AppendLine($"<image width='{width}' height='{height}' xlink:href='map.png'/>");
            var display = new Rect(0, 0, width, height);
            for (int i = 0; i < Count; i++)
            {
                var r = DisplayRect(i, display);
                float font = Mathf.Min(48, r.height * 0.34f, r.width / (Id(i).Length + 1));
                svg.AppendLine(FormattableString.Invariant($"<rect x='{r.x}' y='{r.y}' width='{r.width}' height='{r.height}' fill='none' stroke='white' stroke-width='2'/>"));
                svg.AppendLine(FormattableString.Invariant($"<text x='{r.x + font * 0.2f}' y='{r.y + font}' font-family='sans-serif' font-size='{font}' fill='white' stroke='black' stroke-width='{font / 12}' paint-order='stroke'>{Id(i)}</text>"));
            }
            return svg.Append("</svg>").ToString();
        }
    }
}
