using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace LevelDesign.Editor
{
    public sealed class PipeBuilderWindow : EditorWindow
    {
        static readonly string[] Labels = { "Прямая", "Отвод 90°", "Отвод 45°", "Тройник", "Муфта", "Крепление", "Ввод в стену", "Вентиль" };
        static readonly Color Active = new Color(1f,.69f,.16f);
        static readonly Color Open = new Color(.18f,.92f,.82f);
        [SerializeField] int kind, inlet, outlet = -1, roll, count = 1;
        [SerializeField] bool preview = true;
        [SerializeField] bool colliders = true;
        [SerializeField] float diameter = PipeAssembly.BaseDiameter;
        PipeAssembly kit;
        List<PipeAssembly.Port> all = new List<PipeAssembly.Port>();
        readonly Dictionary<Vector3Int,List<int>> cells = new Dictionary<Vector3Int,List<int>>();
        readonly List<Vector3> points = new List<Vector3>();
        readonly List<bool> occupied = new List<bool>();
        Transform selected;
        bool dirty;
        Vector2 scroll;
        readonly Dictionary<Mesh, Vector3[]> lines = new Dictionary<Mesh, Vector3[]>();

        [MenuItem("Tools/Level Design/Pipe Builder")]
        public static void OpenWindow() => GetWindow<PipeBuilderWindow>("Pipe Builder");

        void OnEnable()
        {
            minSize = new Vector2(340, 370);
            kit = new PipeAssembly();
            dirty = true;
            SceneView.duringSceneGui += SceneGUI;
            Undo.undoRedoPerformed += Invalidate;
            EditorApplication.hierarchyChanged += Invalidate;
        }

        void OnDisable()
        {
            SceneView.duringSceneGui -= SceneGUI;
            Undo.undoRedoPerformed -= Invalidate;
            EditorApplication.hierarchyChanged -= Invalidate;
            SceneView.RepaintAll();
        }

        void OnProjectChange() { kit = new PipeAssembly(); lines.Clear(); Invalidate(); }
        void OnSelectionChange() => Invalidate();
        void Invalidate() { dirty = true; RefreshViews(); }
        void RefreshViews() { Repaint(); SceneView.RepaintAll(); }
        static bool Editing => !EditorApplication.isPlayingOrWillChangePlaymode &&
            !EditorApplication.isCompiling && PrefabStageUtility.GetCurrentPrefabStage() == null;
        void Sync()
        {
            if (!dirty) return;
            dirty = false;
            var next = kit.Module(Selection.activeTransform);
            if (next != selected) outlet = -1;
            selected = next;
            points.Clear();
            all = selected ? kit.Scan(selected.gameObject.scene) : new List<PipeAssembly.Port>();
        }

        // Index nearby outlets once per redraw, including adjacent cells at a bin boundary.
        void IndexPorts()
        {
            if (points.Count == all.Count)
            {
                int n = 0;
                while (n < all.Count && all[n].Root && points[n] == all[n].Position) ++n;
                if (n == all.Count) return;
            }
            cells.Clear();
            points.Clear();
            occupied.Clear();
            for (int i = 0; i < all.Count; i++)
            {
                var p = all[i];
                var pos = p.Root ? p.Position : Vector3.zero;
                points.Add(pos);
                occupied.Add(!p.Root);
                if (!p.Root) continue;
                var cell = Vector3Int.FloorToInt(pos * 100);
                for(int x=-1;x<=1;x++)
                for(int y=-1;y<=1;y++)
                for(int z=-1;z<=1;z++)
                {
                    if (!cells.TryGetValue(cell + new Vector3Int(x,y,z),out var nearby)) continue;
                    foreach(int j in nearby)
                    {
                        if (p.Root != all[j].Root && (pos-points[j]).sqrMagnitude <= PipeAssembly.ToleranceSquared)
                            occupied[i] = occupied[j] = true;
                    }
                }
                if (!cells.TryGetValue(cell,out var local)) cells[cell] = local = new List<int>();
                local.Add(i);
            }
        }

        List<PipeAssembly.Port> Available()
        {
            var free = all.Where(p => p.Root && p.Root == selected && PipeAssembly.Free(p, all)).ToList();
            if (!free.Any(p => p.Index == outlet))
                outlet = free.Count == 0 ? -1 : free[free.Count - 1].Index;
            return free;
        }

        List<PipeAssembly.Port> Inputs()
        {
            var result = PipeAssembly.Ports(kit.Assets[kind].transform, kind == 0);
            inlet = Mathf.Clamp(inlet, 0, Mathf.Max(0, result.Count - 1));
            return result;
        }

        void SelectPort(PipeAssembly.Port port)
        {
            Selection.activeGameObject = port.Root.gameObject;
            selected = port.Root;
            outlet = port.Index;
            RefreshViews();
        }

        void BeginLine()
        {
            var view = SceneView.lastActiveSceneView;
            var center = view ? view.pivot : Vector3.zero;
            Undo.IncrementCurrentGroup();
            int group = Undo.GetCurrentGroup();
            var parent = new GameObject("Pipeline");
            parent.transform.position = center;
            Undo.RegisterCreatedObjectUndo(parent,"Start pipeline");
            var first = PipeAssembly.Place(kit.Assets[kind], SceneManager.GetActiveScene(), parent.transform,
                new Pose(center, Quaternion.identity), diameter / PipeAssembly.BaseDiameter, colliders);
            Undo.CollapseUndoOperations(group);
            roll = 0;
            SelectPort(PipeAssembly.Ports(first,kind == 0).Last());
            Invalidate();
        }

        void Connect(PipeAssembly.Port source)
        {
            try
            {
                var added = kit.Append(source,kind,inlet,roll,kind == 0 ? count : 1,colliders);
                Selection.activeGameObject = added.gameObject;
                selected = added;
                outlet = -1;
                roll = 0;
                Invalidate();
            }
            catch (InvalidOperationException e) { ShowNotification(new GUIContent(e.Message)); Invalidate(); }
        }

        void ApplySettings(bool resize)
        {
            try
            {
                kit.ConfigureLine(selected, resize ? diameter / PipeAssembly.BaseDiameter : (float?)null,
                    resize ? (bool?)null : colliders);
                Invalidate();
            }
            catch (InvalidOperationException ex) { ShowNotification(new GUIContent(ex.Message)); }
        }

        void OnGUI()
        {
            if (!Editing) { EditorGUILayout.HelpBox("Откройте обычную сцену в режиме редактирования.",MessageType.Info); return; }
            Sync();
            scroll = EditorGUILayout.BeginScrollView(scroll);
            EditorGUILayout.LabelField("Модули  /  Pipe A",EditorStyles.boldLabel);
            int cols = position.width > 510 ? 4 : 2;
            for (int i=0; i<Labels.Length; i++)
            {
                if (i%cols == 0) EditorGUILayout.BeginHorizontal();
                var asset = kit.Assets[i];
                var icon = asset ? AssetPreview.GetAssetPreview(asset) : null;
                if (asset && !icon && AssetPreview.IsLoadingAssetPreview(asset.GetInstanceID())) Repaint();
                var rect = GUILayoutUtility.GetRect(80,54,GUILayout.ExpandWidth(true));
                if (GUI.Toggle(rect,kind==i,GUIContent.none,"Button") && kind!=i)
                { kind=i; inlet=0; roll=0; RefreshViews(); }
                if (icon) GUI.DrawTexture(new Rect(rect.x+4,rect.y+4,46,46),icon,ScaleMode.ScaleToFit);
                GUI.Label(new Rect(rect.x+52,rect.y+15,rect.width-51,22),Labels[i],EditorStyles.miniBoldLabel);
                if (i%cols == cols-1) EditorGUILayout.EndHorizontal();
            }
            EditorGUILayout.Space();
            if (!kit.Assets[kind] || Inputs().Count == 0)
            {
                EditorGUILayout.HelpBox("Не найден префаб или его сокеты.",MessageType.Error);
                EditorGUILayout.EndScrollView(); return;
            }
            EditorGUILayout.LabelField("Параметры линии", EditorStyles.boldLabel);
            colliders = EditorGUILayout.ToggleLeft("Создавать коллайдеры", colliders);
            EditorGUILayout.BeginHorizontal();
            diameter = Mathf.Clamp(EditorGUILayout.FloatField("Диаметр, мм",diameter),10f,2000f);
            if (GUILayout.Button("Стандарт",GUILayout.Width(84))) diameter=PipeAssembly.BaseDiameter;
            EditorGUILayout.EndHorizontal();
            if (GUILayout.Button("Новая линия в центре вида",GUILayout.Height(26))) { BeginLine(); GUIUtility.ExitGUI(); }
            if (!selected)
                EditorGUILayout.HelpBox("Выберите трубу в сцене или начните новую линию. Первый модуль появится в точке фокуса Scene View.",MessageType.Info);
            else if (!kit.Supported(selected))
                EditorGUILayout.HelpBox("У родителей нужен масштаб 1, 1, 1. У прямой секции X = 1, Y = Z, у остальных модулей X = Y = Z.",MessageType.Warning);
            else
            {
                float current = selected.localScale.y * PipeAssembly.BaseDiameter;
                EditorGUILayout.LabelField($"Продолжение линии  •  Ø {current:0.##} мм",EditorStyles.boldLabel);
                EditorGUILayout.BeginHorizontal();
                if (GUILayout.Button("Применить диаметр")) ApplySettings(true);
                if (GUILayout.Button(colliders ? "Добавить коллайдеры" : "Убрать коллайдеры")) ApplySettings(false);
                EditorGUILayout.EndHorizontal();
                EditorGUILayout.HelpBox("Кнопки меняют всю связанную линию от выбранной детали. Новые секции наследуют диаметр стыка.",MessageType.None);
                var free = Available();
                EditorGUILayout.Space();
                EditorGUILayout.LabelField(selected.name,EditorStyles.boldLabel);
                if (free.Count==0) EditorGUILayout.HelpBox("Свободных выходов нет. Выберите другой конец линии в сцене.",MessageType.Info);
                else
                {
                    EditorGUI.BeginChangeCheck();
                    EditorGUILayout.BeginHorizontal();
                    foreach (var port in free)
                        if (GUILayout.Toggle(outlet==port.Index,"Выход "+(port.Index+1),"Button")) outlet=port.Index;
                    EditorGUILayout.EndHorizontal();
                    var choices = Inputs();
                    inlet = EditorGUILayout.Popup("Вход модуля",inlet,choices.Select(p=>"Socket_"+(p.Index+1)).ToArray());
                    EditorGUILayout.BeginHorizontal();
                    if (GUILayout.Button("−90°")) roll = (roll+270)%360;
                    roll = EditorGUILayout.IntSlider(roll,0,359);
                    if (GUILayout.Button("+90°")) roll = (roll+90)%360;
                    if (GUILayout.Button("0°")) roll=0;
                    EditorGUILayout.EndHorizontal();
                    if(kind==0) count = EditorGUILayout.IntSlider("Секций",count,1,50);
                    if (EditorGUI.EndChangeCheck()) RefreshViews();
                    if (GUILayout.Button("Пристыковать   ↵",GUILayout.Height(32))) Connect(free.First(p=>p.Index==outlet));
                }
            }
            if (GUILayout.Toggle(preview,"Предпросмотр и сокеты в сцене") != preview) { preview=!preview; RefreshViews(); }
            EditorGUILayout.HelpBox("Scene View    •    Щелчок — выбрать выход\nShift + щелчок — сразу пристыковать\nEnter — добавить    [  ] — поворот    Tab — сменить вход\nEsc — скрыть подсказки    Ctrl+Z — отменить",MessageType.None);
            EditorGUILayout.EndScrollView();
        }

        void SceneGUI(SceneView view)
        {
            if (!Editing || !preview || !kit.Assets[kind]) return;
            Sync();
            if (!selected) return;
            var free=Available();
            var choices=Inputs();
            if (choices.Count==0) return;
            var e=Event.current;
            if (e.type==EventType.KeyDown && !e.alt && !e.control && !e.command && GUIUtility.hotControl==0 && !EditorGUIUtility.editingTextField)
            {
                switch(e.keyCode)
                {
                    case KeyCode.Escape: preview=false; break;
                    case KeyCode.LeftBracket: roll=(roll+270)%360; break;
                    case KeyCode.RightBracket: roll=(roll+90)%360; break;
                    case KeyCode.Tab: inlet=(inlet+1)%choices.Count; break;
                    case KeyCode.Return: case KeyCode.KeypadEnter:
                        if (free.Count==0 || !kit.Supported(selected)) return;
                        Connect(free.First(p=>p.Index==outlet)); break;
                    default:return;
                }
                e.Use();RefreshViews();return;
            }
            IndexPorts();
            for (int i=0; i<all.Count; i++)
            {
                var p = all[i];
                if (!p.Root || p.Root.parent!=selected.parent || !p.Root.gameObject.activeInHierarchy ||
                    SceneVisibilityManager.instance.IsHidden(p.Root.gameObject) || occupied[i]) continue;
                var pos=p.Position;
                if (view.camera.WorldToViewportPoint(pos).z<=0) continue;
                float size=HandleUtility.GetHandleSize(pos)*.08f;
                bool current=p.Root==selected && p.Index==outlet;
                using(new Handles.DrawingScope(current ? Active : Open))
                {
                    bool quick = e.shift;
                    if (!e.alt && Handles.Button(pos,Quaternion.identity,size,size*1.4f,Handles.SphereHandleCap))
                    {
                        SelectPort(p);
                        if (quick && kit.Supported(p.Root)) Connect(p);
                        return;
                    }
                    if (p.Root==selected) Handles.Label(pos+view.camera.transform.up*size*1.4f," "+(p.Index+1));
                }
            }
            if (e.type!=EventType.Repaint || !kit.Supported(selected) || free.Count==0) return;
            var target=free.First(p=>p.Index==outlet);
            var pose=PipeAssembly.Align(target,choices[inlet],roll);
            var mesh=kit.Assets[kind].GetComponent<MeshFilter>().sharedMesh;
            if (!lines.TryGetValue(mesh,out var edges))
            {
                var vertices=mesh.vertices;var indices=mesh.triangles;
                var pairs=new List<Vector3>();
                for(int i=0;i<indices.Length;i+=3)
                for(int j=0;j<3;j++)
                {
                    pairs.Add(vertices[indices[i+j]]);
                    pairs.Add(vertices[indices[i+(j+1)%3]]);
                }
                lines[mesh]=edges=pairs.ToArray();
            }
            for(int i=0;i<(kind==0?count:1);i++)
            {
                using(new Handles.DrawingScope(new Color(.25f,.9f,1f,.32f),Matrix4x4.TRS(pose.position,pose.rotation,PipeAssembly.Scale(kind,selected.localScale.y))))
                    Handles.DrawLines(edges);
                pose.position+=target.Forward*mesh.bounds.size.x;
            }
        }
    }
}
