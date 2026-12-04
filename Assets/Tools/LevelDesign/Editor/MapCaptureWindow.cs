using System;
using System.IO;
using UnityEditor;
using UnityEditorInternal;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace LevelDesign.Editor
{
    public sealed class MapCaptureWindow : EditorWindow
    {
        [SerializeField] Vector2 minXZ, maxXZ;
        [SerializeField] float frameY;
        [SerializeField] int layers, resolution = 8192;
        [SerializeField] string folder;
        [SerializeField] bool disableSceneFog = true;
        [SerializeField] float sectorSize = 100f;
        [SerializeField] int selectedSector;
        MapSectorGrid grid;
        string[] sectorNames;
        Vector2 scroll;
        Texture2D preview;
        EditorBatch batch;
        string status, lastOutput;
        float progress;
        bool Running => batch != null && batch.Running;

        [MenuItem("Tools/Level Design/Map Capture")]
        static void Open() => GetWindow<MapCaptureWindow>("Map Capture");

        void OnEnable()
        {
            if (string.IsNullOrEmpty(folder))
            {
                folder = Path.GetFullPath(Path.Combine(Application.dataPath, "../MapCaptures"));
                layers = ~LayerMask.GetMask("UI", "FOV");
                Fit();
            }
            SceneView.duringSceneGui += DrawFrame;
            EditorApplication.playModeStateChanged += PlayModeChanged;
            UnityEditor.SceneManagement.EditorSceneManager.activeSceneChangedInEditMode += SceneChanged;
        }

        void OnDisable()
        {
            SceneView.duringSceneGui -= DrawFrame;
            EditorApplication.playModeStateChanged -= PlayModeChanged;
            UnityEditor.SceneManagement.EditorSceneManager.activeSceneChangedInEditMode -= SceneChanged;
            batch?.Dispose();
            ClearPreview();
            SceneView.RepaintAll();
        }

        void PlayModeChanged(PlayModeStateChange state)
        {
            if (state == PlayModeStateChange.ExitingEditMode && Running) Cancel();
        }

        void SceneChanged(Scene oldScene, Scene newScene)
        {
            if (Running) Cancel();
            ClearPreview();
            Fit();
            Repaint();
        }

        void ClearPreview()
        {
            if (preview) DestroyImmediate(preview);
            preview = null;
        }

        void Fit()
        {
            bool found = false;
            Bounds bounds = default;
            foreach (var terrain in Terrain.activeTerrains)
            {
                if (!terrain.terrainData) continue;
                var next = MapCapture.TerrainBounds(terrain);
                if (found) bounds.Encapsulate(next);
                else bounds = next;
                found = true;
            }
            if (!found)
            {
                status = "No active Terrain. Enter the X/Z bounds manually.";
                return;
            }
            minXZ = new Vector2(bounds.min.x, bounds.min.z);
            maxXZ = new Vector2(bounds.max.x, bounds.max.z);
            frameY = bounds.max.y;
            status = null;
            ClearPreview();
            SceneView.RepaintAll();
        }

        void DrawFrame(SceneView view)
        {
            if (maxXZ.x <= minXZ.x || maxXZ.y <= minXZ.y) return;
            using (new Handles.DrawingScope(Color.cyan, Matrix4x4.identity))
            {
                var center = (minXZ + maxXZ) * 0.5f;
                Handles.DrawWireCube(new Vector3(center.x, frameY, center.y),
                    new Vector3(maxXZ.x - minXZ.x, 0f, maxXZ.y - minXZ.y));
                if (grid != null)
                {
                    var cell = grid.Bounds(selectedSector);
                    Handles.color = Color.yellow;
                    var position = new Vector3(cell.center.x, frameY, cell.center.y);
                    Handles.DrawWireCube(position, new Vector3(cell.width, 0, cell.height));
                    Handles.Label(position, grid.Id(selectedSector));
                }
            }
        }

        void OnGUI()
        {
            scroll = EditorGUILayout.BeginScrollView(scroll);
            bool editMode = !EditorApplication.isPlayingOrWillChangePlaymode;
            using (new EditorGUI.DisabledScope(Running || !editMode))
            {
                if (GUILayout.Button("Fit to Terrain")) Fit();
                EditorGUI.BeginChangeCheck();
                minXZ = EditorGUILayout.Vector2Field("Minimum (X, Z)", minXZ);
                maxXZ = EditorGUILayout.Vector2Field("Maximum (X, Z)", maxXZ);
                int compact = InternalEditorUtility.LayerMaskToConcatenatedLayersMask(layers);
                int selected = EditorGUILayout.MaskField("Layers", compact, InternalEditorUtility.layers);
                if (selected != compact) layers = InternalEditorUtility.ConcatenatedLayersMaskToLayerMask(selected);
                disableSceneFog = EditorGUILayout.Toggle("Disable Scene Fog", disableSceneFog);
                if (EditorGUI.EndChangeCheck())
                {
                    ClearPreview();
                    SceneView.RepaintAll();
                }
                resolution = EditorGUILayout.IntPopup("Longest edge", resolution,
                    new[] { "4K (4096 px)", "8K (8192 px)" }, new[] { 4096, 8192 });
                sectorSize = EditorGUILayout.DelayedFloatField("Sector size (m)", sectorSize);
                var area = Rect.MinMaxRect(minXZ.x, minXZ.y, maxXZ.x, maxXZ.y);
                if (grid == null || grid.Area != area || grid.Size != sectorSize)
                {
                    try
                    {
                        grid = new MapSectorGrid(area, sectorSize);
                        sectorNames = new string[grid.Count];
                        for (int i = 0; i < grid.Count; i++) sectorNames[i] = grid.Id(i);
                        selectedSector = Mathf.Clamp(selectedSector, 0, grid.Count - 1);
                        SceneView.RepaintAll();
                    }
                    catch (ArgumentException error)
                    {
                        grid = null;
                        EditorGUILayout.HelpBox(error.Message, MessageType.Info);
                    }
                }
                if (grid != null)
                {
                    int selectedCell = EditorGUILayout.Popup($"Sector ({grid.Columns} × {grid.Rows})", selectedSector, sectorNames);
                    if (selectedCell != selectedSector) SelectSector(selectedCell);
                }
                EditorGUILayout.LabelField("Export folder", folder, EditorStyles.wordWrappedLabel);
                if (GUILayout.Button("Choose Folder…"))
                {
                    string selectedFolder = EditorUtility.OpenFolderPanel("Map capture folder", folder, "");
                    if (!string.IsNullOrEmpty(selectedFolder)) folder = selectedFolder;
                }
                using (new EditorGUI.DisabledScope(maxXZ.x <= minXZ.x || maxXZ.y <= minXZ.y || layers == 0))
                using (new EditorGUILayout.HorizontalScope())
                {
                    if (GUILayout.Button("Preview")) StartCapture(true);
                    if (GUILayout.Button("Capture Map")) StartCapture(false);
                    using (new EditorGUI.DisabledScope(grid == null))
                        if (GUILayout.Button("Capture Sector")) StartCapture(false, true);
                }
            }
            if (Running)
            {
                EditorGUI.ProgressBar(EditorGUILayout.GetControlRect(), progress,
                    progress >= 1f ? "Finishing…" : $"Rendering {progress:P0}");
                if (GUILayout.Button("Cancel")) Cancel();
            }
            if (!editMode) EditorGUILayout.HelpBox("Map capture runs in Edit Mode.", MessageType.Info);
            if (!string.IsNullOrEmpty(status)) EditorGUILayout.HelpBox(status, MessageType.Info);
            if (Directory.Exists(lastOutput) && GUILayout.Button("Show Export")) EditorUtility.RevealInFinder(lastOutput);
            using (new EditorGUI.DisabledScope(Running))
            {
                if (Directory.Exists(lastOutput) && GUILayout.Button("Copy Last Export to Shared References"))
                    Share(lastOutput);
                if (GUILayout.Button("Share Existing Export…"))
                {
                    string selected = EditorUtility.OpenFolderPanel("Choose the export folder containing map.json", folder, "");
                    if (!string.IsNullOrEmpty(selected)) Share(selected);
                }
            }
            if (Directory.Exists(MapCapture.ReferenceRoot) && GUILayout.Button("Show Shared References"))
                EditorUtility.RevealInFinder(MapCapture.ReferenceRoot);
            if (preview)
            {
                var slot = GUILayoutUtility.GetRect(1, 260, GUILayout.ExpandWidth(true));
                float scale = Mathf.Min(slot.width / preview.width, slot.height / preview.height);
                var rect = new Rect(0, 0, preview.width * scale, preview.height * scale) { center = slot.center };
                GUI.DrawTexture(rect, preview, ScaleMode.ScaleToFit);
                if (grid != null) DrawPreviewGrid(rect, editMode && !Running);
            }
            EditorGUILayout.EndScrollView();
        }

        void Share(string source)
        {
            try { status = "Shared reference saved to " + MapCapture.ShareExport(source, MapCapture.ReferenceRoot); }
            catch (Exception error) { status = error.Message; }
        }

        void SelectSector(int index)
        {
            selectedSector = index;
            SceneView.RepaintAll();
            Repaint();
        }

        void DrawPreviewGrid(Rect display, bool interactive)
        {
            for (int i = 0; i < grid.Count; i++)
            {
                Rect rect = grid.DisplayRect(i, display);
                var color = i == selectedSector ? Color.yellow : new Color(1, 1, 1, 0.6f);
                EditorGUI.DrawRect(new Rect(rect.x, rect.y, rect.width, 1), color);
                EditorGUI.DrawRect(new Rect(rect.x, rect.y, 1, rect.height), color);
                if (i == selectedSector) EditorGUI.DrawRect(rect, new Color(1, 0.85f, 0, 0.3f));
                if (rect.width >= 22 && rect.height >= 15) GUI.Label(rect, sectorNames[i], EditorStyles.whiteMiniLabel);
                var e = Event.current;
                if (interactive && e.type == EventType.MouseDown && e.button == 0 && rect.Contains(e.mousePosition))
                {
                    SelectSector(i);
                    e.Use();
                }
            }
        }

        void Cancel()
        {
            batch?.Dispose();
            status = "Capture cancelled.";
        }

        void StartCapture(bool previewOnly, bool sectorOnly = false)
        {
            try
            {
                var scene = SceneManager.GetActiveScene();
                var exportGrid = grid;
                var area = sectorOnly ? exportGrid.Bounds(selectedSector) : Rect.MinMaxRect(minXZ.x, minXZ.y, maxXZ.x, maxXZ.y);
                var layout = new MapCaptureLayout(area,
                    previewOnly ? 512 : resolution, string.IsNullOrEmpty(scene.path) ? scene.name : scene.path);
                if (exportGrid != null) layout.sectorSize = exportGrid.Size;
                if (sectorOnly) layout.sectorId = exportGrid.Id(selectedSector);
                if (Mathf.Max(layout.width, layout.height) > SystemInfo.maxTextureSize)
                    throw new InvalidOperationException("Resolution exceeds this GPU's texture size limit.");
                progress = 0;
                status = null;
                var render = MapCapture.Render(layout, layers, value => progress = value, image =>
                {
                    if (previewOnly)
                    {
                        image.Apply(false);
                        ClearPreview();
                        preview = Instantiate(image);
                        preview.hideFlags = HideFlags.HideAndDontSave;
                    }
                    else
                    {
                        lastOutput = MapCapture.Save(folder, layout, image, sectorOnly ? null : exportGrid);
                        status = $"Saved {layout.width} × {layout.height} map to {lastOutput}";
                    }
                }, disableSceneFog);
                batch = new EditorBatch(render, Repaint, ReportError);
            }
            catch (Exception error) { ReportError(error); }
        }

        void ReportError(Exception error)
        {
            status = error.Message;
            Debug.LogException(error);
        }
    }
}
