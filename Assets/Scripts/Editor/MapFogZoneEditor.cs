using UnityEditor;
using UnityEngine;
using View.FogOfWar;

[CustomEditor(typeof(MapFogZone))]
public sealed class MapFogZoneEditor : UnityEditor.Editor
{
    SerializedProperty points;
    readonly Vector3[] hoveredEdge = new Vector3[2];

    void OnEnable() => points = serializedObject.FindProperty("points");

    [MenuItem("GameObject/Level Design/Map Fog Zone", false, 10)]
    static void CreateZone(MenuCommand command)
    {
        var go = new GameObject("Map Fog Zone");
        GameObjectUtility.SetParentAndAlign(go, command.context as GameObject);
        if (go.transform.parent == null && SceneView.lastActiveSceneView != null)
            go.transform.position = SceneView.lastActiveSceneView.pivot;
        go.AddComponent<MapFogZone>();
        Undo.RegisterCreatedObjectUndo(go, "Create map fog zone");
        Selection.activeGameObject = go;
    }

    public override void OnInspectorGUI()
    {
        serializedObject.Update();
        EditorGUILayout.HelpBox("Shift + click to append. Ctrl/Cmd + Shift + click an edge to insert a point. Drag a point to move it. " +
            "Ctrl/Cmd + click a point to remove it. The outline closes automatically at 3 points. " +
            "Edge Softness is measured inward in world metres.", MessageType.Info);
        EditorGUILayout.PropertyField(serializedObject.FindProperty("edgeSoftness"));
        EditorGUILayout.PropertyField(serializedObject.FindProperty("fogColor"));
        EditorGUILayout.LabelField("Contour points", $"{points.arraySize} / {MapFogZone.MaxPoints}");
        serializedObject.ApplyModifiedProperties();
    }

    void OnSceneGUI()
    {
        serializedObject.Update();
        var tr = ((MapFogZone)target).transform;
        var e = Event.current;
        if (e.shift && !e.alt && points.arraySize < MapFogZone.MaxPoints)
        {
            HandleUtility.AddDefaultControl(GUIUtility.GetControlID(FocusType.Passive));
            if (e.control || e.command)
            {
                InsertOnHoveredEdge(tr, e);
            }
            else if (e.type == EventType.MouseDown && e.button == 0)
            {
                var ray = HandleUtility.GUIPointToWorldRay(e.mousePosition);
                var plane = new Plane(tr.up, tr.position);
                if (plane.Raycast(ray, out float distance))
                {
                    int index = points.arraySize++;
                    Store(index, tr.InverseTransformPoint(ray.GetPoint(distance)));
                    e.Use();
                }
            }
        }

        using var color = new Handles.DrawingScope(Color.cyan);
        for (int i = 0; i < points.arraySize; i++)
        {
            Vector3 world = WorldPoint(i, tr);
            if (points.arraySize > 1)
                Handles.DrawLine(world, WorldPoint((i + 1) % points.arraySize, tr));
            float size = HandleUtility.GetHandleSize(world) * .08f;
            if ((e.control || e.command) && !e.alt && !e.shift)
            {
                if (Handles.Button(world, Quaternion.identity, size, size, Handles.DotHandleCap))
                {
                    points.DeleteArrayElementAtIndex(i);
                    break;
                }
            }
            else if (!e.shift)
            {
                EditorGUI.BeginChangeCheck();
                var moved = Handles.Slider2D(world, tr.up, tr.right, tr.forward, size,
                    Handles.DotHandleCap, Vector2.zero);
                if (EditorGUI.EndChangeCheck()) Store(i, tr.InverseTransformPoint(moved));
            }
        }
        serializedObject.ApplyModifiedProperties();
    }

    void InsertOnHoveredEdge(Transform tr, Event e)
    {
        float nearest = 10f; // Picking tolerance in Scene view GUI points.
        int edge = -1;
        int count = points.arraySize;
        int edgeCount = count >= 3 ? count : count - 1;
        for (int i = 0; i < edgeCount; i++)
        {
            var a = WorldPoint(i, tr);
            var b = WorldPoint((i + 1) % count, tr);
            if (a == b) continue;
            float distance = HandleUtility.DistanceToLine(a, b);
            if (distance >= nearest) continue;
            nearest = distance;
            edge = i;
            hoveredEdge[0] = a;
            hoveredEdge[1] = b;
        }
        if (e.type == EventType.MouseMove) SceneView.RepaintAll();
        if (edge < 0) return;
        var position = HandleUtility.ClosestPointToPolyLine(hoveredEdge);
        if (e.type == EventType.Repaint)
        {
            using var highlight = new Handles.DrawingScope(Color.yellow);
            Handles.DrawAAPolyLine(3f, hoveredEdge);
            Handles.DotHandleCap(0, position, Quaternion.identity,
                HandleUtility.GetHandleSize(position) * .08f, EventType.Repaint);
        }
        if (e.type != EventType.MouseDown || e.button != 0) return;
        int index = edge + 1;
        if (index == count) points.arraySize++;
        else points.InsertArrayElementAtIndex(index);
        Store(index, tr.InverseTransformPoint(position));
        e.Use();
    }

    Vector3 WorldPoint(int i, Transform tr)
    {
        var p = points.GetArrayElementAtIndex(i).vector2Value;
        return tr.TransformPoint(new Vector3(p.x, 0, p.y));
    }

    void Store(int i, Vector3 local) =>
        points.GetArrayElementAtIndex(i).vector2Value = new Vector2(local.x, local.z);
}
