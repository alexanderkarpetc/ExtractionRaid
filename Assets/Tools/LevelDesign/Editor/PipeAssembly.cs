using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace LevelDesign.Editor
{
    public sealed class PipeAssembly
    {
        internal const float ToleranceSquared = .002f * .002f;
        const string Folder = "Assets/Resources/Environment/Prefabs/Infrastructure/Industrial/";
        public static readonly string[] Keys = { "Straight", "Elbow90", "Elbow45", "Tee", "Coupling", "WallMount", "WallEntry", "Valve" };
        public readonly GameObject[] Assets = new GameObject[Keys.Length];
        readonly HashSet<Mesh> meshes = new HashSet<Mesh>();

        public PipeAssembly()
        {
            for (int i = 0; i < Keys.Length; ++i)
            {
                Assets[i] = AssetDatabase.LoadAssetAtPath<GameObject>(Folder + "ER_Pipe_" + Keys[i] + "_A.prefab");
                if (Assets[i] && Assets[i].TryGetComponent<MeshFilter>(out var f) && f.sharedMesh)
                    meshes.Add(f.sharedMesh);
            }
        }

        public readonly struct Port
        {
            public readonly Transform Root;
            public readonly int Index;
            public readonly Pose Local;
            public readonly bool Straight;
            public Vector3 Position => Root.TransformPoint(Local.position);
            public Quaternion Rotation => Root.rotation * Local.rotation;
            public Vector3 Forward => Rotation * Vector3.forward;
            public Port(Transform root, int index, Vector3 point, Quaternion rotation, bool straight = false)
            {
                Straight = straight;
                Root = root;
                Index = index;
                Local = new Pose(point, rotation);
            }
        }

        public int Identify(Transform root)
        {
            if (!root || !root.TryGetComponent<MeshFilter>(out var f) || !meshes.Contains(f.sharedMesh)) return -1;
            var asset = PrefabUtility.GetCorrespondingObjectFromSource(root.gameObject);
            return asset ? Array.IndexOf(Assets, asset) : -1;
        }

        public Transform Module(Transform child)
        {
            for (var t = child; t; t = t.parent)
                if (Identify(t) >= 0) return t;
            return null;
        }

        public static List<Port> Ports(Transform root, bool straight)
        {
            var result = new List<Port>(3);
            if (straight)
            {
                var b = root.GetComponent<MeshFilter>().sharedMesh.bounds;
                result.Add(new Port(root, 0, Vector3.right * b.min.x, Quaternion.LookRotation(Vector3.left),true));
                result.Add(new Port(root, 1, Vector3.right * b.max.x, Quaternion.LookRotation(Vector3.right),true));
            }
            else
            {
                for (int i = 0; i < 3; i++)
                {
                    var t = root.Find("Socket_" + (i + 1));
                    if (t) result.Add(new Port(root, i, t.localPosition, t.localRotation));
                }
            }
            return result;
        }

        public List<Port> Scan(Scene scene)
        {
            var all = new List<Port>();
            foreach (var root in scene.GetRootGameObjects())
            foreach (var f in root.GetComponentsInChildren<MeshFilter>(true))
            {
                if (!meshes.Contains(f.sharedMesh)) continue;
                int id = Identify(f.transform);
                if (id >= 0) all.AddRange(Ports(f.transform, id == 0));
            }
            return all;
        }

        public static bool Free(Port port, List<Port> all)
        {
            var point = port.Position;
            foreach (var other in all)
                if (other.Root && other.Root != port.Root &&
                    (other.Position - point).sqrMagnitude <= ToleranceSquared) return false;
            return true;
        }

        static bool UnitScale(Transform t)
        {
            for (; t; t = t.parent)
                if ((t.localScale - Vector3.one).sqrMagnitude > 1e-8f) return false;
            return true;
        }

        public const float BaseDiameter = 126.46f; // mm, excluding the collars
        public static Vector3 Scale(int kind, float factor) =>
            new Vector3(kind == 0 ? 1f : factor, factor, factor);

        public bool Supported(Transform root)
        {
            int kind = Identify(root);
            return kind >= 0 && UnitScale(root.parent) && root.localScale.y > 0 &&
                (root.localScale - Scale(kind, root.localScale.y)).sqrMagnitude < 1e-8f;
        }

        // Only manage the standard collision slots, never unrelated child objects.
        static void SetColliders(Transform root, GameObject asset, bool enabled)
        {
            if (asset.name == "ER_Pipe_Straight_A")
            {
                var bounds = asset.GetComponent<MeshFilter>().sharedMesh.bounds;
                var size = new Vector3(bounds.size.x, BaseDiameter / 1000f, BaseDiameter / 1000f);
                foreach (var box in root.GetComponents<BoxCollider>())
                {
                    if (box.isTrigger || box.center != bounds.center || box.size != size) continue;
                    if (!enabled) Undo.DestroyObjectImmediate(box);
                    return;
                }
                if (!enabled || root.GetComponent<Collider>()) return;
                var added = Undo.AddComponent<BoxCollider>(root.gameObject);
                Undo.RecordObject(added, "Fit pipe collider");
                added.center = bounds.center;
                added.size = size;
                PrefabUtility.RecordPrefabInstancePropertyModifications(added);
                return;
            }
            foreach (var template in asset.GetComponentsInChildren<BoxCollider>(true))
            {
                var slot = root.Find(template.name);
                if (!slot) continue;
                var box = slot.GetComponent<BoxCollider>();
                if (!box && enabled)
                {
                    PrefabUtility.RevertRemovedComponent(slot.gameObject, template, InteractionMode.UserAction);
                    box = slot.GetComponent<BoxCollider>();
                }
                if (!box || PrefabUtility.GetCorrespondingObjectFromSource(box) != template) continue;
                if (!enabled) Undo.DestroyObjectImmediate(box);
                else if (!box.enabled)
                {
                    Undo.RecordObject(box, "Enable pipe collider");
                    box.enabled = true;
                    PrefabUtility.RecordPrefabInstancePropertyModifications(box);
                }
            }
        }

        // Build the new poses before moving anything. A closed loop may not fit a new diameter.
        public void ConfigureLine(Transform anchor, float? factor, bool? colliders)
        {
            if (!Supported(anchor) || (factor.HasValue && !(factor.Value > 0)))
                throw new InvalidOperationException("Проверьте масштаб трубы и диаметр.");
            var ports = Scan(anchor.gameObject.scene);
            var byRoot = new Dictionary<Transform,List<Port>>();
            var cells = new Dictionary<Vector3Int,List<Port>>();
            foreach (var port in ports)
            {
                if (!byRoot.TryGetValue(port.Root,out var groupPorts))
                    byRoot[port.Root] = groupPorts = new List<Port>();
                groupPorts.Add(port);
                var cell = Vector3Int.FloorToInt(port.Position * 100);
                if (!cells.TryGetValue(cell,out var nearby)) cells[cell] = nearby = new List<Port>();
                nearby.Add(port);
            }
            IEnumerable<Port> Neighbors(Vector3 point)
            {
                var cell = Vector3Int.FloorToInt(point * 100);
                for(int x=-1;x<=1;x++)
                for(int y=-1;y<=1;y++)
                for(int z=-1;z<=1;z++)
                    if (cells.TryGetValue(cell + new Vector3Int(x,y,z), out var local))
                        foreach(var candidate in local) yield return candidate;
            }
            var queue = new Queue<Transform>();
            var positions = new Dictionary<Transform, Vector3> { [anchor] = anchor.position };
            queue.Enqueue(anchor);
            while (queue.Count > 0)
            {
                var root = queue.Dequeue();
                foreach (var port in byRoot[root])
                {
                    var point = port.Position;
                    foreach (var next in Neighbors(point))
                    {
                        if (next.Root == root || (next.Position - point).sqrMagnitude > ToleranceSquared) continue;
                        if (!Supported(next.Root) || next.Root.parent != anchor.parent)
                            throw new InvalidOperationException("Стык с другой группой или неподдерживаемым масштабом.");
                        var pos = next.Root.position;
                        if (factor.HasValue)
                        {
                            Vector3 Offset(Port p) => p.Root.rotation * Vector3.Scale(p.Local.position,
                                Scale(p.Straight ? 0 : 1,factor.Value));
                            pos = positions[root] + Offset(port) - Offset(next);
                        }
                        if (positions.TryGetValue(next.Root, out var known))
                        {
                            if ((pos - known).sqrMagnitude > ToleranceSquared)
                                throw new InvalidOperationException("Диаметр нарушит замыкание контура.");
                            continue;
                        }
                        positions.Add(next.Root,pos);
                        queue.Enqueue(next.Root);
                    }
                }
            }
            Undo.IncrementCurrentGroup();
            int group = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("Configure pipeline");
            try
            {
                foreach (var pair in positions)
                {
                    var root = pair.Key;
                    int kind = Identify(root);
                    if (factor.HasValue)
                    {
                        Undo.RecordObject(root,"Resize pipe");
                        root.localScale = Scale(kind,factor.Value);
                        root.position = pair.Value;
                        PrefabUtility.RecordPrefabInstancePropertyModifications(root);
                    }
                    if (colliders.HasValue) SetColliders(root,Assets[kind],colliders.Value);
                }
                Undo.CollapseUndoOperations(group);
            }
            catch
            {
                Undo.RevertAllDownToGroup(group);
                throw;
            }
        }

        public static Pose Align(Port target, Port inlet, float roll)
        {
            var rotation = target.Rotation * Quaternion.AngleAxis(roll, Vector3.forward)
                * Quaternion.AngleAxis(180, Vector3.up) * Quaternion.Inverse(inlet.Local.rotation);
            var scale = Scale(inlet.Straight ? 0 : 1, target.Root.localScale.y);
            return new Pose(target.Position - rotation * Vector3.Scale(inlet.Local.position, scale), rotation);
        }

        public static Transform Place(GameObject asset, Scene scene, Transform parent, Pose pose, float factor = 1f, bool colliders = true)
        {
            var go = (GameObject)PrefabUtility.InstantiatePrefab(asset, scene);
            Undo.RegisterCreatedObjectUndo(go, "Add pipe module");
            if (parent) Undo.SetTransformParent(go.transform, parent, "Parent pipe module");
            Undo.RecordObject(go.transform, "Align pipe module");
            go.transform.localScale = Scale(asset.name == "ER_Pipe_Straight_A" ? 0 : 1, factor);
            go.transform.SetPositionAndRotation(pose.position, pose.rotation);
            PrefabUtility.RecordPrefabInstancePropertyModifications(go.transform);
            SetColliders(go.transform, asset, colliders);
            return go.transform;
        }

        public Transform Append(Port target, int kind, int inlet, float roll, int count = 1, bool colliders = true)
        {
            if (!target.Root || !Supported(target.Root) ||
                count < 1 || count > 50 || (kind != 0 && count != 1))
                throw new InvalidOperationException("Проверьте модуль, масштаб и количество.");
            var scene = target.Root.gameObject.scene;
            var all = Scan(scene);
            var ports = Ports(Assets[kind].transform, kind == 0);
            var input = ports[inlet];
            var parent = target.Root.parent;
            Transform last = null;
            Undo.IncrementCurrentGroup();
            int group = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("Connect pipe modules");
            try
            {
                for (int i = 0; i < count; ++i)
                {
                    if (!Free(target, all)) throw new InvalidOperationException("Стык уже занят.");
                    last = Place(Assets[kind], scene, parent, Align(target, input, i == 0 ? roll : 0), target.Root.localScale.y, colliders);
                    var added = Ports(last, kind == 0);
                    all.AddRange(added);
                    if (i + 1 < count) target = added[1 - inlet];
                }
                Undo.CollapseUndoOperations(group);
                return last;
            }
            catch
            {
                Undo.RevertAllDownToGroup(group);
                throw;
            }
        }
    }
}
