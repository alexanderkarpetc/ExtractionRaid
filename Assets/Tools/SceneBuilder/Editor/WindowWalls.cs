using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using static SceneBuilder.Editor.SceneKit;

namespace SceneBuilder.Editor
{
    // Walls of an above-ground building on the SceneKit grid. Each side takes the look of its own room and every
    // edge between a room and the outdoors gets a window unless it is listed as a door, opening or blank.
    internal sealed class WindowWalls
    {
        internal struct Window
        {
            public float Width, Sill, Top;
            public bool Radiator;

            public Window(float width, float sill, float top, bool radiator)
            {
                Width = width;
                Sill = sill;
                Top = top;
                Radiator = radiator;
            }
        }

        // Walls reach almost to the far face of the crossing wall, so their ends never show through it.
        const float Half = 0.14f, End = Half - 0.008f, DoorHeight = 2.15f;

        // Edge ids are "row,col,side", as in SceneKit. Hatches are unglazed openings above a counter.
        internal HashSet<string> Doors, WideDoors, Openings, Hatches, Blank;
        internal Func<char, bool> IsOutdoor, IsHallway;
        internal Func<char, Material> Look;
        internal Func<char, Window> WindowOf;
        internal Material Trim, Cap, Plinth, Leaf, Glass, Board, Curb;

        readonly MeshSketch walls = new MeshSketch(), details = new MeshSketch(), panes = new MeshSketch(), radiators = new MeshSketch(),
            leaves = new MeshSketch();

        // State of the edge being built: Front is the side its normal points to.
        Vector3 origin, along, normal;
        float start;

        internal void Build()
        {
            int rows = Mathf.RoundToInt(Depth / Cell), cols = Mathf.RoundToInt(Width / Cell);
            for (int r = -1; r < rows; r++)
            for (int c = -1; c < cols; c++)
            {
                if (c >= 0) Edge(r, c, true, r < 0 || r == rows - 1);
                if (r >= 0) Edge(r, c, false, c < 0 || c == cols - 1);
            }
            Group("Walls");
            walls.ToObject("Walls", true);
            details.ToObject("Window Frames");
            radiators.ToObject("Radiators");
            leaves.ToObject("Doors");
            var glazing = panes.ToObject("Glass");
            if (glazing) glazing.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
        }

        void Edge(int r, int c, bool south, bool border)
        {
            char a = Room(r, c), b = south ? Room(r + 1, c) : Room(r, c + 1);
            if (a == b) return;
            origin = south ? new Vector3(c * Cell, 0, Depth - (r + 1) * Cell) : new Vector3((c + 1) * Cell, 0, Depth - (r + 1) * Cell);
            along = south ? Vector3.right : Vector3.forward;
            normal = south ? Vector3.forward : Vector3.right;
            start = south ? origin.x : origin.z;

            if (IsOutdoor(a) && IsOutdoor(b))
            {
                if (!border && (a == '.' || b == '.')) Block(details, 0f, Cell, 0f, 0.1f, -0.09f, 0.09f, Curb);
                return;
            }
            string id = $"{r},{c},{(south ? 'S' : 'E')}";
            if (Openings.Contains(id)) return;

            char front = south ? a : b, back = south ? b : a;
            Material frontLook = Look(front), backLook = Look(back);
            // +1 when the front side is outdoors, -1 when the back side is, 0 for partitions.
            int outside = IsOutdoor(front) ? 1 : IsOutdoor(back) ? -1 : 0;
            bool wide = WideDoors.Contains(id);

            if (wide || Doors.Contains(id)) Door(wide ? 1.9f : 1.2f, frontLook, backLook, IsHallway(front) || outside > 0 ? -1 : 1);
            else if (Hatches.Contains(id)) Hole(0.35f, Cell - 0.35f, 0.95f, 2.05f, frontLook, backLook);
            else if (outside != 0 && !Blank.Contains(id)) Glazed(WindowOf(outside > 0 ? back : front), outside, frontLook, backLook);
            else Slab(-End, Cell + End, 0f, WallHeight, frontLook, backLook);

            if (outside == 0) return;
            // Cornice and plinth on the facade.
            Block(details, -Half, Cell + Half, WallHeight, WallHeight + 0.09f, outside > 0 ? -Half : -Half - 0.1f, outside > 0 ? Half + 0.1f : Half, Cap);
            if (!wide && !Doors.Contains(id))
                Block(details, -Half, Cell + Half, 0f, 0.28f, outside > 0 ? Half - 0.02f : -Half - 0.06f, outside > 0 ? Half + 0.06f : -Half + 0.02f, Plinth);
        }

        void Hole(float u0, float u1, float bottom, float top, Material front, Material back)
        {
            Slab(-End, u0, 0f, WallHeight, front, back);
            Slab(u1, Cell + End, 0f, WallHeight, front, back);
            if (bottom > 0f) Slab(u0, u1, 0f, bottom, front, back);
            Slab(u0, u1, top, WallHeight, front, back);
        }

        void Door(float width, Material front, Material back, int swing)
        {
            float u0 = (Cell - width) / 2f, u1 = u0 + width;
            Hole(u0, u1, 0f, DoorHeight, front, back);
            Block(details, u0 - 0.09f, u0 + 0.02f, 0f, DoorHeight + 0.09f, -Half - 0.04f, Half + 0.04f, Trim);
            Block(details, u1 - 0.02f, u1 + 0.09f, 0f, DoorHeight + 0.09f, -Half - 0.04f, Half + 0.04f, Trim);
            Block(details, u0, u1, DoorHeight - 0.02f, DoorHeight + 0.09f, -Half - 0.04f, Half + 0.04f, Trim);

            bool isDouble = width > 1.5f;
            if (random.NextDouble() < 0.85) OpenLeaf(u0, 1, isDouble ? width / 2f : width, swing);
            if (isDouble) OpenLeaf(u1, -1, width / 2f, swing);
        }

        // Folded back almost against the wall, so it never narrows the passage.
        void OpenLeaf(float hinge, int closedDirection, float width, int swing)
        {
            float angle = (138f + 26f * (float)random.NextDouble()) * Mathf.Deg2Rad;
            var direction = along * (closedDirection * Mathf.Cos(angle)) + normal * (swing * Mathf.Sin(angle));
            var center = At(hinge, DoorHeight / 2f, swing * (Half + 0.05f)) + direction * (width / 2f);
            var rotation = Quaternion.LookRotation(direction, Vector3.up);
            leaves.Box(center, new Vector3(0.05f, DoorHeight - 0.06f, width - 0.04f), Leaf, rotation);
            leaves.Box(center + direction * (width * 0.4f), new Vector3(0.14f, 0.05f, 0.12f), Curb, rotation);
        }

        void Glazed(Window window, int outside, Material front, Material back)
        {
            float u0 = (Cell - window.Width) / 2f, u1 = u0 + window.Width, middle = (window.Sill + window.Top) / 2f;
            Hole(u0, u1, window.Sill, window.Top, front, back);

            Block(details, u0, u0 + 0.08f, window.Sill, window.Top, -0.05f, 0.05f, Trim);
            Block(details, u1 - 0.08f, u1, window.Sill, window.Top, -0.05f, 0.05f, Trim);
            Block(details, u0, u1, window.Sill, window.Sill + 0.08f, -0.05f, 0.05f, Trim);
            Block(details, u0, u1, window.Top - 0.08f, window.Top, -0.05f, 0.05f, Trim);
            int bars = Mathf.Max(1, Mathf.RoundToInt(window.Width / 0.8f));
            for (int i = 1; i < bars; i++)
            {
                float u = Mathf.Lerp(u0, u1, i / (float)bars);
                Block(details, u - 0.03f, u + 0.03f, window.Sill, window.Top, -0.04f, 0.04f, Trim);
            }
            if (window.Top - window.Sill > 1f)
            {
                float y = Mathf.Lerp(window.Sill, window.Top, 0.7f);
                Block(details, u0, u1, y - 0.03f, y + 0.03f, -0.04f, 0.04f, Trim);
            }
            // Inner sill.
            Block(details, u0 - 0.06f, u1 + 0.06f, window.Sill - 0.05f, window.Sill, outside > 0 ? -Half - 0.16f : Half - 0.02f,
                outside > 0 ? -Half + 0.02f : Half + 0.16f, Trim);

            double roll = random.NextDouble();
            if (roll > 0.16) Block(panes, u0, u1, window.Sill, window.Top, -0.01f, 0.01f, Glass);
            if (roll > 0.1 && roll < 0.22)
                for (int i = 0; i < 3; i++)
                    details.Box(At((u0 + u1) / 2f, middle + (i - 1) * 0.42f, outside * (Half + 0.03f)),
                        new Vector3(along.x > 0 ? window.Width + 0.3f : 0.05f, 0.24f, along.x > 0 ? 0.05f : window.Width + 0.3f), Board,
                        Quaternion.AngleAxis(-6f + 12f * (float)random.NextDouble(), normal));

            if (!window.Radiator) return;
            for (float u = Cell / 2f - 0.6f; u < Cell / 2f + 0.61f; u += 0.12f)
                Block(radiators, u - 0.045f, u + 0.045f, 0.14f, 0.66f, outside > 0 ? -Half - 0.2f : Half + 0.08f,
                    outside > 0 ? -Half - 0.08f : Half + 0.2f, Trim);
        }

        Vector3 At(float u, float y, float n) => origin + along * u + Vector3.up * y + normal * n;

        void Slab(float u0, float u1, float bottom, float top, Material front, Material back) =>
            Cuboid(walls, u0, u1, bottom, top, -Half, Half, front, back, Cap);

        void Block(MeshSketch sketch, float u0, float u1, float bottom, float top, float n0, float n1, Material material) =>
            Cuboid(sketch, u0, u1, bottom, top, n0, n1, material, material, material);

        // The wall texture spans the full wall height, so its painted dado lines up on every piece.
        void Cuboid(MeshSketch sketch, float u0, float u1, float bottom, float top, float n0, float n1, Material front, Material back, Material edge)
        {
            Vector3 length = along * (u1 - u0), height = Vector3.up * (top - bottom), thickness = normal * (n1 - n0), low = At(u0, bottom, n0);
            Vector2 uv = new Vector2((start + u0) / Cell, bottom / (WallHeight + 0.03f)), uvLength = new Vector2((u1 - u0) / Cell, 0),
                uvHeight = new Vector2(0, (top - bottom) / (WallHeight + 0.03f)), uvThickness = new Vector2(0, (n1 - n0) / Cell);
            sketch.Face(low + thickness, length, height, normal, front, uv, uvLength, uvHeight);
            sketch.Face(low, length, height, -normal, back, uv, uvLength, uvHeight);
            sketch.Face(low + height, length, thickness, Vector3.up, edge, uv, uvLength, uvThickness);
            sketch.Face(low, length, thickness, Vector3.down, edge, uv, uvLength, uvThickness);
            sketch.Face(low, thickness, height, -along, edge, uv, uvThickness, new Vector2(0, (top - bottom) / Cell));
            sketch.Face(low + length, thickness, height, along, edge, uv, uvThickness, new Vector2(0, (top - bottom) / Cell));
        }
    }
}
