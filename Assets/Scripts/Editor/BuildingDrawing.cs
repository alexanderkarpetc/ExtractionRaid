using UnityEditor;
using UnityEngine;
using View;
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

        void Highlight(BuildingPlan p)
        {
            if (Event.current.type != EventType.Repaint) return;
            var s = new Strip(p,index);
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
            Handles.Label(s.origin+rise+Vector3.up*.38f,Name(p,index));
        }

        public static Vector2 Snap(BuildingPlan p, Vector2 point, float grid, Vector2? anchor, bool lockAxis)
        {
            var cell = new Vector2(Mathf.Round(point.x/grid),Mathf.Round(point.y/grid))*grid;
            float best = grid*.45f;
            foreach (var wall in p.walls)
            {
                Match(wall.start);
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
                Handles.Label(origin+Vector3.right*radius*1.3f,"Начало",EditorStyles.whiteBoldLabel);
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
            if (e.type == EventType.Layout) HandleUtility.AddDefaultControl(id);
            if (e.type == EventType.MouseMove) SceneView.RepaintAll();

            var ray = HandleUtility.GUIPointToWorldRay(e.mousePosition);
            var plane = new Plane(p.transform.up,p.transform.position);
            if (!plane.Raycast(ray,out float distance)) return;
            var local = Planar(p.transform.InverseTransformPoint(ray.GetPoint(distance)));
            var cursor = Snap(p,local,step,session.paused ? null : start,e.shift);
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
                if (!session.paused && start.HasValue && start.Value != cursor)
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
            if (e.type != EventType.MouseDown || e.button != 0 || GUIUtility.hotControl != 0 || HandleUtility.nearestControl != id) return;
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
                if (walls.Count-session.chainStart < 2) return false;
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
            if (!start.HasValue || session.paused)
            {
                session.paused = false;
                session.chainStart = p.walls.Count;
                session.start = session.first = cursor;
                Repaint();
                SceneView.RepaintAll();
            }
            else if (start.Value != cursor) AppendSegment(cursor);
        }

        void AppendSegment(Vector2 cursor)
        {
            if (cursor == first.Value && !session.interior && !CanCloseContour) return;
            var p = Plan;
            string before = JsonUtility.ToJson(p);
            Undo.RecordObject(p,Change);
            p.walls.Add(new BuildingPlan.Wall { start = start.Value, finish = cursor, partition = session.interior });
            Apply(before);
            if (warning != null) return;
            index = p.walls.Count-1;
            if (cursor == first.Value) ResetChain();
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
                if (wall.start == old) wall.start = point;
                if (wall.finish == old) wall.finish = point;
            }
            Apply(before,true);
        }
    }
}
