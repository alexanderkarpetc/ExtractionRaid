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
        string SceneFolder => MapCapture.SceneFolder(SceneManager.GetActiveScene().name);
        [SerializeField] bool disableSceneFog = true;
        [SerializeField] float sectorSize = 100f;
        [SerializeField] int selectedSector;
        [SerializeField] int selectedSubsector;
        [SerializeField] int surfaceLayers = Physics.DefaultRaycastLayers;
        MapSectorGrid grid;
        string[] sectorNames;
        Vector2 scroll;
        Texture preview;
        EditorBatch batch;
        string status, lastOutput;
        float progress;
        bool Running => batch != null && batch.Running;
        Rect SelectedArea => selectedSubsector == 0 ? grid.Bounds(selectedSector) :
            grid.SubsectorBounds(selectedSector, selectedSubsector);
        string SelectedId => selectedSubsector == 0 ? grid.Id(selectedSector) :
            grid.SubsectorId(selectedSector, selectedSubsector);

        [MenuItem("Tools/Level Design/Map Capture")]
        static void Open() => GetWindow<MapCaptureWindow>("Map Capture");

        void OnEnable()
        {
            if (minXZ == maxXZ)
            {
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
                    var cell = SelectedArea;
                    Handles.color = Color.yellow;
                    var position = new Vector3(cell.center.x, frameY, cell.center.y);
                    Handles.DrawWireCube(position, new Vector3(cell.width, 0, cell.height));
                    Handles.Label(position, SelectedId);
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
                if (GUILayout.Button("Load Overview…"))
                {
                    string source = EditorUtility.OpenFolderPanel("Choose overview folder containing map.json and map.png", SceneFolder, "");
                    if (!string.IsNullOrEmpty(source))
                    {
                        try { LoadOverview(source); }
                        catch (Exception error) { status = error.Message; }
                    }
                }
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
                    EditorGUI.BeginChangeCheck();
                    selectedSubsector = EditorGUILayout.Popup("Subsector (2 × 2)", selectedSubsector,
                        new[] { "Whole sector", "1 — Top left", "2 — Top right", "3 — Bottom left", "4 — Bottom right" });
                    if (EditorGUI.EndChangeCheck()) SceneView.RepaintAll();
                    var selectedArea = SelectedArea;
                    EditorGUILayout.LabelField($"{SelectedId} • {selectedArea.width:0.##} × {selectedArea.height:0.##} m");
                }
                EditorGUILayout.LabelField("Export folder", SceneFolder, EditorStyles.wordWrappedLabel);
                using (new EditorGUI.DisabledScope(maxXZ.x <= minXZ.x || maxXZ.y <= minXZ.y || layers == 0))
                using (new EditorGUILayout.HorizontalScope())
                {
                    if (GUILayout.Button("Preview")) StartCapture(true);
                    if (GUILayout.Button("Capture Map")) StartCapture(false);
                    using (new EditorGUI.DisabledScope(grid == null))
                        if (GUILayout.Button(selectedSubsector == 0 ? "Capture Sector" : "Capture Subsector")) StartCapture(false, true);
                }
                using (new EditorGUI.DisabledScope(grid == null))
                {
                    int mask = InternalEditorUtility.LayerMaskToConcatenatedLayersMask(surfaceLayers);
                    int next = EditorGUILayout.MaskField("Surface Layers", mask, InternalEditorUtility.layers);
                    if (next != mask) surfaceLayers = InternalEditorUtility.ConcatenatedLayersMaskToLayerMask(next);
                    if (GUILayout.Button("Import Sector Layout…")) ImportLayout();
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
            if (Directory.Exists(MapCapture.ReferenceRoot) && GUILayout.Button("Show Shared References"))
                EditorUtility.RevealInFinder(MapCapture.ReferenceRoot);
            if (preview)
            {
                var slot = GUILayoutUtility.GetRect(1, 260, GUILayout.ExpandWidth(true));
                float scale = Mathf.Min(slot.width / preview.width, slot.height / preview.height);
                var rect = new Rect(0, 0, preview.width * scale, preview.height * scale) { center = slot.center };
                GUI.DrawTexture(rect, preview, ScaleMode.ScaleToFit);
                if (grid != null) DrawPreviewGrid(rect, editMode && !Running);
                if (grid != null) DrawSectorPreview(editMode && !Running);
            }
            EditorGUILayout.EndScrollView();
        }

        public void LoadOverview(string source)
        {
            if (Running || EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Finish the current capture and open the overview in Edit Mode.");
            var layout = JsonUtility.FromJson<MapCaptureLayout>(File.ReadAllText(Path.Combine(source, "map.json")));
            if (layout == null || string.IsNullOrEmpty(layout.scene))
                throw new InvalidDataException("The overview needs scene metadata in map.json.");
            if (!string.IsNullOrEmpty(layout.sectorId))
                throw new InvalidDataException("Choose the overview folder. This export contains a single sector.");
            var active = SceneManager.GetActiveScene();
            if (layout.scene != (string.IsNullOrEmpty(active.path) ? active.name : active.path))
                throw new InvalidOperationException($"Open {layout.scene} in Unity, then load this overview.");

            int edge = Mathf.Max(layout.width, layout.height);
            if ((edge != 4096 && edge != 8192) || layout.width < 1 || layout.height < 1 ||
                layout.pixelOrigin != "top-left" || layout.rightAxis != "+X" || layout.upAxis != "+Z")
                throw new InvalidDataException("Unsupported overview dimensions or axis orientation in map.json.");
            var area = Rect.MinMaxRect(layout.minX, layout.minZ, layout.maxX, layout.maxZ);
            float size = layout.sectorSize == 0 ? sectorSize : layout.sectorSize;
            var restored = new MapSectorGrid(area, size);
            var image = new Texture2D(2, 2, TextureFormat.RGB24, false);
            RenderTexture thumbnail = null;
            var previous = RenderTexture.active;
            try
            {
                if (!image.LoadImage(File.ReadAllBytes(Path.Combine(source, "map.png")), true) ||
                    image.width != layout.width || image.height != layout.height)
                    throw new InvalidDataException("map.png must match the dimensions in map.json.");
                thumbnail = new RenderTexture(Mathf.Max(1, Mathf.RoundToInt(layout.width * 512f / edge)),
                    Mathf.Max(1, Mathf.RoundToInt(layout.height * 512f / edge)), 0) { hideFlags = HideFlags.HideAndDontSave };
                Graphics.Blit(image, thumbnail);
                ClearPreview();
                preview = thumbnail;
                thumbnail = null;
            }
            finally
            {
                RenderTexture.active = previous;
                DestroyImmediate(image);
                if (thumbnail) DestroyImmediate(thumbnail);
            }
            minXZ = area.min;
            maxXZ = area.max;
            resolution = edge;
            sectorSize = size;
            grid = restored;
            sectorNames = new string[grid.Count];
            for (int i = 0; i < grid.Count; i++) sectorNames[i] = grid.Id(i);
            selectedSector = 0;
            selectedSubsector = 0;
            lastOutput = null;
            status = "Overview loaded. Select a sector to capture.";
            if (layout.hasRenderSettings)
            {
                layers = layout.layerMask;
                disableSceneFog = layout.disableSceneFog;
            }
            else status += " This export predates saved layers and fog. Current window settings apply.";
            if (layout.sectorSize == 0) status += " No saved grid size. Using the current sector size.";
            SceneView.RepaintAll();
            Repaint();
        }

        void ImportLayout()
        {
            string file = EditorUtility.OpenFilePanel("Select sector layout.json", SceneFolder, "json");
            if (string.IsNullOrEmpty(file)) return;
            try
            {
                var root = SectorLayoutImporter.Import(file, SceneManager.GetActiveScene(), SelectedId,
                    SelectedArea, grid.Size, surfaceLayers, previous => EditorUtility.DisplayDialog(
                        "Replace sector layout?", $"Replace {previous.name} and its contents? Manual edits inside the group will be replaced.",
                        "Replace", "Cancel"));
                if (root) Selection.activeGameObject = root;
                status = root ? $"Imported {root.name}. Undo restores the previous scene state." : "Import cancelled.";
            }
            catch (Exception e) { status = e.Message; }
        }


        void SelectSector(int index)
        {
            selectedSector = index;
            selectedSubsector = 0;
            SceneView.RepaintAll();
            Repaint();
        }

        void DrawSectorPreview(bool interactive)
        {
            EditorGUILayout.LabelField(grid.Id(selectedSector) + " — choose a subsector", EditorStyles.boldLabel);
            var slot = GUILayoutUtility.GetRect(1, 260, GUILayout.ExpandWidth(true));
            var area = grid.Bounds(selectedSector);
            float scale = Mathf.Min(slot.width / area.width, slot.height / area.height);
            var display = new Rect(0, 0, area.width * scale, area.height * scale) { center = slot.center };
            var uv = new Rect((area.xMin - grid.Area.xMin) / grid.Area.width,
                (area.yMin - grid.Area.yMin) / grid.Area.height, area.width / grid.Area.width, area.height / grid.Area.height);
            GUI.DrawTextureWithTexCoords(display, preview, uv);
            for (int part = 1; part <= 4; part++)
            {
                var rect = new Rect(display.x + (part - 1) % 2 * display.width * 0.5f,
                    display.y + (part - 1) / 2 * display.height * 0.5f, display.width * 0.5f, display.height * 0.5f);
                if (part == selectedSubsector) EditorGUI.DrawRect(rect, new Color(1, 0.85f, 0, 0.3f));
                EditorGUI.DrawRect(new Rect(rect.x, rect.y, rect.width, 1), Color.yellow);
                EditorGUI.DrawRect(new Rect(rect.x, rect.y, 1, rect.height), Color.yellow);
                GUI.Label(rect, grid.SubsectorId(selectedSector, part), EditorStyles.whiteLabel);
                using (new EditorGUI.DisabledScope(!interactive))
                    if (GUI.Button(rect, GUIContent.none, GUIStyle.none))
                    {
                        selectedSubsector = part;
                        SceneView.RepaintAll();
                        Repaint();
                    }
            }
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
                var area = sectorOnly ? SelectedArea : Rect.MinMaxRect(minXZ.x, minXZ.y, maxXZ.x, maxXZ.y);
                var layout = new MapCaptureLayout(area,
                    previewOnly ? 512 : resolution, string.IsNullOrEmpty(scene.path) ? scene.name : scene.path);
                if (exportGrid != null) layout.sectorSize = exportGrid.Size;
                if (sectorOnly)
                {
                    layout.sectorId = SelectedId;
                    if (selectedSubsector > 0)
                    {
                        layout.parentSectorId = exportGrid.Id(selectedSector);
                        layout.subsectorIndex = selectedSubsector;
                    }
                }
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
                        lastOutput = MapCapture.Save(MapCapture.SceneFolder(scene.name), layout, image, sectorOnly ? null : exportGrid);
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
