using UnityEditor;
using UnityEditor.SceneManagement;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Splines;

namespace LevelDesign.Editor
{
    public sealed class CableBuilderWindow : EditorWindow
    {
        const float MinPointSpacing = 0.005f;
        const string RibbonName = "Cable Ribbon";
        static readonly Color PointColor = new Color(0.25f, 0.9f, 0.85f);
        static readonly Color SelectedColor = new Color(1f, 0.7f, 0.2f);

        [SerializeField] float diameter = 0.035f;
        [SerializeField] float segmentsPerMeter = 12f;
        [SerializeField] Material material;
        [SerializeField] bool smooth = true;
        [SerializeField] bool useRibbon = true;
        [SerializeField] bool usePlane;
        [SerializeField] float planeHeight;
        [SerializeField] float surfaceOffset = 0.005f;

        SplineExtrude cable;
        int knot = -1;
        bool placing;
        bool startingNew;
        Scene destination;
        Vector3? firstPoint;

        [MenuItem("Tools/Level Design/Cable Builder")]
        public static void OpenWindow() => GetWindow<CableBuilderWindow>("Cable Builder");

        static bool CanEdit => !EditorApplication.isPlayingOrWillChangePlaymode &&
            !EditorApplication.isCompiling && PrefabStageUtility.GetCurrentPrefabStage() == null;

        Spline Path => cable ? cable.Spline : null;

        static bool IsEditableCable(SplineExtrude candidate) =>
            candidate && candidate.Container && candidate.Container.gameObject == candidate.gameObject &&
            !candidate.targetMesh && candidate.Splines.Count == 1 &&
            candidate.Spline != null && !candidate.Spline.Closed && candidate.Spline.Count >= 2;

        void OnEnable()
        {
            minSize = new Vector2(330f, 370f);
            SceneView.duringSceneGui += DuringSceneGUI;
            Undo.undoRedoPerformed += AfterUndoRedo;
            OnSelectionChange();
        }

        void OnDisable()
        {
            SceneView.duringSceneGui -= DuringSceneGUI;
            Undo.undoRedoPerformed -= AfterUndoRedo;
            EndPlacement();
        }

        void OnSelectionChange()
        {
            var selected = Selection.activeGameObject;
            var next = selected && !EditorUtility.IsPersistent(selected)
                ? CableForSelection(selected)
                : null;

            if (!IsEditableCable(next)) next = null;

            if (next == cable && !startingNew) return;
            EndPlacement();
            cable = next;
            knot = -1;
            Refresh();
        }

        void AfterUndoRedo()
        {
            EndPlacement();
            OnSelectionChange();
            if (IsEditableCable(cable) && cable.enabled) cable.Rebuild();
            Refresh();
        }

        void OnGUI()
        {
            if (cable && !IsEditableCable(cable)) OnSelectionChange();
            if (!CanEdit)
            {
                EditorGUILayout.HelpBox("Откройте обычную сцену в Edit Mode.", MessageType.Info);
                return;
            }

            using (new EditorGUI.DisabledScope(placing))
            {
                if (GUILayout.Button("Проложить новый провод", GUILayout.Height(25)))
                {
                    destination = SceneManager.GetActiveScene();
                    placing = startingNew = true;
                    Refresh();
                    GUIUtility.ExitGUI();
                }
            }

            if (placing)
            {
                string action = startingNew && !firstPoint.HasValue ? "Поставьте первую точку." : "Продолжите трассу.";
                EditorGUILayout.HelpBox(action + " ЛКМ ставит точку. Enter или Esc завершает прокладку.", MessageType.Info);
                if (GUILayout.Button("Завершить прокладку"))
                {
                    EndPlacement();
                    GUIUtility.ExitGUI();
                }
            }
            else if (cable)
            {
                EditorGUILayout.LabelField(cable.name, $"{Path.Count} точек");
                if (GUILayout.Button("Продолжить от последней точки"))
                {
                    placing = true;
                    Refresh();
                    GUIUtility.ExitGUI();
                }
                DrawKnotControls();
            }
            else
            {
                EditorGUILayout.HelpBox("Выберите провод в Hierarchy, чтобы изменить его.", MessageType.None);
            }

            EditorGUILayout.Space();
            DrawCableSettings();

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Размещение точек", EditorStyles.boldLabel);
            usePlane = EditorGUILayout.Popup("Привязка", usePlane ? 1 : 0,
                new[] { "К поверхности", "К плоскости XZ" }) == 1;
            if (usePlane)
                planeHeight = EditorGUILayout.FloatField("Высота Y (м)", planeHeight);
            else
                surfaceOffset = Mathf.Max(0f, EditorGUILayout.FloatField(
                    new GUIContent("Зазор (м)", "От поверхности до края провода. Радиус учитывается автоматически."),
                    surfaceOffset));
        }

        void DrawCableSettings()
        {
            bool editing = cable && !startingNew;
            float oldDiameter = editing ? cable.Radius * 2f : diameter;
            float oldDensity = editing ? cable.SegmentsPerUnit : segmentsPerMeter;
            var renderer = editing ? cable.GetComponent<MeshRenderer>() : null;
            var oldMaterial = editing ? renderer.sharedMaterial : material;

            EditorGUILayout.LabelField(editing ? "Настройки провода" : "Новый провод", EditorStyles.boldLabel);
            bool ribbon = editing ? Ribbon(cable)?.enabled == true : useRibbon;
            bool nextRibbon = EditorGUILayout.Popup("Отображение", ribbon ? 1 : 0,
                new[] { "Меш", "Лента к камере" }) == 1;
            if (nextRibbon != ribbon)
            {
                useRibbon = nextRibbon;
                if (editing)
                {
                    Selection.activeGameObject = cable.gameObject;
                    SetRibbon(cable, nextRibbon);
                }
                Refresh();
                GUIUtility.ExitGUI();
            }
            EditorGUI.BeginChangeCheck();
            float size = EditorGUILayout.DelayedFloatField(ribbon ? "Ширина (м)" : "Диаметр (м)", oldDiameter);
            float density = EditorGUILayout.DelayedFloatField("Сегментов на метр", oldDensity);
            var nextMaterial = (Material)EditorGUILayout.ObjectField("Материал", oldMaterial, typeof(Material), false);
            if (EditorGUI.EndChangeCheck())
            {
                size = Mathf.Clamp(size, 0.002f, 2f);
                density = Mathf.Clamp(density, 1f, 64f);
                if (editing)
                {
                    Undo.RecordObjects(new Object[] { cable, renderer }, "Change cable settings");
                    cable.Radius = size * 0.5f;
                    cable.SegmentsPerUnit = density;
                    renderer.sharedMaterial = nextMaterial ? nextMaterial : DefaultMaterial;
                    PrefabUtility.RecordPrefabInstancePropertyModifications(cable);
                    PrefabUtility.RecordPrefabInstancePropertyModifications(renderer);
                    UpdateGeometry(cable);
                }
                else
                {
                    diameter = size;
                    segmentsPerMeter = density;
                    material = nextMaterial;
                }
                Refresh();
            }

            if (editing)
            {
                int pointIndex = Mathf.Clamp(knot, 0, Path.Count - 1);
                bool oldSmooth = Path.GetTangentMode(pointIndex) != TangentMode.Linear;
                bool nextSmooth = EditorGUILayout.Toggle("Плавные изгибы", oldSmooth);
                if (nextSmooth != oldSmooth)
                {
                    RecordPath("Change cable bends");
                    Path.SetTangentMode(nextSmooth ? TangentMode.AutoSmooth : TangentMode.Linear);
                    CommitPath();
                }
            }
            else
            {
                smooth = EditorGUILayout.Toggle("Плавные изгибы", smooth);
            }
        }

        void DrawKnotControls()
        {
            if (knot < 0 || knot >= Path.Count)
            {
                EditorGUILayout.LabelField("Выберите точку в Scene View.");
                return;
            }

            EditorGUI.BeginChangeCheck();
            var position = EditorGUILayout.Vector3Field($"Точка {knot + 1} (м)", WorldPoint(knot));
            if (EditorGUI.EndChangeCheck()) MovePoint(position);

            using (new EditorGUILayout.HorizontalScope())
            {
                using (new EditorGUI.DisabledScope(knot == Path.Count - 1))
                {
                    if (GUILayout.Button("Вставить после"))
                    {
                        Vector3 middle = (WorldPoint(knot) + WorldPoint(knot + 1)) * 0.5f;
                        InsertPoint(knot + 1, middle);
                        GUIUtility.ExitGUI();
                    }
                }
                using (new EditorGUI.DisabledScope(Path.Count <= 2))
                {
                    if (GUILayout.Button("Удалить точку"))
                    {
                        RecordPath("Remove cable point");
                        Path.RemoveAt(knot);
                        knot = Mathf.Min(knot, Path.Count - 1);
                        CommitPath();
                        GUIUtility.ExitGUI();
                    }
                }
            }
        }

        void DuringSceneGUI(SceneView view)
        {
            if (!CanEdit || (startingNew && (!destination.IsValid() || !destination.isLoaded)) ||
                (placing && !startingNew && !IsEditableCable(cable)))
            {
                if (placing) EndPlacement();
                return;
            }

            using (new Handles.DrawingScope(PointColor))
            {
                if (placing)
                    DrawPlacement(view);
                else if (IsEditableCable(cable))
                    DrawPointHandles();
            }
        }

        void DrawPlacement(SceneView view)
        {
            Event evt = Event.current;
            if (evt.type == EventType.KeyDown &&
                (evt.keyCode == KeyCode.Escape || evt.keyCode == KeyCode.Return || evt.keyCode == KeyCode.KeypadEnter))
            {
                EndPlacement();
                evt.Use();
                return;
            }

            int control = GUIUtility.GetControlID(FocusType.Passive);
            if (!evt.alt && evt.type == EventType.Layout)
                HandleUtility.AddDefaultControl(control);
            if (evt.type == EventType.MouseMove)
                view.Repaint();

            if (!TryGetPoint(evt.mousePosition, out var position)) return;
            Vector3? previous = startingNew ? firstPoint : WorldPoint(Path.Count - 1);
            bool distinct = !previous.HasValue || PointsSeparated(position, previous.Value);
            if (evt.type == EventType.Repaint)
            {
                Handles.color = distinct ? PointColor : SelectedColor;
                if (previous.HasValue) Handles.DrawDottedLine(previous.Value, position, 4f);
                Handles.SphereHandleCap(0, position, Quaternion.identity, HandleUtility.GetHandleSize(position) * 0.075f,
                    EventType.Repaint);
            }

            if (evt.type != EventType.MouseDown || evt.button != 0 || evt.alt ||
                evt.shift || evt.control || evt.command || GUIUtility.hotControl != 0 ||
                HandleUtility.nearestControl != control) return;
            evt.Use();
            if (!distinct) return;

            if (!startingNew)
            {
                InsertPoint(Path.Count, position);
            }
            else if (!firstPoint.HasValue)
            {
                firstPoint = position;
                Refresh();
            }
            else
            {
                cable = CreateCable(destination, firstPoint.Value, position, diameter, segmentsPerMeter, material, smooth, useRibbon);
                startingNew = false;
                firstPoint = null;
                knot = 1;
                Selection.activeGameObject = cable.gameObject;
                Refresh();
            }
        }

        bool TryGetPoint(Vector2 mouse, out Vector3 point)
        {
            if (usePlane)
            {
                var plane = new Plane(Vector3.up, new Vector3(0f, planeHeight, 0f));
                Ray ray = HandleUtility.GUIPointToWorldRay(mouse);
                bool hit = plane.Raycast(ray, out float distance);
                point = ray.GetPoint(distance);
                return hit;
            }

            if (!HandleUtility.PlaceObject(mouse, out point, out var normal)) return false;
            float radius = startingNew ? diameter * 0.5f : cable.Radius;
            point += normal * (radius + surfaceOffset);
            return true;
        }

        void DrawPointHandles()
        {
            for (int i = 0; i < Path.Count; i++)
            {
                Vector3 point = WorldPoint(i);
                float size = HandleUtility.GetHandleSize(point) * 0.065f;
                Handles.color = i == knot ? SelectedColor : PointColor;
                if (Handles.Button(point, Quaternion.identity, size, size, Handles.DotHandleCap))
                {
                    knot = i;
                    Refresh();
                }
            }

            if (knot < 0 || knot >= Path.Count) return;
            Handles.color = Color.white;
            EditorGUI.BeginChangeCheck();
            var position = Handles.PositionHandle(WorldPoint(knot), Quaternion.identity);
            if (EditorGUI.EndChangeCheck()) MovePoint(position);
        }

        void MovePoint(Vector3 world)
        {
            if (!CanPlaceBetween(knot - 1, knot + 1, world)) return;
            RecordPath("Move cable point");
            var point = Path[knot];
            point.Position = (float3)cable.transform.InverseTransformPoint(world);
            Path[knot] = point;
            CommitPath();
        }

        void InsertPoint(int index, Vector3 world)
        {
            if (!CanPlaceBetween(index - 1, index, world)) return;
            TangentMode previousMode = Path.GetTangentMode(index - 1);
            RecordPath("Add cable point");
            Path.Insert(index, (float3)cable.transform.InverseTransformPoint(world),
                previousMode == TangentMode.Linear ? TangentMode.Linear : TangentMode.AutoSmooth);
            knot = index;
            CommitPath();
        }

        bool CanPlaceBetween(int before, int after, Vector3 point) =>
            (before < 0 || PointsSeparated(point, WorldPoint(before))) &&
            (after >= Path.Count || PointsSeparated(point, WorldPoint(after)));

        static bool PointsSeparated(Vector3 a, Vector3 b) => (a - b).sqrMagnitude >= MinPointSpacing * MinPointSpacing;
        Vector3 WorldPoint(int index) => cable.transform.TransformPoint((Vector3)Path[index].Position);
        void RecordPath(string label) => Undo.RecordObject(cable.Container, label);

        void CommitPath()
        {
            OrientLinearKnots(Path);
            PrefabUtility.RecordPrefabInstancePropertyModifications(cable.Container);
            UpdateGeometry(cable);
            Refresh();
        }

        static SplineExtrude CableForSelection(GameObject selected)
        {
            if (selected.name == RibbonName && selected.GetComponent<LineRenderer>() && selected.transform.parent)
                return selected.transform.parent.GetComponent<SplineExtrude>();
            return selected.GetComponent<SplineExtrude>();
        }

        static LineRenderer Ribbon(SplineExtrude source)
        {
            var child = source.transform.Find(RibbonName);
            return child ? child.GetComponent<LineRenderer>() : null;
        }

        public static void SetRibbon(SplineExtrude source, bool enabled)
        {
            var line = Ribbon(source);
            if (enabled == (line && line.enabled)) return;

            const string label = "Switch cable rendering";
            var mesh = source.GetComponent<MeshRenderer>();
            Undo.RecordObjects(new Object[] { source, mesh }, label);
            source.enabled = mesh.enabled = !enabled;
            PrefabUtility.RecordPrefabInstancePropertyModifications(source);
            PrefabUtility.RecordPrefabInstancePropertyModifications(mesh);
            if (!line)
            {
                line = CreateRibbon(source);
                Undo.RegisterCreatedObjectUndo(line.gameObject, label);
                return;
            }

            Undo.RecordObject(line, label);
            line.enabled = enabled;
            if (enabled) WriteRibbon(source, line);
            else source.Rebuild();
            PrefabUtility.RecordPrefabInstancePropertyModifications(line);
        }

        static LineRenderer CreateRibbon(SplineExtrude source)
        {
            // Unity requires the two renderer types on separate objects.
            var child = new GameObject(RibbonName) { layer = source.gameObject.layer };
            child.transform.SetParent(source.transform, false);
            var line = child.AddComponent<LineRenderer>();
            line.useWorldSpace = false;
            line.alignment = LineAlignment.View;
            line.textureMode = LineTextureMode.Tile;
            line.generateLightingData = true;
            line.numCornerVertices = 2;
            WriteRibbon(source, line);
            return line;
        }

        static void UpdateGeometry(SplineExtrude source)
        {
            var line = Ribbon(source);
            if (!line || !line.enabled)
            {
                source.Rebuild();
                return;
            }

            Undo.RecordObject(line, "Update cable ribbon");
            WriteRibbon(source, line);
            PrefabUtility.RecordPrefabInstancePropertyModifications(line);
        }

        static void WriteRibbon(SplineExtrude source, LineRenderer line)
        {
            line.sharedMaterial = source.GetComponent<MeshRenderer>().sharedMaterial;
            line.widthMultiplier = source.Radius * 2f;
            var path = source.Spline;
            var positions = new System.Collections.Generic.List<Vector3> { path[0].Position };
            for (int i = 0; i < path.Count - 1; i++)
            {
                // Sample each span separately to preserve corners and skip redundant straight sections.
                bool straight = path.GetTangentMode(i) == TangentMode.Linear &&
                                path.GetTangentMode(i + 1) == TangentMode.Linear;
                if (!straight)
                {
                    var curve = path.GetCurve(i);
                    int steps = Mathf.CeilToInt(path.GetCurveLength(i) * source.SegmentsPerUnit);
                    for (int j = 1; j < steps; j++)
                        positions.Add(CurveUtility.EvaluatePosition(curve, j / (float)steps));
                }
                positions.Add(path[i + 1].Position);
            }
            line.positionCount = positions.Count;
            line.SetPositions(positions.ToArray());
        }

        // For a vertical span, the default knot up axis can be parallel to its tangent.
        // Choose a non-parallel frame so the extrusion rings stay perpendicular to the cable.
        static void OrientLinearKnots(Spline path)
        {
            for (int i = 0; i < path.Count; i++)
            {
                if (path.GetTangentMode(i) != TangentMode.Linear) continue;
                var point = path[i];
                Vector3 previous = i > 0 ? (Vector3)(point.Position - path[i - 1].Position) : Vector3.zero;
                Vector3 next = i + 1 < path.Count ? (Vector3)(path[i + 1].Position - point.Position) : Vector3.zero;
                Vector3 direction = next == Vector3.zero ? previous : next;
                if (direction == Vector3.zero) continue;

                Vector3 up = Vector3.up;
                if (Mathf.Abs(Vector3.Dot(previous.normalized, up)) > 0.95f ||
                    Mathf.Abs(Vector3.Dot(next.normalized, up)) > 0.95f)
                {
                    up = Vector3.forward;
                    if (Mathf.Abs(Vector3.Dot(previous.normalized, up)) > 0.95f ||
                        Mathf.Abs(Vector3.Dot(next.normalized, up)) > 0.95f)
                        up = Vector3.right;
                }

                var rotation = Quaternion.LookRotation(direction, up);
                if (Quaternion.Angle((Quaternion)point.Rotation, rotation) < 0.01f) continue;
                point.Rotation = (quaternion)rotation;
                path[i] = point;
            }
        }

        void EndPlacement()
        {
            placing = startingNew = false;
            firstPoint = null;
            Refresh();
        }

        void Refresh()
        {
            Repaint();
            SceneView.RepaintAll();
        }

        static Material DefaultMaterial => UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline?.defaultMaterial;

        public static SplineExtrude CreateCable(Scene scene, Vector3 start, Vector3 end, float diameter,
            float density, Material material, bool smooth, bool ribbon = false)
        {
            var go = new GameObject("Cable");
            SceneManager.MoveGameObjectToScene(go, scene);
            go.transform.position = start;
            var container = go.AddComponent<SplineContainer>();
            var mode = smooth ? TangentMode.AutoSmooth : TangentMode.Linear;
            container.Spline.Add(float3.zero, mode);
            container.Spline.Add((float3)(end - start), mode);
            OrientLinearKnots(container.Spline);

            var extrude = go.AddComponent<SplineExtrude>();
            extrude.Container = container;
            extrude.Radius = diameter * 0.5f;
            extrude.SegmentsPerUnit = density;
            extrude.RebuildOnSplineChange = true;
            var renderer = go.GetComponent<MeshRenderer>();
            if (material) renderer.sharedMaterial = material;
            else if (!renderer.sharedMaterial) renderer.sharedMaterial = DefaultMaterial;
            if (ribbon)
            {
                extrude.enabled = renderer.enabled = false;
                CreateRibbon(extrude);
            }
            else extrude.Rebuild();
            Undo.RegisterCreatedObjectUndo(go, "Create cable");
            return extrude;
        }
    }
}
