using System.Collections.Generic;
using UnityEngine;

namespace View
{
    /// <summary>Fades the roof for the camera's subject, independently of cursor look-ahead.</summary>
    [DisallowMultipleComponent]
    public sealed class BunkerRoofView : MonoBehaviour
    {
        // Zero preserves standalone bunkers and old authored room volumes.
        public enum Detection
        {
            [InspectorName("Ручные зоны")] Manual,
            [InspectorName("По контуру")] Outline,
            [InspectorName("Контур и ручные зоны")] OutlineAndManual
        }
        [System.Serializable]
        struct Ring { public Vector2[] vertices; }

        [SerializeField, HideInInspector] Renderer _generatedRoof;
        [SerializeField, HideInInspector] Ring[] _rings;
        [SerializeField, HideInInspector] Bounds _envelope;
        [SerializeField, HideInInspector] bool _managed;
        [SerializeField, InspectorName("Определение входа")] Detection _detection;
        [SerializeField, InspectorName("Дополнительные рендереры")] Renderer[] _roof;
        [SerializeField, HideInInspector] Renderer[] _decalRenderers;
        [SerializeField, InspectorName("Ручные зоны")] Bounds[] _localZones;
        [SerializeField, Min(0.01f)] float _fadeSeconds = 0.3f;
        [SerializeField, Min(0f)] float _exitMargin = 0.65f;

        /// <summary>Authored room volumes in this transform's local space (read by audio to mark rooms).</summary>
        public Bounds[] LocalZones => _localZones;
        public Detection Mode => _detection;
        public bool Owns(Renderer part) => part && (part == _generatedRoof ||
            (_roof != null && System.Array.IndexOf(_roof,part) >= 0));

#if UNITY_EDITOR
        public bool HasBuildingRoof => _generatedRoof;

        public void SetBuildingRoof(Renderer roof, List<List<Vector2>> rings,
            float height, bool useOutline)
        {
            if (useOutline) _detection = Detection.Outline;
            _managed = true;
            _generatedRoof = roof;
            if (roof && _roof != null && System.Array.IndexOf(_roof,roof) >= 0)
                _roof = System.Array.FindAll(_roof,r => r != roof);
            _rings = new Ring[rings.Count];
            _envelope = rings.Count == 0 ? default :
                new Bounds(new Vector3(rings[0][0].x,-.25f,rings[0][0].y),Vector3.zero);
            for (int i = 0; i < rings.Count; i++)
            {
                _rings[i].vertices = rings[i].ToArray();
                foreach (var v in rings[i])
                {
                    _envelope.Encapsulate(new Vector3(v.x,height,v.y));
                }
            }
        }

        void OnDrawGizmosSelected()
        {
            if (_managed && !_generatedRoof) return;
            var matrix = Gizmos.matrix;
            var color = Gizmos.color;
            Gizmos.matrix = transform.localToWorldMatrix;
            Gizmos.color = Color.cyan;
            if (_detection != Detection.Manual && _rings != null)
            foreach (var ring in _rings)
            {
                var points = ring.vertices;
                for (int i = 0; i < points.Length; i++)
                {
                    var a = points[i];
                    var b = points[(i+1)%points.Length];
                    Gizmos.DrawLine(new Vector3(a.x,.04f,a.y),new Vector3(b.x,.04f,b.y));
                }
            }
            Gizmos.color = Color.yellow;
            if (_detection != Detection.Outline && _localZones != null)
                foreach (var zone in _localZones) Gizmos.DrawWireCube(zone.center,zone.size);
            Gizmos.matrix = matrix;
            Gizmos.color = color;
        }
#endif

        RaidCameraController _camera;
        MaterialPropertyBlock _block;
        bool _inside;
        float _fade;
        float _nextLookup;

        void LateUpdate()
        {
            if (!_camera && Time.unscaledTime >= _nextLookup)
            {
                var main = Camera.main;
                if (main) main.TryGetComponent(out _camera);
                _nextLookup = Time.unscaledTime + 0.5f;
            }

            Advance(_camera ? _camera.FollowTarget : null, Time.deltaTime);
        }

        void Advance(Transform target, float deltaTime)
        {
            _inside = target && ContainsLocal(transform.InverseTransformPoint(target.position),_inside);
            float next = Mathf.MoveTowards(_fade, _inside ? 1f : 0f,
                deltaTime / Mathf.Max(_fadeSeconds, 0.01f));
            if (next != _fade) Apply(next);
        }

        public bool ContainsLocal(Vector3 point, bool wasInside = false)
        {
            if (_managed && !_generatedRoof) return false;
            float margin = wasInside ? _exitMargin : 0;
            if (_detection != Detection.Manual && InOutline(point,margin)) return true;
            if (_detection == Detection.Outline || _localZones == null) return false;
            foreach (var zone in _localZones)
            {
                var bounds = zone;
                bounds.Expand(2f * margin);
                if (bounds.Contains(point)) return true;
            }
            return false;
        }

        bool InOutline(Vector3 local, float margin)
        {
            var bounds = _envelope;
            bounds.Expand(2f * margin);
            if (_rings == null || !bounds.Contains(local)) return false;
            var p = new Vector2(local.x,local.z);
            bool inside = false;
            // Even-odd fill matches BuildingSurfaces, including nested courtyards.
            foreach (var ring in _rings)
            {
                var points = ring.vertices;
                for (int i = 0; i < points.Length; i++)
                {
                    var a = points[i];
                    var b = points[(i+1)%points.Length];
                    var edge = b-a;
                    if (margin > 0 && edge.sqrMagnitude > 0)
                    {
                        float t = Mathf.Clamp01(Vector2.Dot(p-a,edge)/edge.sqrMagnitude);
                        if ((p-a-edge*t).sqrMagnitude <= margin*margin) return true;
                    }
                    if ((a.y > p.y) != (b.y > p.y) && p.x < a.x+(p.y-a.y)*edge.x/edge.y)
                        inside = !inside;
                }
            }
            return inside;
        }

        void Apply(float fade)
        {
            _fade = fade;
            _block ??= new MaterialPropertyBlock();
            ApplyPart(_generatedRoof,fade);
            ApplyTo(_roof, fade);
            ApplyTo(_decalRenderers, fade);
        }

        void ApplyTo(Renderer[] parts, float fade)
        {
            if (parts == null) return;
            foreach (var part in parts) ApplyPart(part,fade);
        }

        void ApplyPart(Renderer part, float fade)
        {
            if (!part) return;
            part.GetPropertyBlock(_block);
            _block.SetFloat("Dither", fade);
            _block.SetFloat("_RoofFade", fade);
            part.SetPropertyBlock(_block);
            part.forceRenderingOff = fade >= 1f;
        }

        void OnDisable()
        {
            _inside = false;
            _nextLookup = 0f;
            if (_fade > 0f) Apply(0f);
        }
    }
}
