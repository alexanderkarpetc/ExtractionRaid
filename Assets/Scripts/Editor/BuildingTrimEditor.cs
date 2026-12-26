using UnityEditor;
using UnityEngine;
using View;
using static UnityEditor.EditorGUILayout;

namespace LevelDesign
{
    public sealed partial class BuildingPlanEditor
    {
        const string TrimFolder = "Assets/Resources/Environment/Materials/WallMat/";
        static readonly string[] Suffixes = { "", "_PaintedWood", "_Metal", "_Damaged" };
        static Material TrimMaterial(BuildingPlan p, int sheet) =>
            sheet == 0 && p.trimMaterial ? p.trimMaterial : AssetDatabase.LoadAssetAtPath<Material>(
                TrimFolder+"M_OpeningTrim"+Suffixes[sheet]+".mat");

        static void UpdateTrim(BuildingPlan p, bool dragging)
        {
            var geometry = new BuildingTrim(p);
            Mesh Buffer(MeshFilter f) => dragging && f && f.transform.parent == p.transform ? f.sharedMesh : null;
            var trim = TrimObject(p,p.trimPart,geometry.Profiles(Buffer(p.trimPart)),geometry);
            var glass = TrimObject(p,p.glassPart,geometry.Glass(Buffer(p.glassPart)),null);
            Undo.RecordObject(p,Change);
            p.trimPart = trim;
            p.glassPart = glass;
        }

        static MeshFilter TrimObject(BuildingPlan p, MeshFilter part, Mesh mesh, BuildingTrim trim)
        {
            bool glass = trim == null;
            if (part && part.transform.parent != p.transform) part = null;
            if (!mesh)
            {
                if (part) Undo.DestroyObjectImmediate(part.gameObject);
                return null;
            }
            if (!part)
            {
                var go = new GameObject(glass ? "Window Glass" : "Opening Trim",typeof(MeshFilter),typeof(MeshRenderer));
                Undo.RegisterCreatedObjectUndo(go,Change);
                Undo.SetTransformParent(go.transform,p.transform,Change);
                part = go.GetComponent<MeshFilter>();
            }
            var renderer = part.GetComponent<MeshRenderer>();
            if (!renderer) renderer = Undo.AddComponent<MeshRenderer>(part.gameObject);
            Undo.RecordObjects(new Object[] { part.gameObject,part.transform,part,renderer },Change);
            part.gameObject.layer = p.gameObject.layer;
            part.transform.SetLocalPositionAndRotation(Vector3.zero,Quaternion.identity);
            part.transform.localScale = Vector3.one;
            part.sharedMesh = mesh;
            if (glass)
            {
                var mat = p.glassMaterial ? p.glassMaterial :
                    AssetDatabase.LoadAssetAtPath<Material>(TrimFolder+"M_OpeningGlass.mat");
                renderer.sharedMaterial = mat ? mat : DefaultSurface;
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            else
            {
                var materials = new Material[trim.Sheets.Count];
                for (int i = 0; i < materials.Length; i++)
                {
                    var mat = TrimMaterial(p,trim.Sheets[i]);
                    materials[i] = mat ? mat : DefaultSurface;
                }
                renderer.sharedMaterials = materials;
                var collider = part.GetComponent<MeshCollider>();
                if (p.trimCollisions)
                {
                    if (!collider) collider = Undo.AddComponent<MeshCollider>(part.gameObject);
                    Undo.RecordObject(collider,Change);
                    collider.sharedMesh = null;
                    collider.sharedMesh = mesh;
                }
                else if (collider) Undo.DestroyObjectImmediate(collider);
            }
            return part;
        }

        static readonly string[] Bands = {
            "Базовые/Дуб", "Базовые/Орех", "Базовые/Слоновая кость", "Базовые/Бирюза",
            "Базовые/Олива", "Базовые/Графит", "Базовые/Красный оксид", "Базовые/Резина",
            "Крашеное дерево/Голубое", "Крашеное дерево/Шалфей", "Крашеное дерево/Охра", "Крашеное дерево/Бордо",
            "Крашеное дерево/Тёмно-зелёное", "Крашеное дерево/Розовое", "Крашеное дерево/Морская волна", "Крашеное дерево/Песочное",
            "Металл/Оцинковка", "Металл/Белая эмаль", "Металл/Хаки", "Металл/Жёлтая эмаль",
            "Металл/Синяя эмаль", "Металл/Медь с патиной", "Металл/Латунь", "Металл/Чёрная сталь",
            "Повреждённые/Старая сталь", "Повреждённые/Дерево с трещинами", "Повреждённые/Гнилое дерево", "Повреждённые/Мох",
            "Повреждённые/Облезшая краска", "Повреждённые/Обугленное дерево", "Повреждённые/Ржавчина", "Повреждённые/Серое дерево"
        };
        static readonly string[] TrimModes = { "Как у здания", "Настроить", "Без отделки" };
        static readonly string[] Kinds = { "По высоте от пола", "Дверь", "Окно" };
        bool trimExpanded;
        static Texture SheetTexture(BuildingPlan p, int index)
        {
            var material = TrimMaterial(p,index);
            return material && (material.HasProperty("_Texture") || material.HasProperty("_BaseMap") ||
                material.HasProperty("_MainTex")) ? material.mainTexture : null;
        }
        int trimUVGroup = -1;

        sealed class BandPalette : PopupWindowContent
        {
            const int Column = 176, Row = 48, Header = 26;
            readonly Texture[] sheets = new Texture[Suffixes.Length];
            readonly int selected;
            readonly System.Action<BuildingPlan.Band> choose;
            readonly string[] titles = new string[Suffixes.Length];
            readonly string[] names = new string[Bands.Length];

            public BandPalette(BuildingPlan plan, int selected, System.Action<BuildingPlan.Band> choose)
            {
                this.selected = selected;
                this.choose = choose;
                for (int i = 0; i < sheets.Length; i++)
                {
                    sheets[i] = SheetTexture(plan,i);
                    titles[i] = Bands[i*8].Split('/')[0];
                }
                for (int i = 0; i < names.Length; i++)
                    names[i] = (i == selected ? "✓  " : "") + Bands[i].Split('/')[1];
            }

            public override Vector2 GetWindowSize() => new(Column*sheets.Length+8, Header+8*Row+6);
            public override void OnOpen() => editorWindow.wantsMouseMove = true;

            public override void OnGUI(Rect rect)
            {
                for (int col = 0; col < sheets.Length; col++)
                {
                    float x = 4+col*Column;
                    GUI.Label(new Rect(x+5,4,Column-10,20),titles[col],EditorStyles.boldLabel);
                    for (int row = 0; row < 8; row++)
                    {
                        int index = col*8+row;
                        var cell = new Rect(x,Header+row*Row,Column-2,Row-2);
                        bool hover = cell.Contains(Event.current.mousePosition);
                        if (index == selected || hover)
                            EditorGUI.DrawRect(cell,index == selected ? new Color(.18f,.52f,.85f,.55f) :
                                new Color(.5f,.5f,.5f,.35f));
                        var sample = new Rect(x+5,cell.y+4,cell.width-10,19);
                        var band = (BuildingPlan.Band)index;
                        if (sheets[col])
                            GUI.DrawTextureWithTexCoords(sample,sheets[col],BuildingTrim.BandPreview(band));
                        else GUI.Label(sample,"Нет текстуры",EditorStyles.miniLabel);
                        GUI.Label(new Rect(x+5,cell.y+24,cell.width-10,20),names[index]);
                        if (!GUI.Button(cell,GUIContent.none,GUIStyle.none)) continue;
                        editorWindow.Close();
                        if (index != selected) choose(band);
                        GUIUtility.ExitGUI();
                    }
                }
                if (Event.current.type == EventType.MouseMove) editorWindow.Repaint();
            }
        }

        void BandField(string label, BuildingPlan.Band band, System.Action<BuildingPlan.Band> set)
        {
            using var row = new HorizontalScope();
            int selected = (int)band;
            var button = EditorGUI.PrefixLabel(GetControlRect(),new GUIContent(label));
            var name = Bands[selected];
            var content = new GUIContent(name.Substring(name.IndexOf('/')+1),name);
            if (EditorGUI.DropdownButton(button,content,FocusType.Keyboard,EditorStyles.popup))
            {
                var plan = Plan;
                UnityEditor.PopupWindow.Show(button,new BandPalette(plan,selected,value =>
                {
                    if (!this || !plan || Plan != plan || !Editable) return;
                    var before = JsonUtility.ToJson(plan);
                    Undo.RecordObject(plan,Change);
                    set(value);
                    Apply(before);
                }));
            }
            var rect = GUILayoutUtility.GetRect(48,16,GUILayout.Width(48));
            var sheet = SheetTexture(Plan,selected/8);
            if (sheet)
            {
                float width = Mathf.Max(.005f,Plan.trimStyle.frameWidth-.01f);
                var sample = BuildingTrim.ProfileUV(Plan,(BuildingPlan.Band)selected,3*width,width);
                GUI.DrawTextureWithTexCoords(rect,sheet,sample);
            }
        }

        void TrimSettings(BuildingPlan p)
        {
            Space();
            // Changing the foldout alone must not rebuild meshes.
            bool changed = GUI.changed;
            trimExpanded = Foldout(trimExpanded,"Коробки, рамы и наличники",true);
            GUI.changed = changed;
            if (trimExpanded)
            {
                p.trimEnabled = Toggle("Отделка проёмов",p.trimEnabled);
                if (!p.trimEnabled) return;
                p.trimMaterial = Surface("Базовый Trim Sheet",p.trimMaterial);
                p.glassMaterial = Surface("Стекло",p.glassMaterial);
                p.trimCollisions = Toggle("Коллайдер профилей",p.trimCollisions);
            }
            if (!trimExpanded) return;
            var sheet = SheetTexture(p,0);
            HelpBox("Выбирайте отделку отдельно для каждой детали. Базовый Trim Sheet заменяет только группу «Базовые» (8 полос сверху вниз).",MessageType.Info);
            if (sheet && sheet.wrapModeU != TextureWrapMode.Repeat)
                HelpBox("У текстуры включите Wrap Mode U = Repeat.",MessageType.Warning);
            if (sheet && sheet.width != sheet.height)
                HelpBox("Для одинаковой плотности U и V нужен квадратный Trim Sheet.",MessageType.Warning);
            TrimUVSettings(p);
            EditStyle(p.trimStyle,true,true);
        }

        void TrimUVSettings(BuildingPlan p)
        {
            bool previous = GUI.changed;
            EditorGUI.BeginChangeCheck();
            LabelField("UV профилей",EditorStyles.boldLabel);
            p.trimRepeat = Mathf.Clamp(Metres("Базовый повтор, м",p.trimRepeat),.1f,20);
            bool locked = Toggle("Сохранять пропорции",p.trimKeepAspect);
            if (p.trimKeepAspect && !locked) p.trimScaleV = p.trimScaleU;
            p.trimKeepAspect = locked;
            p.trimScaleU = Mathf.Clamp(Metres("Масштаб U",p.trimScaleU),.05f,20);
            using (new EditorGUI.DisabledScope(locked))
            {
                float v = Metres("Масштаб V",locked ? p.trimScaleU : p.trimScaleV);
                if (!locked) p.trimScaleV = Mathf.Clamp(v,.05f,20);
            }
            p.trimOffsetU = Slider("Смещение U",p.trimOffsetU,-1f,1f);
            p.trimOffsetV = Slider("Смещение V",p.trimOffsetV,-1f,1f);
            p.trimRandomU = Toggle("Разброс по U",p.trimRandomU);
            if (GUILayout.Button("Сбросить UV профилей"))
            {
                p.trimRepeat = 1.6f;
                p.trimScaleU = p.trimScaleV = 1;
                p.trimOffsetU = p.trimOffsetV = 0;
                p.trimKeepAspect = true;
                p.trimRandomU = false;
                GUI.changed = true;
            }
            HelpBox("U вдоль профиля, V поперёк. Меньший масштаб укрупняет рисунок. Смещение V работает в пределах свободного места в полосе.",MessageType.Info);
            if (!EditorGUI.EndChangeCheck() || previous || !p.trimPart || p.trimPart.transform.parent != p.transform) return;
            // A UV drag must not rebuild the building, roof, glass or wall colliders.
            GUI.changed = previous;
            int group = Undo.GetCurrentGroup();
            var buffer = group == trimUVGroup && GUIUtility.hotControl != 0 ? p.trimPart.sharedMesh : null;
            var trim = new BuildingTrim(p);
            var mesh = trim.Profiles(buffer);
            // Keep the renderer and its optional collider on the same mesh.
            TrimObject(p,p.trimPart,mesh,trim);
            trimUVGroup = group;
            EditorUtility.SetDirty(p);
            SceneView.RepaintAll();
        }

        void EditStyle(BuildingPlan.TrimStyle style, bool doors, bool windows)
        {
            if (doors) BandField("Коробка двери",style.door,v => style.door = v);
            if (windows) BandField("Рама и перемычки",style.window,v => style.window = v);
            style.frameWidth = Mathf.Clamp(Metres("Ширина профиля, м",style.frameWidth),.015f,.25f);
            style.seal = Toggle("Уплотнитель",style.seal);
            style.front = Toggle("Наличник спереди",style.front);
            style.back = Toggle("Наличник сзади",style.back);
            if (style.front || style.back)
            {
                BandField("Наличники",style.casing,v => style.casing = v);
                style.casingWidth = Mathf.Clamp(Metres("Ширина наличника, м",style.casingWidth),.025f,.25f);
            }
            if (!windows) return;
            style.columns = IntSlider("Секции по ширине",style.columns,1,6);
            style.rows = IntSlider("Секции по высоте",style.rows,1,4);
            style.glass = Toggle("Остекление",style.glass);
            style.sill = Toggle("Подоконник",style.sill);
            if (!style.sill) return;
            BandField("Поверхность",style.stool,v => style.stool = v);
            style.sillProjection = Mathf.Clamp(Metres("Вылет с двух сторон, м",style.sillProjection),.015f,.4f);
        }

        void OpeningSettings(BuildingPlan p, BuildingPlan.Opening o)
        {
            o.kind = (BuildingPlan.OpeningKind)Popup("Тип", (int)o.kind,Kinds);
            if (!p.trimEnabled) return;
            var mode = (BuildingPlan.TrimMode)Popup("Отделка",(int)o.trimMode,TrimModes);
            if (mode == BuildingPlan.TrimMode.Custom && o.trimMode != mode)
                o.custom = JsonUtility.FromJson<BuildingPlan.TrimStyle>(JsonUtility.ToJson(p.trimStyle));
            o.trimMode = mode;
            if (mode == BuildingPlan.TrimMode.None) return;
            if (mode == BuildingPlan.TrimMode.Custom) EditStyle(o.custom,!o.IsWindow,o.IsWindow);
            if (o.IsWindow) return;
            var style = mode == BuildingPlan.TrimMode.Custom ? o.custom : p.trimStyle;
            float frame = BuildingTrim.Width(o,style);
            float inset = frame+(style.seal ? Mathf.Min(.012f,frame*.22f) : 0);
            LabelField($"Свободный проход   {o.width-2*inset:0.##} × {o.height-inset:0.##} м",EditorStyles.miniLabel);
        }
    }
}
