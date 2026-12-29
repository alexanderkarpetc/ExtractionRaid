using UnityEditor;
using UnityEngine;
using View;
using DrawTool = View.BuildingPlan.DrawTool;
using static LevelDesign.BuildingGeometry;
using static UnityEditor.EditorGUILayout;

namespace LevelDesign
{
    public sealed partial class BuildingPlanEditor
    {
        BuildingPlan.DrawingSession session;
        int pressedControl;
        float step => session.step;
        Vector2? start => session.start;
        Vector2? first => session.first;

        void OnEnable()
        {
            if (!Plan) return;
            session = Plan.editorSession ??= new BuildingPlan.DrawingSession
            {
                drawing = Plan.freeform && Plan.walls.Count == 0
            };
            Undo.undoRedoPerformed += ResetChain;
        }

        void OnDisable()
        {
            Undo.undoRedoPerformed -= ResetChain;
            ReleaseClick();
        }

        void ReleaseClick()
        {
            if (pressedControl != 0 && GUIUtility.hotControl == pressedControl)
                GUIUtility.hotControl = 0;
            pressedControl = 0;
        }

        void ResetChain()
        {
            session.arcEnd = session.corner = null;
            session.start = session.first = null;
            session.paused = false;
            SceneView.RepaintAll();
            Repaint();
        }

        void DrawingControls(BuildingPlan p)
        {
            if (!p.freeform)
            {
                if (GUILayout.Button("Перейти к свободному плану"))
                {
                    string before = JsonUtility.ToJson(p);
                    Undo.RecordObject(p,Change);
                    ConvertToSegments(p);
                    Apply(before);
                    session.drawing = p.freeform;
                    ResetChain();
                    GUIUtility.ExitGUI();
                }
                HelpBox("Свободный план сохраняет стены и проёмы. Для пустого плана выберите Tools → Level Design → Draw Building.", MessageType.Info);
                return;
            }
            int mode = GUILayout.Toolbar(session.drawing ? session.interior ? 2 : 1 : 0,
                new[] { "Выбор", "Стены", "Перегородки" });
            if ((mode != 0) != session.drawing || (mode == 2) != session.interior)
            {
                session.drawing = mode != 0;
                session.interior = mode == 2;
                ResetChain();
            }
            session.step = Mathf.Clamp(Metres("Шаг сетки, м",step),.05f,10f);
            if (GUI.changed) SceneView.RepaintAll();
            if (session.drawing)
            {
                var tool = (DrawTool)GUILayout.Toolbar((int)session.tool,ToolNames);
                SelectTool(tool);
                if (tool != DrawTool.Line)
                    session.detail = IntPopup("Сегментов на круг",session.detail,DetailNames,Details);
                if (tool == DrawTool.Round)
                {
                    HelpBox("Нажмите на общий угол двух прямых стен. Отведите курсор на нужный радиус и нажмите ещё раз.",MessageType.Info);
                    return;
                }
                if (tool == DrawTool.Circle)
                {
                    HelpBox("ЛКМ — центр, затем точка на окружности. Для изменения радиуса перейдите в «Выбор».",MessageType.Info);
                    return;
                }
                if (tool == DrawTool.Arc)
                    HelpBox("Укажите начало, конец и изгиб дуги. Можно продолжать цепочку прямыми и дугами.",MessageType.Info);
                if (!session.interior)
                {
                    using (new EditorGUI.DisabledScope(!CanCloseContour))
                        if (GUILayout.Button("Замкнуть контур", GUILayout.Height(26)))
                        {
                            CloseContour();
                            GUIUtility.ExitGUI();
                        }
                    HelpBox("Жёлтое кольцо показывает начало. После трёх точек можно нажать Enter, затем «Замкнуть контур».", MessageType.Info);
                }
                HelpBox(session.paused ? "Предпросмотр выключен. Следующий клик начнёт новую цепочку." :
                    "ЛКМ ставит точки. Shift фиксирует ось. Enter убирает предпросмотр, Esc возвращает выбор. Для фасада снаружи обходите контур по часовой стрелке.",MessageType.Info);
            }
            else
                HelpBox("Потяните за концы выбранной стены. Общая вершина перемещает все примыкающие к ней отрезки.",MessageType.Info);
        }

        static readonly string[] ToolNames = { "Прямая","Дуга","Круг","Скруглить" };

        public void SelectTool(DrawTool tool)
        {
            if (session.tool == tool && session.drawing) return;
            if (!session.drawing || tool is DrawTool.Circle or DrawTool.Round ||
                session.tool is DrawTool.Circle or DrawTool.Round) ResetChain();
            session.drawing = true;
            session.arcEnd = null;
            session.tool = tool;
            warning = null;
            Repaint();
            SceneView.RepaintAll();
        }

        void SceneToolbar()
        {
            var view = SceneView.currentDrawingSceneView;
            if (!view) return;
            float width = Mathf.Min(472,view.position.width-24);
            if (width < 300) return;
            var box = new Rect((view.position.width-width)/2,12,width,55);
            var e = Event.current;
            Handles.BeginGUI();
            GUI.Box(box,GUIContent.none,EditorStyles.helpBox);
            var tools = new Rect(box.x+5,box.y+4,width-90,23);
            int choice = GUI.Toolbar(tools,session.drawing ? (int)session.tool : -1,ToolNames);
            if (choice >= 0) SelectTool((DrawTool)choice);
            if (GUI.Button(new Rect(tools.xMax+4,tools.y,76,23),"Выбор"))
            {
                session.drawing = session.interior = false;
                ResetChain();
            }
            var hint = session.tool switch
            {
                DrawTool.Round => session.corner.HasValue ? "Задайте радиус" : "Укажите угол двух прямых",
                DrawTool.Circle => start.HasValue && !session.paused ? "Задайте радиус" : "Укажите центр",
                DrawTool.Arc when session.arcEnd.HasValue => "Задайте изгиб",
                _ => start.HasValue && !session.paused ? "Укажите конец" : "Укажите начало"
            };
            var label = !session.drawing ? "Выбор стены" : (session.interior ? "Перегородки" : "Стены")+"   ·   "+hint;
            GUI.Label(new Rect(tools.x,box.y+30,width-12,20),label,EditorStyles.boldLabel);
            if (CanCloseContour && GUI.Button(new Rect(box.xMax-132,box.y+30,127,20),"Замкнуть контур"))
                CloseContour();
            Handles.EndGUI();
            if (box.Contains(e.mousePosition) && e.isMouse && GUIUtility.hotControl == 0 && !e.alt) e.Use();
        }

        void Highlight(BuildingPlan p)
        {
            if (Event.current.type != EventType.Repaint) return;
            if (p.freeform && p.walls[index].Curved)
            {
                foreach (var part in Parts(p))
                    if (part.owner == index) HighlightPart(p,part.strip,false);
                Handles.Label(XZ(new Curve(p.walls[index]).At(0))+Vector3.up*(p.height+.38f),Name(p,index));
            }
            else HighlightPart(p,new Strip(p,index),true);
        }

        void HighlightPart(BuildingPlan p,Strip s,bool label)
        {
            var rise = Vector3.up*p.height;
            var d = s.axis*s.half;
            var t = s.normal*(p.thickness/2);
            var a = s.origin-d;
            var b = s.origin+d;
            var outline = new Color(1,.48f,.06f);
            var face = new Color(1,.5f,.05f,.19f);
            void Fill(Vector3 x, Vector3 y, Vector3 z, Vector3 w) =>
                Handles.DrawSolidRectangleWithOutline(new[] { x,y,z,w },face,outline);
            Fill(a+t,b+t,b+t+rise,a+t+rise);
            Fill(b-t,a-t,a-t+rise,b-t+rise);
            Fill(a+t+rise,b+t+rise,b-t+rise,a-t+rise);
            using var color = new Handles.DrawingScope(outline);
            Handles.DrawAAPolyLine(5,a+rise,b+rise);
            if (label) Handles.Label(s.origin+rise+Vector3.up*.38f,Name(p,index));
        }

        public static Vector2 Snap(BuildingPlan p, Vector2 point, float grid, Vector2? anchor, bool lockAxis)
        {
            var cell = new Vector2(Mathf.Round(point.x/grid),Mathf.Round(point.y/grid))*grid;
            float best = grid*.45f;
            foreach (var wall in p.walls)
            {
                if (!wall.circle) Match(wall.start);
                Match(wall.finish);
            }
            void Match(Vector2 v)
            {
                float distance = Vector2.Distance(v,point);
                if (distance >= best) return;
                best = distance;
                cell = v;
            }
            if (lockAxis && anchor.HasValue)
            {
                var delta = cell-anchor.Value;
                if (Mathf.Abs(delta.x) >= Mathf.Abs(delta.y)) cell.y = anchor.Value.y;
                else cell.x = anchor.Value.x;
            }
            return cell;
        }

        static readonly int[] Details = { 16,24,32,64 };
        static readonly string[] DetailNames = { "16","24","32","64" };

        static float Bend(Vector2 a,Vector2 b,Vector2 cursor) =>
            Vector2.Dot(cursor-(a+b)/2,Vector2.Perpendicular((b-a).normalized));

        bool CurvePreview(BuildingPlan p, Vector2 cursor)
        {
            if (session.paused) return false;
            BuildingPlan.Wall w;
            float radius;
            if (session.tool == DrawTool.Round)
            {
                foreach (var wall in p.walls)
                {
                    if (wall.Curved) continue;
                    Handles.DrawWireDisc(XZ(wall.start),Vector3.up,step*.24f);
                    Handles.DrawWireDisc(XZ(wall.finish),Vector3.up,step*.24f);
                }
                if (!session.corner.HasValue) return true;
                radius = Vector2.Distance(cursor,session.corner.Value);
                if (!RoundCorner(p,session.corner.Value,radius,session.detail,false,out w))
                {
                    Handles.Label(XZ(cursor),"Радиус не подходит");
                    return true;
                }
            }
            else if (start.HasValue && session.tool == DrawTool.Circle)
            {
                if (cursor == start.Value) return true;
                w = new BuildingPlan.Wall { start=start.Value, finish=cursor, circle=true, detail=session.detail };
            }
            else if (start.HasValue && session.arcEnd.HasValue)
            {
                w = new BuildingPlan.Wall { start=start.Value, finish=session.arcEnd.Value, detail=session.detail,
                    bend=Bend(start.Value,session.arcEnd.Value,cursor) };
                if (!w.Curved)
                {
                    Handles.DrawLine(XZ(w.start),XZ(w.finish));
                    return true;
                }
            }
            else return false;
            var c = new Curve(w);
            int n = Mathf.Max(2,c.Steps(c.length));
            var up = Vector3.up*p.height;
            var a = XZ(c.a);
            for (int i = 1; i <= n; i++)
            {
                var b = XZ(i == n ? c.b : c.At(c.length*i/n));
                var t = Vector3.Cross((b-a).normalized,Vector3.up)*(p.thickness/2);
                Handles.DrawLine(a,b);
                Handles.DrawSolidRectangleWithOutline(new[] { a+up+t,b+up+t,b+up-t,a+up-t },
                    new Color(.1f,1,.4f,.34f),Color.green);
                a = b;
            }
            Handles.Label(XZ(cursor)+up,$"R {c.radius:0.##} м   ·   {c.length:0.##} м");
            return true;
        }

        void PlaceRound(Vector2 cursor)
        {
            if (!session.corner.HasValue)
            {
                session.corner = cursor;
                warning = null;
                SceneView.RepaintAll();
                return;
            }
            var p = Plan;
            var corner = session.corner.Value;
            float radius = Vector2.Distance(cursor,corner);
            var before = JsonUtility.ToJson(p);
            Undo.RecordObject(p,Change);
            if (!RoundCorner(p,corner,radius,session.detail,true,out _))
            {
                warning = "Нужен общий угол двух прямых стен и радиус, который помещается на обеих.";
                session.corner = null;
                Repaint();
                return;
            }
            Apply(before);
            if (warning == null) index = p.walls.Count-1;
            session.corner = null;
            Repaint();
        }

        void DrawGrid(BuildingPlan p)
        {
            var e = Event.current;
            if (first.HasValue && e.type == EventType.Repaint)
            {
                var origin = XZ(first.Value);
                float radius = HandleUtility.GetHandleSize(origin)*.16f;
                using var marker = new Handles.DrawingScope(Color.yellow);
                Handles.DrawSolidDisc(origin,Vector3.up,radius*.4f);
                Handles.DrawWireDisc(origin,Vector3.up,radius,3);
                Handles.Label(origin+Vector3.right*radius*1.3f,session.tool == DrawTool.Circle ? "Центр" : "Начало",EditorStyles.whiteBoldLabel);
            }
            int id = GUIUtility.GetControlID(FocusType.Passive);
            if (e.rawType == EventType.MouseUp && e.button == 0 && pressedControl != 0)
            {
                ReleaseClick();
                e.Use();
                return;
            }
            if (e.type == EventType.KeyDown && (e.keyCode == KeyCode.Escape || e.keyCode == KeyCode.Return || e.keyCode == KeyCode.KeypadEnter))
            {
                ReleaseClick();
                if (e.keyCode == KeyCode.Escape)
                {
                    session.drawing = session.interior = false;
                    ResetChain();
                }
                else FinishChain();
                e.Use();
                return;
            }
            if (e.alt || Tools.current == Tool.View) return;
            // The transform gizmo at the building pivot must not steal drawing clicks.
            if (e.type == EventType.Layout) HandleUtility.AddControl(id,0);
            if (e.type == EventType.MouseMove) SceneView.RepaintAll();

            var ray = HandleUtility.GUIPointToWorldRay(e.mousePosition);
            var plane = new Plane(p.transform.up,p.transform.position);
            if (!plane.Raycast(ray,out float distance)) return;
            var local = Planar(p.transform.InverseTransformPoint(ray.GetPoint(distance)));
            var cursor = Snap(p,local,step,session.paused ? null : start,e.shift);
            if (session.interior && session.tool is DrawTool.Line or DrawTool.Arc &&
                !session.arcEnd.HasValue && !e.shift && p.walls.Exists(w => w.Curved))
            {
                float nearest = step*.4f;
                foreach (var part in Parts(p))
                {
                    if (!part.curved) continue;
                    var delta = part.finish-part.start;
                    var projection = part.start+delta*Mathf.Clamp01(Vector2.Dot(local-part.start,delta)/delta.sqrMagnitude);
                    float d = Vector2.Distance(projection,local);
                    if (d >= nearest) continue;
                    nearest = d;
                    cursor = projection;
                }
            }
            if (e.type == EventType.Repaint)
            {
                var center = XZ(new Vector2(Mathf.Round(local.x/step),Mathf.Round(local.y/step))*step);
                const int radius = 24;
                for (int i = -radius; i <= radius; i++)
                {
                    var x = Vector3.right*step;
                    var z = Vector3.forward*step;
                    Handles.color = new Color(.34f,.83f,1,.2f);
                    Handles.DrawLine(center+x*i-z*radius,center+x*i+z*radius);
                    Handles.DrawLine(center+z*i-x*radius,center+z*i+x*radius);
                }
                var b = XZ(cursor);
                Handles.color = Color.green;
                Handles.DrawSolidDisc(b,Vector3.up,Mathf.Min(step*.22f,HandleUtility.GetHandleSize(b)*.1f));
                if (!CurvePreview(p,cursor) && !session.paused && start.HasValue && start.Value != cursor)
                {
                    var a = XZ(start.Value);
                    var offset = Vector3.Cross((b-a).normalized,Vector3.up)*(p.thickness/2);
                    var rise = Vector3.up*p.height;
                    Handles.DrawAAPolyLine(3,a,b,b+rise,a+rise,a);
                    Handles.DrawSolidRectangleWithOutline(new[] { a+rise+offset,b+rise+offset,b+rise-offset,a+rise-offset },
                        new Color(.1f,1,.4f,.34f),Color.green);
                    Handles.Label(b+rise,$"{Vector3.Distance(a,b):0.##} м");
                }
            }
            if (e.type != EventType.MouseDown || e.button != 0 || GUIUtility.hotControl != 0) return;
            GUIUtility.hotControl = pressedControl = id;
            e.Use();
            PlacePoint(cursor);
        }

        public bool CanCloseContour
        {
            get
            {
                if (!session.drawing || session.interior || !first.HasValue || !start.HasValue || first == start) return false;
                var walls = Plan.walls;
                if (walls.Count <= session.chainStart || (walls.Count-session.chainStart < 2 && !walls[session.chainStart].Curved)) return false;
                var point = first.Value;
                for (int i = session.chainStart; i < walls.Count; i++)
                {
                    if (walls[i].partition || walls[i].start != point) return false;
                    point = walls[i].finish;
                }
                return point == start.Value;
            }
        }

        public void FinishChain()
        {
            session.arcEnd = session.corner = null;
            if (!start.HasValue) return;
            session.paused = true;
            SceneView.RepaintAll();
            Repaint();
        }

        public void CloseContour()
        {
            if (CanCloseContour && Editable) AppendSegment(first.Value);
        }

        public void PlacePoint(Vector2 cursor)
        {
            var p = Plan;
            if (!session.drawing || !p.freeform || !Editable) return;
            if (session.tool == DrawTool.Round) { PlaceRound(cursor); return; }
            if (!start.HasValue || session.paused)
            {
                session.paused = false;
                session.chainStart = p.walls.Count;
                session.start = session.first = cursor;
                Repaint();
                SceneView.RepaintAll();
            }
            else if (session.tool == DrawTool.Arc && session.arcEnd.HasValue)
            {
                var end = session.arcEnd.Value;
                var bend = Bend(start.Value,end,cursor);
                if (Mathf.Abs(bend) > .0001f) AppendSegment(end,bend);
                else { warning = "Отведите курсор от прямой для изгиба дуги."; Repaint(); }
            }
            else if (start.Value != cursor)
            {
                if (session.tool == DrawTool.Arc)
                {
                    session.arcEnd = cursor;
                    SceneView.RepaintAll();
                }
                else AppendSegment(cursor,0,session.tool == DrawTool.Circle);
            }
        }

        void AppendSegment(Vector2 cursor,float bend=0,bool circle=false)
        {
            if (cursor == first.Value && !session.interior && !CanCloseContour && bend == 0) return;
            var p = Plan;
            string before = JsonUtility.ToJson(p);
            Undo.RecordObject(p,Change);
            p.walls.Add(new BuildingPlan.Wall { start = start.Value, finish = cursor, partition = session.interior,
                bend=bend, circle=circle, detail=session.detail });
            Apply(before);
            if (warning != null) return;
            index = p.walls.Count-1;
            session.arcEnd = null;
            if (circle || cursor == first.Value) ResetChain();
            else session.start = cursor;
            Repaint();
            SceneView.RepaintAll();
        }

        void Endpoint(BuildingPlan.Wall w, bool atStart)
        {
            var old = atStart ? w.start : w.finish;
            var position = XZ(old)+Vector3.up*Plan.height;
            EditorGUI.BeginChangeCheck();
            var next = Handles.Slider2D(position,Vector3.up,Vector3.right,Vector3.forward,
                HandleUtility.GetHandleSize(position)*.09f,Handles.CubeHandleCap,Vector2.zero);
            if (!EditorGUI.EndChangeCheck()) return;
            var point = Snap(Plan,Planar(next),step,atStart ? w.finish : w.start,Event.current.shift);
            if (point == old) return;
            var before = JsonUtility.ToJson(Plan);
            Undo.RecordObject(Plan,Change);
            foreach (var wall in Plan.walls)
            {
                if (wall.circle) continue;
                if (wall.start == old) wall.start = point;
                if (wall.finish == old) wall.finish = point;
            }
            Apply(before,true);
        }
    }
}
