using System;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace LevelDesign.Editor
{
    public sealed class SceneGeometryAnalyzerWindow : EditorWindow
    {
        enum SortBy { Total, PerMesh, Instances, WithoutLOD, Casters }
        SceneGeometryAnalyzer report;
        SortBy sort;
        bool ascending;
        int tab, page;
        const int PageSize = 40;
        Vector2 scroll;
        long? baseline;

        [MenuItem("Tools/Level Design/Scene Geometry Analyzer")]
        static void Open() => GetWindow<SceneGeometryAnalyzerWindow>("Scene Geometry Analyzer").Refresh();

        void OnEnable() => minSize = new Vector2(720, 340);
        void OnInspectorUpdate() => Repaint();

        void Refresh()
        {
            report = new SceneGeometryAnalyzer(FindObjectsByType<Renderer>(FindObjectsSortMode.None),
                FindObjectsByType<LODGroup>(FindObjectsSortMode.None),
                FindObjectsByType<Light>(FindObjectsSortMode.None));
            SortMeshes();
            ResetPage();
        }

        void SortMeshes()
        {
            long Key(SceneGeometryAnalyzer.MeshRow row) => sort switch
            {
                SortBy.PerMesh => row.Triangles,
                SortBy.Instances => row.Instances.Count,
                SortBy.WithoutLOD => row.Instances.Count - row.WithLod,
                SortBy.Casters => row.Casters,
                _ => row.Total
            };
            report.Meshes.Sort((a, b) => ascending ? Key(a).CompareTo(Key(b)) : Key(b).CompareTo(Key(a)));
        }

        void ResetPage()
        {
            page = 0;
            scroll = Vector2.zero;
        }

        void OnGUI()
        {
            if (report == null) Refresh();
            long rendered = UnityStats.triangles;
            using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
            {
                if (GUILayout.Button("Refresh", EditorStyles.toolbarButton)) Refresh();
                GUILayout.Label("Loaded scenes  /  all LOD levels", EditorStyles.miniLabel);
                GUILayout.FlexibleSpace();
                if (GUILayout.Button("Pin Game View", EditorStyles.toolbarButton)) baseline = rendered;
                if (baseline.HasValue)
                    GUILayout.Label($"Δ {rendered - baseline.Value:+#,0;-#,0;0} tris", GUILayout.Width(130));
            }

            using (new EditorGUILayout.HorizontalScope())
            {
                Metric("Scene Triangles", report.Triangles);
                Metric("Rendered Triangles", rendered);
                Metric("Shadow Lights", report.ShadowLights);
                Metric("Objects without LOD", report.WithoutLod);
            }
            var urp = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            string distance = urp ? $"URP shadow distance {urp.shadowDistance:G4} m" : "No URP";
            EditorGUILayout.HelpBox($"Last Game View frame, including extra passes. Keep Game View visible for updates.   " +
                $"Shadow Lights counts configured lights.   {distance}", MessageType.None);

            int next = GUILayout.Toolbar(tab, new[] { "Top expensive meshes", "Light overlap" });
            if (next != tab)
            {
                tab = next;
                ResetPage();
            }
            if (tab == 0) MeshHeader();
            else EditorGUILayout.HelpBox($"Point + Spot range spheres on shared layers. Ignores cones and occlusion. " +
                $"Directional lights (global)  {report.DirectionalLights}", MessageType.Info);

            int count = tab == 0 ? report.Meshes.Count : report.LocalLights.Count;
            int last = Math.Max(0, (count - 1) / PageSize);
            using (new EditorGUILayout.HorizontalScope())
            {
                GUILayout.Label($"{count:N0} {(tab == 0 ? "unique meshes" : "local lights")}    ·    Page {page + 1} / {last + 1}");
                GUILayout.FlexibleSpace();
                using (new EditorGUI.DisabledScope(page == 0))
                    if (GUILayout.Button("Previous")) { page--; scroll = Vector2.zero; }
                using (new EditorGUI.DisabledScope(page == last))
                    if (GUILayout.Button("Next")) { page++; scroll = Vector2.zero; }
            }
            using var view = new EditorGUILayout.ScrollViewScope(scroll);
            scroll = view.scrollPosition;
            for (int i = page * PageSize; i < Math.Min(count, (page + 1) * PageSize); i++)
            {
                using var line = new EditorGUILayout.HorizontalScope(EditorStyles.helpBox);
                if (tab == 0) DrawMesh(report.Meshes[i]);
                else DrawLight(report.LocalLights[i]);
            }
        }

        static void Metric(string label, long value)
        {
            using var box = new EditorGUILayout.VerticalScope(EditorStyles.helpBox, GUILayout.ExpandWidth(true));
            GUILayout.Label(label, EditorStyles.miniLabel);
            GUILayout.Label(value.ToString("N0"), EditorStyles.boldLabel);
        }

        void MeshHeader()
        {
            using var line = new EditorGUILayout.HorizontalScope();
            GUILayout.Label("Mesh / select instances", EditorStyles.boldLabel);
            Column("Tris each", SortBy.PerMesh);
            Column("Instances", SortBy.Instances);
            Column("Total tris", SortBy.Total);
            Column("No LOD", SortBy.WithoutLOD);
            Column("Casters", SortBy.Casters);
            GUILayout.Space(22);
        }

        void Column(string title, SortBy key)
        {
            if (!GUILayout.Button(title + (sort != key ? "" : ascending ? " ↑" : " ↓"),
                EditorStyles.miniButton, GUILayout.Width(90))) return;
            ascending = sort == key && !ascending;
            sort = key;
            SortMeshes();
            ResetPage();
        }

        void DrawMesh(SceneGeometryAnalyzer.MeshRow row)
        {
            if (!row.Mesh) { GUILayout.Label("Mesh unloaded — refresh"); return; }
            if (GUILayout.Button(new GUIContent(row.Mesh.name, row.Mesh.name + " — select all instances in Hierarchy"),
                EditorStyles.miniButton, GUILayout.Width(position.width - 510)))
                Select(row.Instances.ToArray());
            Number(row.Triangles);
            Number(row.Instances.Count);
            Number(row.Total);
            Number(row.Instances.Count - row.WithLod);
            Number(row.Casters);
        }

        static void Number(long value) => GUILayout.Label(value.ToString("N0"), GUILayout.Width(90));

        void DrawLight(SceneGeometryAnalyzer.LightRow row)
        {
            var light = row.Light;
            if (!light) { GUILayout.Label("Light unloaded — refresh"); return; }
            if (GUILayout.Button(new GUIContent(light.name, light.name), EditorStyles.miniButton,
                GUILayout.Width(position.width - 450))) Select(light);
            GUILayout.Label($"{light.type}   {light.range:G4} m   Shadows {light.shadows}", GUILayout.Width(235));
            if (GUILayout.Button($"Select overlaps ({row.Neighbours.Count})", GUILayout.Width(165)))
                Select(row.Neighbours.Append(light).ToArray());
        }

        static void Select(params Component[] components)
        {
            Selection.objects = components.Where(c => c).Select(c => c.gameObject).ToArray();
            if (Selection.activeGameObject) EditorGUIUtility.PingObject(Selection.activeGameObject);
        }
    }
}
