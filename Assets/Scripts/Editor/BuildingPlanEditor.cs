using UnityEditor;
using ExtractionRaid.Editor.SplatMap;
using UnityEngine;
using View;
using Curve = LevelDesign.BuildingGeometry.Curve;
using static LevelDesign.BuildingGeometry;
using static UnityEditor.EditorGUILayout;

namespace LevelDesign
{
    [CustomEditor(typeof(BuildingPlan))]
    public sealed partial class BuildingPlanEditor : UnityEditor.Editor
    {
        int index { get => session.index; set => session.index = value; }
        Mesh dragMesh;
        int dragGroup = -1;
        string warning;
        BuildingPlan Plan => (BuildingPlan)target;
        const string Change = "Изменить здание";

        [MenuItem("Tools/Level Design/Building Builder")]
        static void Create() => CreatePlan(false);

        [MenuItem("Tools/Level Design/Draw Building")]
        static void DrawBuilding() => CreatePlan(true);

        static void CreatePlan(bool free)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || UnityEditor.SceneManagement.PrefabStageUtility.GetCurrentPrefabStage() != null)
            {
                EditorUtility.DisplayDialog("Building Builder", "Откройте обычную сцену в Edit Mode.", "OK");
                return;
            }
            int group = Undo.GetCurrentGroup();
            var go = new GameObject("Building");
            go.layer = LayerMask.NameToLayer("NavigationObstacle");
            if (SceneView.lastActiveSceneView)
            {
                var pivot = SceneView.lastActiveSceneView.pivot;
                go.transform.position = new Vector3(pivot.x, 0, pivot.z);
            }
            Undo.RegisterCreatedObjectUndo(go, "Создать здание");
            var p = Undo.AddComponent<BuildingPlan>(go);
            if (free)
            {
                p.freeform = true;
                p.walls.Clear();
            }
            else p.walls[2].openings.Add(new BuildingPlan.Opening());
            Bake(p);
            Undo.CollapseUndoOperations(group);
            Selection.activeGameObject = go;
        }

        public static void Bake(BuildingPlan p) => Bake(p, null);

        static Mesh Bake(BuildingPlan p, Mesh buffer)
        {
            var error = BuildingGeometry.Validate(p);
            if (error != null) throw new System.ArgumentException(error);
            var geometry = new BuildingGeometry(p);
            var mesh = p.walls.Count == 0 ? null : geometry.Build(DefaultSurface, buffer);
            var filter = p.GetComponent<MeshFilter>();
            var renderer = p.GetComponent<MeshRenderer>();
            Undo.RecordObjects(new Object[] { p, filter, renderer }, Change);
            filter.sharedMesh = mesh;
            renderer.sharedMaterials = geometry.materials.ToArray();
            // Keep the collider even on an empty plan. Adding it during the first
            // stroke would invalidate Unity's active set of inspectors.
            if (p.freeform)
            {
                if (!p.wallMesh || p.wallMesh.gameObject != p.gameObject)
                    p.wallMesh = Undo.AddComponent<MeshCollider>(p.gameObject);
                Undo.RecordObject(p.wallMesh, Change);
                p.wallMesh.sharedMesh = null;
                p.wallMesh.sharedMesh = mesh;
            }
            else if (p.wallMesh && p.wallMesh.gameObject == p.gameObject)
            {
                Undo.DestroyObjectImmediate(p.wallMesh);
                p.wallMesh = null;
            }
            for (int i = 0; i < geometry.boxes.Count; i++)
            {
                if (i == p.generated.Count) p.generated.Add(null);
                var box = p.generated[i];
                if (!box || box.gameObject != p.gameObject)
                {
                    box = Undo.AddComponent<BoxCollider>(p.gameObject);
                    p.generated[i] = box;
                    box.hideFlags = HideFlags.HideInInspector;
                }
                Undo.RecordObject(box, Change);
                box.center = geometry.boxes[i].center;
                box.size = geometry.boxes[i].size;
            }
            while (p.generated.Count > geometry.boxes.Count)
            {
                int last = p.generated.Count - 1;
                var box = p.generated[last];
                if (box && box.gameObject == p.gameObject) Undo.DestroyObjectImmediate(box);
                p.generated.RemoveAt(last);
            }
            UpdateSurfaces(p, buffer != null);
            UpdateTrim(p,buffer != null);
            ConfigureLighting(filter,p.bakeLighting);
            ConfigureLighting(p.floorPart,p.bakeLighting);
            ConfigureLighting(p.roofPart,p.bakeLighting);
            ConfigureLighting(p.trimPart,p.bakeLighting);
            EditorUtility.SetDirty(p);
            return mesh;
        }

        static void ConfigureLighting(MeshFilter part,bool bake)
        {
            if (!part || !part.sharedMesh) return;
            var go = part.gameObject;
            var flags = GameObjectUtility.GetStaticEditorFlags(go);
            var next = bake ? flags | StaticEditorFlags.ContributeGI : flags & ~StaticEditorFlags.ContributeGI;
            if (flags != next)
            {
                Undo.RecordObject(go,Change);
                GameObjectUtility.SetStaticEditorFlags(go,next);
            }
            var renderer = part.GetComponent<MeshRenderer>();
            var receive = bake ? ReceiveGI.Lightmaps : ReceiveGI.LightProbes;
            if (renderer.receiveGI != receive)
            {
                Undo.RecordObject(renderer,Change);
                renderer.receiveGI = receive;
            }
        }

        static Material DefaultSurface => UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline
            ? UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline.defaultMaterial
            : AssetDatabase.GetBuiltinExtraResource<Material>("Default-Material.mat");

        static bool Excluded(string path) =>
            path.IndexOf("PolygonApocalypse", System.StringComparison.OrdinalIgnoreCase) >= 0;

        Material Surface(string label, Material value)
        {
            var rect = GetControlRect();
            var e = Event.current;
            if ((e.type == EventType.DragUpdated || e.type == EventType.DragPerform) &&
                rect.Contains(e.mousePosition) && DragAndDrop.objectReferences.Length == 1 &&
                DragAndDrop.objectReferences[0] is Texture2D texture)
            {
                DragAndDrop.visualMode = DragAndDropVisualMode.Copy;
                bool drop = e.type == EventType.DragPerform;
                e.Use();
                if (!drop) return value;
                DragAndDrop.AcceptDrag();
                var source = AssetDatabase.GetAssetPath(texture);
                if (string.IsNullOrEmpty(source) || Excluded(source))
                {
                    warning = "Выберите текстуру проекта из разрешённой папки.";
                    return value;
                }
                string path = EditorUtility.SaveFilePanelInProject("Сохранить материал стены",
                    texture.name, "mat", "Выберите папку материала");
                if (string.IsNullOrEmpty(path) || Excluded(path)) return value;
                var material = new Material(DefaultSurface) { mainTexture = texture };
                AssetDatabase.CreateAsset(material, AssetDatabase.GenerateUniqueAssetPath(path));
                GUI.changed = true;
                return material;
            }
            var next = (Material)EditorGUI.ObjectField(rect, label, value, typeof(Material), false);
            if (next && next != value && System.Array.Exists(
                AssetDatabase.GetDependencies(AssetDatabase.GetAssetPath(next), true), Excluded))
            {
                EditorUtility.DisplayDialog("Building Builder", "Материал содержит запрещённые зависимости.", "OK");
                return value;
            }
            return next;
        }

        static float Metres(string label, float value)
        {
            float result = DelayedFloatField(label, value);
            return float.IsFinite(result) ? result : value;
        }

        static float Length(BuildingPlan.Wall w) => w.Curved ? new Curve(w).length : Vector2.Distance(w.start,w.finish);
        static string Name(BuildingPlan p, int i) => p.freeform
            ? $"{i+1}   {(p.walls[i].partition ? "Перегородка" : "Стена")}   {(p.walls[i].circle ? "Круг " : p.walls[i].Curved ? "Дуга " : "")}{Length(p.walls[i]):0.##} м"
            : i switch
        {
            0 => "1   Север  +Z", 1 => "2   Восток  +X", 2 => "3   Юг  −Z", 3 => "4   Запад  −X",
            _ => $"{i+1}   Перегородка вдоль {(p.walls[i].alongZ ? "Z" : "X")}"
        };

        bool Editable => !EditorApplication.isPlayingOrWillChangePlaymode &&
            !EditorUtility.IsPersistent(Plan) && !PrefabUtility.IsPartOfPrefabInstance(Plan) &&
            UnityEditor.SceneManagement.PrefabStageUtility.GetCurrentPrefabStage() == null;

        public override void OnInspectorGUI()
        {
            var p = Plan;
            if (!Editable)
            {
                HelpBox("Редактирование доступно для отдельного объекта сцены в Edit Mode.", MessageType.Info);
                return;
            }
            if (SplatMapPainterWindow.HasOpenMapUnder(p.transform))
            {
                HelpBox("Открыта карта Splat Map Painter. Нажмите Close Map для возврата к редактированию здания.", MessageType.Info);
                return;
            }
            if (p.walls.Count > 0)
            {
                LabelField("Splat Map Painter",EditorStyles.boldLabel);
                using (new HorizontalScope())
                {
                    PaintPart(p.GetComponent<MeshFilter>(),"Стены");
                    if (p.floorPart) PaintPart(p.floorPart,"Пол");
                    if (p.roofPart) PaintPart(p.roofPart,"Крыша");
                }
            }
            if (p.transform.lossyScale != Vector3.one)
                HelpBox("Для размеров в метрах установите масштаб 1 по всем осям.", MessageType.Warning);

            DrawingControls(p);
            if (p.roofPart) RoofVisibilityControls(p);
            index = Mathf.Clamp(index, 0, Mathf.Max(0,p.walls.Count - 1));
            var labels = new string[p.walls.Count];
            for (int i = 0; i < labels.Length; i++) labels[i] = Name(p, i);
            if (labels.Length > 0) index = Popup("Активная стена", index, labels);
            if (GUI.changed) SceneView.RepaintAll();

            var before = JsonUtility.ToJson(p);
            Undo.RecordObject(p, Change);
            EditorGUI.BeginChangeCheck();
            LabelField("Габариты в метрах", EditorStyles.boldLabel);
            if (!p.freeform)
            {
                p.width = Metres("Ширина X", p.width);
                p.depth = Metres("Глубина Z", p.depth);
            }
            p.height = Metres("Высота", p.height);
            p.thickness = Metres("Толщина стен", p.thickness);
            Space();
            LabelField("Отделка здания", EditorStyles.boldLabel);
            p.outside = Surface("Фасад", p.outside);
            p.inside = Surface("Интерьер", p.inside);
            p.cap = Surface("Верхний срез", p.cap);
            p.reveal = Surface("Откосы", p.reveal);
            p.tile = Metres("Метров на повтор", p.tile);
            Space();
            LabelField("Замкнутый контур", EditorStyles.boldLabel);
            p.bakeLighting = Toggle(new GUIContent("Запекать освещение",
                "Contribute GI и Lightmaps для стен, пола, крыши и отделки. Стекло исключено."),p.bakeLighting);
            p.createFloor = Toggle("Создавать пол", p.createFloor);
            if (p.createFloor) p.floor = Surface("Пол", p.floor);
            p.createRoof = Toggle("Создавать крышу", p.createRoof);
            if (p.createRoof) RoofSettings(p);
            if (p.freeform && !p.floorPart && !p.roofPart && (p.createFloor || p.createRoof))
                HelpBox("Замкните контур в режиме «Стены». На готовом плане нажмите «Пересобрать». Перегородки не замыкают контур.", MessageType.Info);
            if (p.roofPart && p.createRoof)
            {
                var visibility = SceneVisibilityManager.instance;
                var roof = p.roofPart.gameObject;
                bool hidden = visibility.IsHidden(roof);
                if (GUILayout.Button(hidden ? "Показать крышу в Scene" : "Скрыть крышу в Scene"))
                {
                    if (hidden) visibility.Show(roof, false);
                    else visibility.Hide(roof, false);
                }
            }

            TrimSettings(p);
            Space();
            if (!p.freeform)
            using (new HorizontalScope())
            {
                if (GUILayout.Button("+ Перегородка X")) Partition(false);
                if (GUILayout.Button("+ Перегородка Z")) Partition(true);
            }
            if (p.walls.Count > 0) EditWall(p);
            if (GUILayout.Button("Пересобрать")) GUI.changed = true;
            if (EditorGUI.EndChangeCheck()) Apply(before);
            if (warning != null) HelpBox(warning, MessageType.Warning);
            HelpBox("В Scene выберите стену по точке. Жёлтые маркеры двигают проём и его края. Перетащите материал или текстуру на поле отделки. Пустые поля стены наследуют отделку здания.", MessageType.Info);
            LabelField($"Стены    Коллайдеры  {p.generated.Count + (p.wallMesh ? 1 : 0)}     Материалы  {p.GetComponent<MeshRenderer>().sharedMaterials.Length}");
        }

        static readonly string[] RoofNames = { "Плоская", "Плоская с парапетом", "Односкатная", "Двускатная", "Вальмовая" };

        bool showVisibility;

        void RoofVisibilityControls(BuildingPlan p)
        {
            showVisibility = Foldout(showVisibility,"Скрытие крыши в игре",true);
            if (!showVisibility) return;
            var view = p.GetComponent<BunkerRoofView>();
            if (!view || !view.HasBuildingRoof)
            {
                if (GUILayout.Button("Настроить по контуру здания")) SyncRoofVisibility(p,true);
                return;
            }
            using var panel = new VerticalScope(EditorStyles.helpBox);
            using var so = new SerializedObject(view);
            PropertyField(so.FindProperty("m_Enabled"),new GUIContent("Скрывать крышу"));
            var detection = so.FindProperty("_detection");
            PropertyField(detection);
            if (detection.enumValueIndex != (int)BunkerRoofView.Detection.Outline)
            {
                PropertyField(so.FindProperty("_localZones"),true);
                if (detection.enumValueIndex == 0 && so.FindProperty("_localZones").arraySize == 0)
                    HelpBox("Добавьте ручную зону или выберите определение по контуру.",MessageType.Warning);
            }
            PropertyField(so.FindProperty("_fadeSeconds"),new GUIContent("Переход, с"));
            PropertyField(so.FindProperty("_exitMargin"),new GUIContent("Запас выхода, м"));
            var extras = so.FindProperty("_roof");
            PropertyField(extras,new GUIContent("Скрывать вместе с крышей"),true);
            var root = (GameObject)ObjectField("Добавить объект",null,typeof(GameObject),true);
            if (root && root.scene == p.gameObject.scene && !p.transform.IsChildOf(root.transform))
            {
                foreach (var r in root.GetComponentsInChildren<Renderer>(true))
                {
                    var other = r.GetComponentInParent<BuildingPlan>();
                    if (view.Owns(r) || r.GetComponent<SurfaceDecalBatch>() || (other && other != p)) continue;
                    int i = extras.arraySize++;
                    extras.GetArrayElementAtIndex(i).objectReferenceValue = r;
                }
            }
            HelpBox("Перетащите объект в поле выше, чтобы добавить все его рендереры. Саму крышу Builder подключает автоматически.",MessageType.None);
            if (so.ApplyModifiedProperties())
            {
                SyncRoofDecals(p,view);
                SceneView.RepaintAll();
            }
        }

        void RoofSettings(BuildingPlan p)
        {
            using var panel = new VerticalScope(EditorStyles.helpBox);
            p.roofShape = (BuildingPlan.RoofShape)Popup("Тип крыши", (int)p.roofShape,RoofNames);
            p.roof = Surface("Кровля",p.roof);
            if (p.roofShape == BuildingPlan.RoofShape.Flat) return;
            p.roofThickness = Mathf.Clamp(Metres("Толщина кровли, м",p.roofThickness),.025f,1f);
            if (p.roofShape == BuildingPlan.RoofShape.Parapet)
                p.parapetHeight = Mathf.Clamp(Metres("Высота парапета, м",p.parapetHeight),.05f,3f);
            else
            {
                p.roofPitch = Slider("Уклон, °",p.roofPitch,3,65);
                p.roofOverhang = Mathf.Clamp(Metres("Свес, м",p.roofOverhang),0,3);
                if (p.roofShape == BuildingPlan.RoofShape.Shed)
                {
                    int direction = Popup("Подъём к",(p.roofAlongX ? 2 : 0)+(p.roofReverse ? 1 : 0),
                        new[] { "+Z", "−Z", "+X", "−X" });
                    p.roofAlongX = direction >= 2;
                    p.roofReverse = direction % 2 == 1;
                }
                if (p.roofShape == BuildingPlan.RoofShape.Gable)
                    p.roofAlongX = Popup("Конёк вдоль",p.roofAlongX ? 1 : 0,new[] { "X", "Z" }) == 1;
                if (p.roofShape != BuildingPlan.RoofShape.Hip)
                    p.roofEnd = Surface("Фронтоны",p.roofEnd);
            }
            p.roofEdge = Surface("Торцы и подшивка",p.roofEdge);
            if (p.roofPart && p.roofPart.sharedMesh)
                LabelField($"Высота над стенами   {p.roofPart.sharedMesh.bounds.size.y:0.##} м",EditorStyles.miniLabel);
        }

        void PaintPart(MeshFilter part, string label)
        {
            if (!GUILayout.Button(label)) return;
            if (!part.sharedMesh || !part.sharedMesh.HasVertexAttribute(UnityEngine.Rendering.VertexAttribute.TexCoord4))
                Bake(Plan);
            if (part) SplatMapPainterWindow.OpenFor(part.GetComponent<MeshRenderer>());
            GUIUtility.ExitGUI();
        }

        void EditWall(BuildingPlan p)
        {
            var w = p.walls[index];
            LabelField(Name(p, index), EditorStyles.boldLabel);
            if (p.freeform)
            {
                w.partition = Toggle("Перегородка",w.partition);
                if (w.circle)
                {
                    var direction = w.finish-w.start;
                    w.start = Vector2Field("Центр (X, Z)",w.start);
                    float radius = Metres("Радиус, м",direction.magnitude);
                    w.finish = w.start+(radius > 0 && radius != direction.magnitude ? direction.normalized*radius : direction);
                }
                else
                {
                    w.start = Vector2Field("Начало (X, Z)",w.start);
                    w.finish = Vector2Field("Конец (X, Z)",w.finish);
                    w.bend = Metres("Изгиб, м",w.bend);
                }
                if (w.Curved) w.detail = IntPopup("Сегментов на круг",w.detail,DetailNames,Details);
            }
            else if (index >= 4) w.offset = Metres(w.alongZ ? "Позиция X" : "Позиция Z", w.offset);
            w.front = Surface(p.freeform ? "Слева по ходу" : index < 4 ? "Снаружи" : w.alongZ ? "Сторона +X" : "Сторона +Z", w.front);
            w.back = Surface(p.freeform ? "Справа по ходу" : index < 4 ? "Внутри" : w.alongZ ? "Сторона −X" : "Сторона −Z", w.back);
            using (new HorizontalScope())
            {
                if (GUILayout.Button("+ Дверь")) Insert(false);
                if (GUILayout.Button("+ Окно")) Insert(true);
            }
            for (int i = 0; i < w.openings.Count; i++)
            {
                var o = w.openings[i];
                using var panel = new VerticalScope(EditorStyles.helpBox);
                using (new HorizontalScope())
                {
                    LabelField($"{i+1}   {(o.IsWindow ? "Окно" : "Дверь")}", EditorStyles.boldLabel);
                    if (GUILayout.Button("Удалить", GUILayout.Width(75)))
                    {
                        w.openings.RemoveAt(i);
                        GUI.changed = true;
                        break;
                    }
                }
                o.center = Metres("От центра стены", o.center);
                o.width = Metres("Ширина", o.width);
                o.height = Metres("Высота", o.height);
                o.sill = Metres("От пола", o.sill);
                OpeningSettings(p,o);
            }
            if ((p.freeform || index >= 4) && GUILayout.Button(p.freeform ? "Удалить стену" : "Удалить перегородку"))
            {
                p.walls.RemoveAt(index);
                index = 0;
                GUI.changed = true;
            }
        }

        void Partition(bool z)
        {
            var p = Plan;
            var wall = new BuildingPlan.Wall { alongZ = z };
            p.walls.Add(wall);
            index = p.walls.Count - 1;
            FindSpace(v => wall.offset = v, (z ? p.width : p.depth)/2);
        }

        void Insert(bool window)
        {
            var o = new BuildingPlan.Opening { kind = window ? BuildingPlan.OpeningKind.Window : BuildingPlan.OpeningKind.Door };
            if (window) { o.sill = .9f; o.height = 1.3f; o.width = 1.5f; }
            Plan.walls[index].openings.Add(o);
            FindSpace(v => o.center = v, Plan.freeform ? Length(Plan.walls[index])/2 : new Strip(Plan,index).half);
        }

        void FindSpace(System.Action<float> place, float limit)
        {
            GUI.changed = true;
            for (int i = 0; i < 2000 && i * .1f < limit; i++)
            {
                place(i * .1f);
                if (BuildingGeometry.Validate(Plan) == null) return;
                place(-i * .1f);
                if (BuildingGeometry.Validate(Plan) == null) return;
            }
        }

        void Apply(string before, bool dragging = false)
        {
            warning = BuildingGeometry.Validate(Plan);
            if (warning != null) JsonUtility.FromJsonOverwrite(before, Plan);
            else if (dragging)
            {
                // Keep the pre-drag mesh intact for Undo and for duplicated buildings.
                int group = Undo.GetCurrentGroup();
                dragMesh = Bake(Plan, group == dragGroup ? dragMesh : null);
                dragGroup = group;
            }
            else Bake(Plan);
            SceneView.RepaintAll();
            Repaint();
        }

        void OnSceneGUI()
        {
            if (!Editable || SplatMapPainterWindow.HasOpenMapUnder(Plan.transform)) return;
            var p = Plan;
            index = Mathf.Clamp(index, 0, Mathf.Max(0,p.walls.Count - 1));
            if (p.freeform) SceneToolbar();
            using var scope = new Handles.DrawingScope(Color.cyan, p.transform.localToWorldMatrix);
            if (p.walls.Count > 0) Highlight(p);
            if (p.freeform && session.drawing)
            {
                DrawGrid(p);
                return;
            }
            if (p.walls.Count == 0) return;
            for (int i = 0; i < p.walls.Count; i++)
            {
                var strip = new BuildingGeometry.Strip(p, i);
                var point = strip.origin + Vector3.up * (p.height + .08f);
                if (p.freeform && p.walls[i].Curved)
                {
                    if (i == index) continue;
                    var curve = new Curve(p.walls[i]);
                    point = XZ(curve.At(curve.length/2))+Vector3.up*(p.height+.08f);
                }
                if (i == index)
                {
                    Handles.DrawAAPolyLine(4, point-strip.axis*strip.half, point+strip.axis*strip.half);
                    continue;
                }
                if (!p.freeform && i >= 4) point -= strip.axis * (strip.half * .75f);
                float size = HandleUtility.GetHandleSize(point)*.09f;
                if (Handles.Button(point, Quaternion.identity, size, size*1.4f, Handles.SphereHandleCap))
                {
                    index = i;
                    Repaint();
                    return;
                }
            }

            var s = new BuildingGeometry.Strip(p,index);
            var w = p.walls[index];
            var anchor = s.origin + Vector3.up*(p.height+.1f);
            if (p.freeform)
            {
                if (w.circle)
                {
                    var c = XZ(w.start)+Vector3.up*p.height;
                    EditorGUI.BeginChangeCheck();
                    var next = Handles.Slider2D(c,Vector3.up,Vector3.right,Vector3.forward,
                        HandleUtility.GetHandleSize(c)*.12f,Handles.SphereHandleCap,Vector2.zero);
                    if (EditorGUI.EndChangeCheck())
                    {
                        var before = JsonUtility.ToJson(p);
                        Undo.RecordObject(p,Change);
                        var delta = Snap(p,Planar(next),step,null,false)-w.start;
                        w.start += delta;
                        w.finish += delta;
                        Apply(before,true);
                    }
                    Drag(XZ(w.finish)+Vector3.up*p.height,s.axis,v =>
                        w.finish = w.start+(w.finish-w.start).normalized*Mathf.Max(.1f,2*s.half+v));
                }
                else
                {
                    Endpoint(w, true);
                    Endpoint(w, false);
                    if (w.Curved)
                        Drag(s.origin+s.normal*w.bend+Vector3.up*(p.height+.5f),s.normal,v => w.bend += v);
                }
            }
            else if (index >= 4)
                Drag(anchor - s.axis * (s.half * .75f), s.normal, v => w.offset += v);
            for (int i = 0; i < w.openings.Count; i++)
            {
                var o = w.openings[i];
                var axis = s.axis;
                var center = anchor + axis*o.center;
                if (p.freeform && w.Curved)
                {
                    var curve = new Curve(w);
                    float x = curve.length/2+o.center;
                    float r = curve.HalfSpan(o,p.thickness);
                    center = XZ((curve.At(x-r)+curve.At(x+r))/2)+Vector3.up*(p.height+.1f);
                    axis = XZ(curve.Tangent(x));
                }
                var edge = axis*o.width/2;
                Handles.color = Color.yellow;
                Handles.DrawAAPolyLine(6, center-edge, center+edge);
                Handles.Label(center+Vector3.up*.25f, $"{i+1}   {o.width:0.##} × {o.height:0.##}");
                Drag(center, axis, v => o.center += v);
                Drag(center-edge, -axis, v => { o.width += v; o.center -= v/2; });
                Drag(center+edge, axis, v => { o.width += v; o.center += v/2; });
            }
        }

        void Drag(Vector3 point, Vector3 axis, System.Action<float> edit)
        {
            EditorGUI.BeginChangeCheck();
            var next = Handles.Slider(point, axis, HandleUtility.GetHandleSize(point)*.12f, Handles.CubeHandleCap, .1f);
            if (!EditorGUI.EndChangeCheck()) return;
            var before = JsonUtility.ToJson(Plan);
            Undo.RecordObject(Plan, Change);
            edit(Vector3.Dot(next-point, axis));
            Apply(before, true);
        }
    }
}
