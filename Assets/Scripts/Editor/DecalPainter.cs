using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using View;
using Stamp = View.SurfaceDecalBatch.Stamp;
using Style = View.SurfaceDecalBatch.Style;
using Pack = View.SurfaceDecalBatch.Pack;

namespace LevelDesign
{
    public sealed class DecalPainter : EditorWindow
    {
        public const string AtlasPath = "Assets/Art/Decals/WearPrototype.png";
        public const string WearPath = "Assets/Art/Decals/ArchitecturalWear.png";
        public const string CombatPath = "Assets/Art/Decals/CombatTraces.png";
        public const string IndustrialPath = "Assets/Art/Decals/IndustrialMarkings.png";
        public const string GroundPath = "Assets/Art/Decals/GroundTraces.png";
        public const string SpillsPath = "Assets/Art/Decals/BloodAndSpills.png";
        static readonly string[] PackNames = { "Architectural Wear", "Combat Traces", "Industrial Markings", "Ground Traces", "Blood & Spills" };
        [SerializeField] Pack pack;
        static string PackPath(Pack value) => value switch
        {
            Pack.IndustrialMarkings => IndustrialPath,
            Pack.GroundTraces => GroundPath,
            Pack.BloodAndSpills => SpillsPath,
            Pack.CombatTraces => CombatPath,
            _ => WearPath
        };
        const string Change = "Paint surface decals";
        const float MinSize = .1f, MaxSize = 6f;
        static readonly string[] WearLabels = {
            "Трещина", "Разлом", "От угла", "Бетон",
            "Шелушение", "Краска", "Кирпич", "Кромка",
            "Ржавчина", "Потёки", "Протечка", "Налёт",
            "Грязь", "Сырость", "Брызги", "Потёртость"
        };
        static readonly string[] CombatLabels = {
            "Капли", "Всплеск", "Брызги", "Лужа",
            "Потёки", "Ладонь", "Мазок", "Подошва",
            "Засохшая", "Волочение", "Разводы", "Россыпь",
            "Очередь", "Пробоина", "Копоть", "Рикошет"
        };
        static readonly string[] IndustrialLabels = {
            "Прямо", "Поворот", "Развилка", "Шевроны",
            "Угол", "Стык", "Центр", "Границы",
            "Опасность", "Барьер", "Штриховка", "Запрет",
            "Радиация", "Напряжение", "Огонь", "Шестерня"
        };
        static readonly string[] GroundLabels = {
            "Занос", "Протектор", "Гусеница", "Разворот",
            "Ботинок", "Пыль", "Волочение", "Лапы",
            "Масло", "Бочка", "Антифриз", "Сажа",
            "Листья", "Бумага", "Стекло", "Крошка"
        };
        static readonly string[] SpillsLabels = {
            "Дуга", "Шина", "Пальцы", "У стены",
            "Швабра", "Засохшая", "Ручеёк", "Следы",
            "Вода", "Пена", "Кофе", "Нанос",
            "Топливо", "Нефть", "Химикаты", "Чернила"
        };
        Pack previewPack;
        [SerializeField] bool alphaBlend;
        Vector2 scroll;
        [SerializeField] MeshRenderer target;
        [SerializeField] float size = 1.5f, rotation, opacity = .88f, spacing = .65f;
        [SerializeField] float depth = .12f, maxAngle = 60f;
        [SerializeField] int tile;
        [SerializeField] Color tint = Color.white;
        bool paint, erase;
        int stroke = -1;
        Vector3? last;
        DecalGeometry geometry;
        Mesh cached;
        Texture2D atlas;
        Mesh previewMesh;
        Material previewMaterial, previewSource;
        Style previewStyle;
        Vector3? appliedAt;
        int rotationControl;
        Vector2 rotationAnchor;
        string message;

        [MenuItem("Tools/Level Design/Decal Painter")]
        public static void Open() => GetWindow<DecalPainter>("Decal Painter");

        void OnEnable()
        {
            minSize = new Vector2(400, 440);
            atlas = AssetDatabase.LoadAssetAtPath<Texture2D>(PackPath(pack));
            SceneView.beforeSceneGui += BeforeSceneGUI;
            SceneView.duringSceneGui += SceneGUI;
            Undo.undoRedoPerformed += ResetCache;
            SelectionChanged();
            Selection.selectionChanged += SelectionChanged;
        }

        void OnDisable()
        {
            EndStroke();
            if (previewMesh) DestroyImmediate(previewMesh);
            if (previewMaterial) DestroyImmediate(previewMaterial);
            SceneView.RepaintAll();
            SceneView.beforeSceneGui -= BeforeSceneGUI;
            SceneView.duringSceneGui -= SceneGUI;
            Undo.undoRedoPerformed -= ResetCache;
            Selection.selectionChanged -= SelectionChanged;
        }

        void ResetCache() { cached = null; geometry = null; appliedAt = null; Repaint(); }
        void SelectionChanged()
        {
            if (paint || !Selection.activeGameObject) return;
            var selected = Selection.activeGameObject.GetComponent<MeshRenderer>();
            if (!selected || selected.GetComponent<SurfaceDecalBatch>()) return;
            target = selected;
            ResetCache();
        }

        void OnGUI()
        {
            using var content = new EditorGUILayout.ScrollViewScope(scroll);
            scroll = content.scrollPosition;
            var selectedPack = (Pack)EditorGUILayout.Popup("Пак декалей",(int)pack,PackNames);
            if (selectedPack != pack)
            {
                EndStroke();
                pack = selectedPack;
                atlas = null;
                SelectTile(0);
            }
            var labels = pack switch
            {
                Pack.IndustrialMarkings => IndustrialLabels,
                Pack.GroundTraces => GroundLabels,
                Pack.BloodAndSpills => SpillsLabels,
                Pack.CombatTraces => CombatLabels,
                _ => WearLabels
            };
            if (!atlas)
            {
                atlas = AssetDatabase.LoadAssetAtPath<Texture2D>(PackPath(pack));
                if (!atlas) { paint = false; EditorGUILayout.HelpBox(PackPath(pack), MessageType.Warning); return; }
            }
            EditorGUI.BeginChangeCheck();
            target = (MeshRenderer)EditorGUILayout.ObjectField("Поверхность", target, typeof(MeshRenderer), true);
            if (EditorGUI.EndChangeCheck()) { EndStroke(); paint = false; ResetCache(); }
            for (int row = 0; row < 4; row++)
            using (new EditorGUILayout.HorizontalScope())
            for (int col = 0; col < 4; ++col)
            {
                int i = row*4 + col;
                using var column = new EditorGUILayout.VerticalScope();
                var rect = GUILayoutUtility.GetRect(72, 70, GUILayout.ExpandWidth(true));
                EditorGUI.DrawRect(rect, i == tile ? new Color(.75f,.86f,.91f) : Color.gray);
                GUI.DrawTextureWithTexCoords(new Rect(rect.center.x-35, rect.y, 70, 70),
                    atlas, new Rect(col*.25f,(3-row)*.25f,.25f,.25f));
                bool picked = GUI.Button(rect, GUIContent.none, GUIStyle.none);
                if (GUILayout.Button(labels[i]) || picked) SelectTile(i);
            }
            alphaBlend = GUILayout.Toolbar(alphaBlend ? 1 : 0, new[]{"Multiply", "Alpha Blend"}) == 1;
            size = EditorGUILayout.Slider("Размер, м", size, MinSize, MaxSize);
            EditorGUI.BeginChangeCheck();
            rotation = EditorGUILayout.Slider("Угол, °", rotation, -180, 180);
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("−90°")) rotation = Turn(rotation,-90);
                if (GUILayout.Button("Сброс 0°")) rotation = 0;
                if (GUILayout.Button("+90°")) rotation = Turn(rotation,90);
            }
            depth = EditorGUILayout.Slider(new GUIContent("Глубина, м","Допуск с каждой стороны от плоскости кисти"),depth,.001f,1f);
            maxAngle = EditorGUILayout.Slider(new GUIContent("Наклон граней, °","Допустимое отклонение от нормали под курсором"),maxAngle,1,89);
            if (EditorGUI.EndChangeCheck()) { appliedAt = null; SceneView.RepaintAll(); }
            opacity = EditorGUILayout.Slider("Непрозрачность", opacity, .05f, 1);
            spacing = EditorGUILayout.Slider("Шаг × размер", spacing, .1f, 2);
            tint = EditorGUILayout.ColorField("Оттенок", tint);
            if (!target || !target.gameObject.scene.IsValid() || target.GetComponent<SurfaceDecalBatch>() ||
                !target.TryGetComponent<MeshFilter>(out var filter) || !filter.sharedMesh ||
                EditorApplication.isPlayingOrWillChangePlaymode || UnityEditor.SceneManagement.PrefabStageUtility.GetCurrentPrefabStage() != null)
            {
                paint = false;
                EditorGUILayout.HelpBox("В Edit Mode выберите статическую поверхность с MeshRenderer в сцене.", MessageType.Info);
                return;
            }
            int mode = GUILayout.Toolbar(!paint ? 0 : erase ? 2 : 1, new[]{"Выбор","Кисть","Ластик"});
            paint = mode != 0;
            erase = mode == 2;
            EditorGUILayout.HelpBox("Ctrl + колесо — размер ±10 см.\nShift + колесо — 15° · Ctrl + Shift + колесо — 1°.\nShift + ЛКМ и движение влево/вправо — вращать на месте.\nЛКМ — нанести · Alt — камера · Esc — выйти · Ctrl+Z — отменить мазок.", MessageType.Info);
            var groups = Groups(target);
            int count = 0;
            foreach (var g in groups) count += g.stamps.Count;
            EditorGUILayout.LabelField($"Следов {count}    Групп {groups.Count}    {labels[tile]}");
            if (target.lightmapIndex >= 0 && target.lightmapIndex < 65534 && groups.Exists(g =>
                g.TryGetComponent<MeshFilter>(out var f) && f.sharedMesh &&
                !f.sharedMesh.HasVertexAttribute(VertexAttribute.TexCoord2)))
                EditorGUILayout.HelpBox("Для наследования запечённого света пересоберите следы этой поверхности.",MessageType.Info);
            bool rebuild = GUILayout.Button("Пересобрать выбранную поверхность");
            bool project = count > 0 && GUILayout.Button("Применить глубину и наклон ко всем следам поверхности");
            if (rebuild || project)
            {
                ResetCache();
                message = null;
                var geo = new DecalGeometry(filter.sharedMesh);
                foreach (var g in groups)
                {
                    if (!Supported(target, g.slot, out _))
                    {
                        message = "Материал изменился. Проверьте привязку.";
                        continue;
                    }
                    SyncMaterial(g);
                    if (project)
                    {
                        Undo.RecordObject(g,Change);
                        for (int i = 0; i < g.stamps.Count; i++)
                        {
                            var mark = g.stamps[i];
                            mark.depth = depth;
                            mark.maxAngle = maxAngle;
                            g.stamps[i] = mark;
                        }
                    }
                    if (g.transform.parent != target.transform)
                    {
                        Undo.RecordObject(g.transform, Change);
                        g.transform.SetLocalPositionAndRotation(target.transform.localPosition,target.transform.localRotation);
                        g.transform.localScale = target.transform.localScale;
                    }
                    Rebuild(g, geo);
                }
            }
            if (!string.IsNullOrEmpty(message)) EditorGUILayout.HelpBox(message, MessageType.Warning);
        }

        void SelectTile(int index)
        {
            tile = index;
            tint = Color.white;
            erase = false;
            appliedAt = null;
            alphaBlend = pack switch
            {
                Pack.IndustrialMarkings => true,
                Pack.GroundTraces => index is 5 or 9 or 10 or 12 or 13 or 14 or 15,
                Pack.BloodAndSpills => index is 8 or 9 or 12 or 14 or 15,
                Pack.CombatTraces => index is not (8 or 10 or 14),
                _ => index is 3 or 4 or 5 or 6 or 7 or 11 or 15
            };
            SceneView.RepaintAll();
        }

        static Transform Parent(MeshRenderer r)
        {
            var p = r.GetComponentInParent<BuildingPlan>();
            if (p && (p.floorPart && p.floorPart.transform == r.transform || p.roofPart && p.roofPart.transform == r.transform))
                return p.transform;
            return r.transform;
        }

        static List<SurfaceDecalBatch> Groups(MeshRenderer r)
        {
            var result = new List<SurfaceDecalBatch>();
            foreach (Transform child in Parent(r))
                if (child.TryGetComponent<SurfaceDecalBatch>(out var g) && g.receiver == r) result.Add(g);
            return result;
        }

        static bool Supported(MeshRenderer r, int slot, out Material mat)
        {
            var materials = r.sharedMaterials;
            mat = slot >= 0 && slot < materials.Length ? materials[slot] : null;
            if (!mat || !r.enabled || r.forceRenderingOff || r.GetComponentInParent<LODGroup>() ||
                r.gameObject.layer == LayerMask.NameToLayer("NonXRay") || mat.renderQueue >= 2498 ||
                (mat.HasProperty("_ZWrite") && mat.GetFloat("_ZWrite") < .5f) ||
                mat.IsKeywordEnabled("_ALPHATEST_ON") || (mat.HasProperty("_UseOpacityMask") && mat.GetFloat("_UseOpacityMask") > .5f)) return false;
            return mat.shader.name is "ExtractShaders/EnvironmentPropDither" or "ExtractShaders/SplatRGBA"
                or "Universal Render Pipeline/Lit" or "Universal Render Pipeline/Simple Lit" or "Universal Render Pipeline/Unlit";
        }

        void EndStroke()
        {
            if (rotationControl != 0 && GUIUtility.hotControl == rotationControl) GUIUtility.hotControl = 0;
            rotationControl = 0;
            if (stroke >= 0) Undo.CollapseUndoOperations(stroke);
            stroke = -1; last = null;
        }

        public static float Turn(float angle, float delta) => Mathf.DeltaAngle(0, angle + delta);

        public static float WheelTurn(Event e)
        {
            if (e.type != EventType.ScrollWheel || !e.shift || e.alt) return 0;
            // Shift can remap a vertical wheel to horizontal scrolling.
            float scroll = e.delta.y != 0 ? e.delta.y : e.delta.x;
            return scroll == 0 ? 0 : -Mathf.Sign(scroll) * (e.control ? 1 : 15);
        }

        public static float WheelSize(float current, float scroll) =>
            scroll == 0 ? current : Mathf.Clamp(current - Mathf.Sign(scroll) * .1f, MinSize, MaxSize);

        void RefreshBrush(SceneView scene, Event e)
        {
            appliedAt = null;
            e.Use();
            Repaint();
            scene.Repaint();
        }

        void BeforeSceneGUI(SceneView scene)
        {
            var e = Event.current;
            if (!paint || erase || !target || e.type != EventType.ScrollWheel ||
                EditorApplication.isPlayingOrWillChangePlaymode ||
                UnityEditor.SceneManagement.PrefabStageUtility.GetCurrentPrefabStage() != null) return;
            if (e.control && !e.shift && !e.alt && e.delta.y != 0)
                size = WheelSize(size,e.delta.y);
            else
            {
                float delta = WheelTurn(e);
                if (delta == 0) return;
                rotation = Turn(rotation,delta);
            }
            RefreshBrush(scene,e);
        }

        void DrawPreview(Material source, Style style, int slot, Stamp stamp)
        {
            if (!previewMesh)
            {
                previewMesh = new Mesh { name = "Decal brush preview", hideFlags = HideFlags.HideAndDontSave };
                previewMesh.MarkDynamic();
            }
            if (!previewMaterial || previewSource != source || previewStyle != style || previewPack != pack ||
                !MatchesDither(source,previewMaterial))
            {
                if (previewMaterial) DestroyImmediate(previewMaterial);
                previewMaterial = MaterialFor(source,style,pack);
                previewPack = pack;
                previewMaterial.hideFlags = HideFlags.HideAndDontSave;
                previewSource = source;
                previewStyle = style;
            }
            var matrix = target.transform.localToWorldMatrix;
            geometry.BakePreview(previewMesh,slot,stamp,matrix);
            // DrawMeshNow has no renderer supplying Unity's per-draw lightmap binding.
            int index = target.lightmapIndex;
            var maps = style == Style.AlphaBlend && index >= 0 && index < 65534 &&
                previewMesh.HasVertexAttribute(VertexAttribute.TexCoord2) ? LightmapSettings.lightmaps : null;
            if (maps != null && index < maps.Length && maps[index]?.lightmapColor)
            {
                var data = maps[index];
                previewMaterial.EnableKeyword("_DECAL_PREVIEW_LM");
                previewMaterial.SetTexture("_PreviewMap",data.lightmapColor);
                previewMaterial.SetTexture("_PreviewDirection",data.lightmapDir);
                previewMaterial.SetFloat("_PreviewDirectional",data.lightmapDir ? 1 : 0);
                previewMaterial.SetTexture("_PreviewShadowMask",data.shadowMask ? data.shadowMask : Texture2D.whiteTexture);
                previewMaterial.SetVector("_PreviewST",target.lightmapScaleOffset);
            }
            else previewMaterial.DisableKeyword("_DECAL_PREVIEW_LM");
            if (previewMesh.vertexCount > 0 && previewMaterial.SetPass(0))
                Graphics.DrawMeshNow(previewMesh,matrix);
        }

        void SceneGUI(SceneView scene)
        {
            if (!paint || !target || !target.gameObject.scene.IsValid() || EditorApplication.isPlayingOrWillChangePlaymode) return;
            var e = Event.current;
            if (e.type == EventType.MouseUp || e.type == EventType.Ignore)
            {
                bool rotating = rotationControl != 0;
                EndStroke();
                if (rotating)
                {
                    if (e.type == EventType.MouseUp) e.Use();
                    scene.Repaint();
                    return;
                }
            }
            if (e.type == EventType.KeyDown && e.keyCode == KeyCode.Escape)
            {
                EndStroke(); paint = false; e.Use(); Repaint(); scene.Repaint(); return;
            }
            if (e.alt || !target.gameObject.activeInHierarchy || SceneVisibilityManager.instance.IsHidden(target.gameObject)
                || UnityEditor.SceneManagement.PrefabStageUtility.GetCurrentPrefabStage() != null) return;
            if (e.type == EventType.MouseMove || e.type == EventType.MouseLeaveWindow)
            {
                appliedAt = null;
                scene.Repaint();
            }
            if (e.type == EventType.Repaint && mouseOverWindow != scene) return;
            int control = GUIUtility.GetControlID(FocusType.Passive);
            HandleUtility.AddDefaultControl(control);
            if (rotationControl != 0 && GUIUtility.hotControl != rotationControl) rotationControl = 0;
            if (rotationControl != 0 && e.type == EventType.MouseDrag)
            {
                rotation = Turn(rotation,-e.delta.x * (e.control ? .1f : 1f));
                RefreshBrush(scene,e);
                return;
            }
            var mesh = target.GetComponent<MeshFilter>()?.sharedMesh;
            if (!mesh) return;
            if (e.type == EventType.Layout) return;
            if (cached != mesh || geometry == null) { geometry = new DecalGeometry(mesh); cached = mesh; }
            var ray = HandleUtility.GUIPointToWorldRay(rotationControl != 0 ? rotationAnchor : e.mousePosition);
            var local = target.transform.worldToLocalMatrix;
            if (!geometry.Hit(ray,local,out int slot,out var p,out var n)) return;
            bool ok = Supported(target,slot,out var mat);
            if (ok && !erase && e.type == EventType.MouseDown && e.button == 0 && e.shift)
            {
                EndStroke();
                rotationAnchor = e.mousePosition;
                GUIUtility.hotControl = rotationControl = control;
                appliedAt = null;
                e.Use();
                scene.Repaint();
                return;
            }
            var up = Vector3.ProjectOnPlane(Mathf.Abs(n.y) > .97f ? Vector3.forward : Vector3.up,n).normalized;
            up = Quaternion.AngleAxis(rotation,n)*up;
            var right = Vector3.Cross(up,n);
            if (local.determinant < 0) right = -right;
            var a = up * (size*.5f); var b = right * (size*.5f);
            var color = QualitySettings.activeColorSpace == ColorSpace.Linear ? tint.linear : tint;
            color.a = opacity;
            var stamp = new Stamp { point = local.MultiplyPoint3x4(p), right = local.MultiplyVector(right*size),
                up = local.MultiplyVector(up*size), tile = tile, tint = color, depth = depth, maxAngle = maxAngle };
            var style = alphaBlend ? Style.AlphaBlend : Style.Multiply;
            // Don't composite the same translucent mark twice immediately after a click.
            if (e.type == EventType.Repaint && ok && !erase && stroke < 0 &&
                (!appliedAt.HasValue || appliedAt.Value != p))
                DrawPreview(mat,style,slot,stamp);
            using (new Handles.DrawingScope(!ok || erase ? Color.red : Color.cyan))
            {
                Handles.DrawAAPolyLine(2,p+a+b,p+a-b,p-a-b,p-a+b,p+a+b);
                if (ok && !erase)
                {
                    Handles.DrawAAPolyLine(3,p+a-b*.14f,p+a*1.2f,p+a+b*.14f);
                }
                Handles.Label(p-a*1.1f, ok ? $"{size:0.##} м · {rotation:0.#}° · {slot} · {mat.name}" : "Неподдерживаемая поверхность");
            }
            if (!ok || e.button != 0 || (e.type != EventType.MouseDown && e.type != EventType.MouseDrag)) return;
            if (e.type == EventType.MouseDown)
            {
                EndStroke(); Undo.IncrementCurrentGroup(); stroke = Undo.GetCurrentGroup();
                Undo.SetCurrentGroupName(Change);
            }
            e.Use();
            if (stroke < 0 || last.HasValue && Vector3.Distance(last.Value,p) < size*spacing) return;
            last = p;
            message = ApplyStamp(target,geometry,slot,stamp,erase,style: style,pack: pack);
            if (!erase && message == null) appliedAt = p;
            Repaint(); scene.Repaint();
        }

        static readonly string[] DitherKeys = { "Dither","_Dither","_DitherEnabled","_ZoneDitherEnabled",
            "_DitherPatternScale","_DitherTextureEnabled","_DitherSoftness" };

        static bool MatchesDither(Material source, Material decal)
        {
            if (!decal || decal.shader.name != "ExtractionRaid/Surface Decal") return false;
            if (source.shader.name != "ExtractShaders/EnvironmentPropDither")
                return decal.GetFloat("_DitherEnabled") == 0;
            foreach (var key in DitherKeys)
                if (source.GetFloat(key) != decal.GetFloat(key)) return false;
            const string mask = "_DitherTexture";
            return source.GetFloat("_DitherTextureEnabled") <= .5f ||
                (source.GetTexture(mask) == decal.GetTexture(mask) &&
                 source.GetTextureOffset(mask) == decal.GetTextureOffset(mask) &&
                 source.GetTextureScale(mask) == decal.GetTextureScale(mask));
        }

        // Only change references. Other walls can still be using the old material.
        public static bool SyncMaterial(SurfaceDecalBatch group,
            System.Func<Material,Style,Pack,Material> resolve = null)
        {
            if (!group.receiver || !Supported(group.receiver,group.slot,out var source) ||
                !group.TryGetComponent<MeshRenderer>(out var renderer)) return false;
            bool rebind = group.source != source;
            bool replace = !MatchesDither(source,renderer.sharedMaterial);
            if (!rebind && !replace) return false;
            if (replace)
            {
                var next = (resolve ?? Shared)(source,group.style,group.pack);
                if (next == renderer.sharedMaterial) return false;
                renderer.sharedMaterial = next;
                PrefabUtility.RecordPrefabInstancePropertyModifications(renderer);
            }
            if (rebind)
            {
                group.source = source;
                PrefabUtility.RecordPrefabInstancePropertyModifications(group);
            }
            return true;
        }

        public static Material MaterialFor(Material source, Style style = Style.Prototype, Pack pack = Pack.ArchitecturalWear)
        {
            var mat = new Material(Shader.Find("ExtractionRaid/Surface Decal"));
            mat.mainTexture = AssetDatabase.LoadAssetAtPath<Texture2D>(style == Style.Prototype ? AtlasPath : PackPath(pack));
            if (style == Style.AlphaBlend)
            {
                mat.SetFloat("_SrcBlend",(float)BlendMode.SrcAlpha);
                mat.SetFloat("_DstBlend",(float)BlendMode.OneMinusSrcAlpha);
                mat.SetFloat("_AlphaBlend",1);
                mat.renderQueue = 2499;
            }
            if (source.shader.name == "ExtractShaders/EnvironmentPropDither")
            {
                foreach (var key in DitherKeys)
                    mat.SetFloat(key, source.GetFloat(key));
                if (source.GetFloat("_DitherTextureEnabled") > .5f)
                {
                    mat.SetTexture("_DitherTexture",source.GetTexture("_DitherTexture"));
                    mat.SetTextureOffset("_DitherTexture",source.GetTextureOffset("_DitherTexture"));
                    mat.SetTextureScale("_DitherTexture",source.GetTextureScale("_DitherTexture"));
                }
            }
            return mat;
        }

        static Material Shared(Material source, Style style, Pack pack)
        {
            var m = MaterialFor(source,style,pack);
            string prefix = pack == Pack.ArchitecturalWear ? "Wear" : pack.ToString();
            string path = $"Assets/Art/Decals/{prefix}_{style}_{m.ComputeCRC():x8}.mat";
            var old = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (old) { DestroyImmediate(m); return old; }
            AssetDatabase.CreateAsset(m,path);
            return m;
        }

        static BunkerRoofView Owner(MeshRenderer r)
        {
            foreach (var root in r.gameObject.scene.GetRootGameObjects())
            foreach (var roof in root.GetComponentsInChildren<BunkerRoofView>(true))
                if (roof.Owns(r)) return roof;
            return null;
        }

        static void RoofLink(BunkerRoofView roof, Renderer r, bool add)
        {
            if (!roof) return;
            using var so = new SerializedObject(roof);
            var list = so.FindProperty("_decalRenderers");
            for (int i=list.arraySize-1;i>=0;i--)
            {
                var item = list.GetArrayElementAtIndex(i);
                if (item.objectReferenceValue && item.objectReferenceValue != r) continue;
                item.objectReferenceValue = null;
                list.DeleteArrayElementAtIndex(i);
            }
            if (add)
            {
                int index = list.arraySize;
                list.arraySize = index + 1;
                list.GetArrayElementAtIndex(index).objectReferenceValue = r;
            }
            so.ApplyModifiedProperties();
        }

        public static string ApplyStamp(MeshRenderer r, DecalGeometry geo, int slot, Stamp stamp, bool remove,
            Material previewMaterial = null, Style style = Style.Prototype, Pack pack = Pack.ArchitecturalWear)
        {
            if (!Supported(r,slot,out var mat)) return "Нужен непрозрачный статический материал без LOD.";
            var cell = DecalGeometry.Cell(r.transform.TransformPoint(stamp.point));
            SurfaceDecalBatch batch = null;
            foreach (var g in Groups(r))
            {
                if (g.slot != slot) continue;
                if (remove)
                {
                    Undo.RecordObject(g,Change);
                    var normalMatrix = r.transform.worldToLocalMatrix.transpose;
                    var n = normalMatrix.MultiplyVector(Vector3.Cross(stamp.right,stamp.up)).normalized;
                    int removed = g.stamps.RemoveAll(s => {
                        var v = r.transform.TransformVector(s.point-stamp.point);
                        var other = normalMatrix.MultiplyVector(Vector3.Cross(s.right,s.up)).normalized;
                        return Vector3.Dot(n,other) > 0 && Mathf.Abs(Vector3.Dot(n,v)) <= Mathf.Max(.002f,stamp.depth) &&
                            v.magnitude < r.transform.TransformVector(stamp.right).magnitude*.5f;
                    });
                    if (removed == 0) continue;
                    if (g.stamps.Count == 0)
                    {
                        RoofLink(Owner(r), g.GetComponent<Renderer>(),false);
                        Undo.DestroyObjectImmediate(g.gameObject);
                    }
                    else Rebuild(g,geo);
                }
                else if (g.cell == cell && g.source == mat && g.style == style && g.pack == pack) batch = g;
            }
            if (remove) return null;
            if (!batch)
            {
                var roof = Owner(r);
                if (roof && System.Array.Exists(r.GetComponentsInParent<Transform>(), t => t.CompareTag("CameraHide"))) return "Конфликт CameraHide и крыши";
                var parent = Parent(r);
                if (parent != r.transform && r.CompareTag("CameraHide")) return "CameraHide на генерируемой части здания";
                var shared = previewMaterial ? previewMaterial : Shared(mat,style,pack);
                var go = new GameObject($"Decals {r.name} · {slot} · {cell}",typeof(MeshFilter),typeof(MeshRenderer),typeof(SurfaceDecalBatch));
                go.layer = r.gameObject.layer;
                go.transform.SetParent(parent,false);
                if (parent != r.transform)
                {
                    go.transform.SetLocalPositionAndRotation(r.transform.localPosition,r.transform.localRotation);
                    go.transform.localScale = r.transform.localScale;
                }
                batch = go.GetComponent<SurfaceDecalBatch>();
                batch.style = style;
                batch.pack = pack;
                batch.receiver = r; batch.source = mat; batch.cell = cell; batch.slot = slot;
                var renderer = go.GetComponent<MeshRenderer>();
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.receiveShadows = false;
                renderer.sharedMaterial = shared;
                Undo.RegisterCreatedObjectUndo(go,Change);
                RoofLink(roof,renderer,true);
            }
            Undo.RecordObject(batch,Change);
            batch.stamps.Add(stamp);
            Rebuild(batch,geo);
            return null;
        }

        internal static void Rebuild(SurfaceDecalBatch batch, DecalGeometry geo)
        {
            var filter = batch.GetComponent<MeshFilter>();
            // A duplicate may reference the same mesh. Replace the reference instead of
            // changing the original in-place or deleting another receiver's geometry.
            var mesh = new Mesh { name = batch.name };
            // The front-facing brush frame points left when viewed from outside.
            // Keep the original UV convention for existing prototype stamps.
            var matrix = batch.receiver.transform.localToWorldMatrix;
            geo.Bake(mesh, batch.slot, batch.stamps,
                batch.style != Style.Prototype && matrix.determinant > 0,matrix);
            Undo.RegisterCreatedObjectUndo(mesh, Change);
            Undo.RecordObject(filter, Change);
            filter.sharedMesh = mesh;
            batch.SyncLightmap();
        }
    }
}
