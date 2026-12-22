using System.Collections.Generic;
using Session;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace View.Audio.Ambience
{
    /// <summary>
    /// Creates Generated <see cref="AmbienceZone"/>s over building footprints at level load, so houses and
    /// warehouses sound indoor without anyone editing the level scene. Zones live under a runtime root
    /// ("[InteriorZones]") and are rebuilt whenever the loaded scenes change. Must tick before
    /// <see cref="AmbiencePresenter"/>, which picks zones up on its rescan. Manual zones still win.
    /// </summary>
    public sealed class InteriorZonePresenter
    {
        readonly InteriorZoneConfig _config;
        readonly List<GameObject> _roots = new();
        readonly List<Renderer> _renderers = new();
        readonly Dictionary<(Transform Parent, int Rule), List<Transform>> _groups = new();
        readonly Vector3[] _corners = new Vector3[8];

        GameObject _root;
        int _sceneSignature;
        int _small, _large, _underground;

        public InteriorZonePresenter(InteriorZoneConfig config) => _config = config;

        public int ZoneCount { get; private set; }

        public void LateTick(RaidSession session)
        {
            if (!_config.Enabled || session?.RaidState?.PlayerEntity == null) return;
            int signature = SceneSignature();
            if (signature == _sceneSignature && _root != null) return;
            _sceneSignature = signature;
            Rebuild();
        }

        void Rebuild()
        {
            if (_root != null) Object.Destroy(_root);
            _root = new GameObject("[InteriorZones]");
            Object.DontDestroyOnLoad(_root);
            ZoneCount = 0;
            _small = _large = _underground = 0;
            _groups.Clear();

            for (int s = 0; s < SceneManager.sceneCount; s++)
            {
                var scene = SceneManager.GetSceneAt(s);
                if (!scene.isLoaded) continue;
                _roots.Clear();
                scene.GetRootGameObjects(_roots);
                foreach (var go in _roots) Walk(go.transform);
            }

            foreach (var group in _groups)
            {
                var pieces = group.Value;
                var anchor = group.Key.Parent != null ? group.Key.Parent : pieces[0];
                TryCreate(anchor, pieces, _config.Rules[group.Key.Rule], $"Interior_{anchor.name}_{_config.Rules[group.Key.Rule].Id}");
            }
            _groups.Clear();

            if (_config.UseRoofViewRooms) AddRoofViewRooms();

            if (_config.LogSummary)
                Debug.Log($"[InteriorZones] {ZoneCount} building zones (small {_small}, large {_large}, underground {_underground}).");
        }

        void Walk(Transform t)
        {
            if (!t.gameObject.activeInHierarchy) return;
            int ruleIndex = InteriorZoneMath.MatchRule(t.name, _config.Rules, _config.ExcludeNameContains);
            if (ruleIndex >= 0)
            {
                var rule = _config.Rules[ruleIndex];
                if (rule.GroupByParent)
                {
                    // Modular pieces (floor tiles) are merged per parent after the walk.
                    var key = (t.parent, ruleIndex);
                    if (!_groups.TryGetValue(key, out var list)) _groups[key] = list = new List<Transform>();
                    list.Add(t);
                }
                else
                {
                    // One zone per building: its children (glass, doors, interior props) are not walked.
                    _single[0] = t;
                    TryCreate(t, _single, rule, $"Interior_{t.name}");
                }
                return;
            }
            for (int i = 0; i < t.childCount; i++) Walk(t.GetChild(i));
        }

        readonly Transform[] _single = new Transform[1];

        void TryCreate(Transform frameSource, IReadOnlyList<Transform> pieces, InteriorZoneConfig.Rule rule, string name)
        {
            // Measure in the frame's space without scale, so the zone box is a clean oriented box.
            var frame = Matrix4x4.TRS(frameSource.position, frameSource.rotation, Vector3.one);
            var toFrame = frame.inverse;
            bool any = false;
            var bounds = new Bounds();

            foreach (var piece in pieces)
            {
                _renderers.Clear();
                piece.GetComponentsInChildren(false, _renderers);
                foreach (var r in _renderers)
                {
                    if (r == null || !r.enabled || r is ParticleSystemRenderer) continue;
                    if (r.transform != piece && InteriorZoneMath.ContainsAny(r.name, _config.IgnoreMeshNameContains)) continue;

                    // Static batching replaces sharedMesh with a combined mesh; then fall back to world bounds.
                    if (r.TryGetComponent(out MeshFilter mf) && mf.sharedMesh != null &&
                        !mf.sharedMesh.name.StartsWith("Combined Mesh"))
                    {
                        var m = toFrame * r.transform.localToWorldMatrix;
                        FillCorners(mf.sharedMesh.bounds);
                        for (int i = 0; i < 8; i++) Encapsulate(ref bounds, ref any, m.MultiplyPoint3x4(_corners[i]));
                    }
                    else
                    {
                        FillCorners(r.bounds);
                        for (int i = 0; i < 8; i++) Encapsulate(ref bounds, ref any, toFrame.MultiplyPoint3x4(_corners[i]));
                    }
                }
            }
            if (!any) return;

            float inset = rule.InsetOverride >= 0f ? rule.InsetOverride : _config.InsetMeters;
            if (!InteriorZoneMath.TryMakeZone(bounds, inset, _config.MinSideMeters, _config.MaxSideMeters,
                    _config.MaxHeightMeters, _config.FloorPadMeters, out var center, out var size, rule.MinHeightMeters)) return;

            var go = new GameObject(name);
            go.transform.SetParent(_root.transform, false);
            go.transform.SetPositionAndRotation(frameSource.position, frameSource.rotation);
            AddZone(go, rule.Type, rule.Priority, center, size);
        }

        /// <summary>
        /// Rooms already authored for roof fading (<see cref="BunkerRoofView"/> local zones) are exact interiors;
        /// they become zones with the same transform, so containment matches the roof fade.
        /// </summary>
        void AddRoofViewRooms()
        {
            foreach (var view in Object.FindObjectsByType<BunkerRoofView>(FindObjectsSortMode.None))
            {
                var rooms = view.LocalZones;
                if (rooms == null) continue;
                var t = view.transform;
                for (int i = 0; i < rooms.Length; i++)
                {
                    var go = new GameObject($"Room_{view.name}_{i}");
                    go.transform.SetParent(_root.transform, false);
                    go.transform.SetPositionAndRotation(t.position, t.rotation);
                    go.transform.localScale = t.lossyScale;
                    AddZone(go, _config.RoofViewRoomType, _config.RoofViewRoomPriority, rooms[i].center, rooms[i].size);
                }
            }
        }

        void AddZone(GameObject go, AcousticZoneType type, int priority, Vector3 center, Vector3 size)
        {
            var zone = go.AddComponent<AmbienceZone>();
            zone.Type = type;
            zone.Origin = AmbienceZoneOrigin.Generated;
            zone.Priority = priority;
            zone.Center = center;
            zone.Size = size;
            ZoneCount++;
            if (type == AcousticZoneType.IndoorLarge) _large++;
            else if (type == AcousticZoneType.Underground) _underground++;
            else _small++;
        }

        void FillCorners(Bounds b)
        {
            var mn = b.min;
            var mx = b.max;
            _corners[0] = new Vector3(mn.x, mn.y, mn.z);
            _corners[1] = new Vector3(mx.x, mn.y, mn.z);
            _corners[2] = new Vector3(mn.x, mx.y, mn.z);
            _corners[3] = new Vector3(mx.x, mx.y, mn.z);
            _corners[4] = new Vector3(mn.x, mn.y, mx.z);
            _corners[5] = new Vector3(mx.x, mn.y, mx.z);
            _corners[6] = new Vector3(mn.x, mx.y, mx.z);
            _corners[7] = new Vector3(mx.x, mx.y, mx.z);
        }

        static void Encapsulate(ref Bounds bounds, ref bool any, Vector3 p)
        {
            if (!any)
            {
                bounds = new Bounds(p, Vector3.zero);
                any = true;
            }
            else bounds.Encapsulate(p);
        }

        static int SceneSignature()
        {
            int hash = SceneManager.sceneCount;
            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                var scene = SceneManager.GetSceneAt(i);
                hash = hash * 31 + scene.handle;
                hash = hash * 31 + (scene.isLoaded ? 1 : 0);
            }
            return hash;
        }

        public void Dispose()
        {
            if (_root != null) Object.Destroy(_root);
            _root = null;
            _sceneSignature = 0;
            ZoneCount = 0;
        }
    }
}
