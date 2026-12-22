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
        readonly Vector3[] _corners = new Vector3[8];

        GameObject _root;
        int _sceneSignature;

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
            int small = 0, large = 0;

            for (int s = 0; s < SceneManager.sceneCount; s++)
            {
                var scene = SceneManager.GetSceneAt(s);
                if (!scene.isLoaded) continue;
                _roots.Clear();
                scene.GetRootGameObjects(_roots);
                foreach (var go in _roots) Walk(go.transform, ref small, ref large);
            }

            if (_config.LogSummary)
                Debug.Log($"[InteriorZones] {ZoneCount} building zones (small {small}, large {large}).");
        }

        void Walk(Transform t, ref int small, ref int large)
        {
            if (!t.gameObject.activeInHierarchy) return;
            int rule = InteriorZoneMath.MatchRule(t.name, _config.Rules, _config.ExcludeNameContains);
            if (rule >= 0)
            {
                // One zone per building: its children (glass, doors, interior props) are not walked.
                if (TryCreate(t, _config.Rules[rule]))
                {
                    if (_config.Rules[rule].Type == AcousticZoneType.IndoorLarge) large++;
                    else small++;
                }
                return;
            }
            for (int i = 0; i < t.childCount; i++) Walk(t.GetChild(i), ref small, ref large);
        }

        bool TryCreate(Transform building, InteriorZoneConfig.Rule rule)
        {
            // Measure in the building's frame without scale, so the zone box is a clean oriented box.
            var frame = Matrix4x4.TRS(building.position, building.rotation, Vector3.one);
            var toFrame = frame.inverse;
            bool any = false;
            var bounds = new Bounds();

            _renderers.Clear();
            building.GetComponentsInChildren(false, _renderers);
            foreach (var r in _renderers)
            {
                if (r == null || !r.enabled || r is ParticleSystemRenderer) continue;
                if (r.transform != building && InteriorZoneMath.ContainsAny(r.name, _config.IgnoreMeshNameContains)) continue;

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
            if (!any) return false;

            if (!InteriorZoneMath.TryMakeZone(bounds, _config.InsetMeters, _config.MinSideMeters, _config.MaxSideMeters,
                    _config.MaxHeightMeters, _config.FloorPadMeters, out var center, out var size)) return false;

            var go = new GameObject($"Interior_{building.name}");
            go.transform.SetParent(_root.transform, false);
            go.transform.SetPositionAndRotation(building.position, building.rotation);
            var zone = go.AddComponent<AmbienceZone>();
            zone.Type = rule.Type;
            zone.Origin = AmbienceZoneOrigin.Generated;
            zone.Priority = rule.Priority;
            zone.Center = center;
            zone.Size = size;
            ZoneCount++;
            return true;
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
