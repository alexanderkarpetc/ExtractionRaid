using UnityEngine;

namespace View
{
    /// <summary>Fades the roof for the camera's subject, independently of cursor look-ahead.</summary>
    public sealed class BunkerRoofView : MonoBehaviour
    {
        [SerializeField] Renderer[] _roof;
        [SerializeField, HideInInspector] Renderer[] _decalRenderers;
        [SerializeField] Bounds[] _localZones;
        [SerializeField, Min(0.01f)] float _fadeSeconds = 0.3f;
        [SerializeField, Min(0f)] float _exitMargin = 0.65f;

        /// <summary>Authored room volumes in this transform's local space (read by audio to mark rooms).</summary>
        public Bounds[] LocalZones => _localZones;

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
            _inside = target && Contains(transform.InverseTransformPoint(target.position));
            float next = Mathf.MoveTowards(_fade, _inside ? 1f : 0f,
                deltaTime / Mathf.Max(_fadeSeconds, 0.01f));
            if (next != _fade) Apply(next);
        }

        bool Contains(Vector3 point)
        {
            foreach (var zone in _localZones)
            {
                var bounds = zone;
                if (_inside) bounds.Expand(2f * _exitMargin);
                if (bounds.Contains(point)) return true;
            }
            return false;
        }

        void Apply(float fade)
        {
            _fade = fade;
            _block ??= new MaterialPropertyBlock();
            ApplyTo(_roof, fade);
            ApplyTo(_decalRenderers, fade);
        }

        void ApplyTo(Renderer[] parts, float fade)
        {
            if (parts == null) return;
            foreach (var part in parts)
            {
                if (!part) continue;
                part.GetPropertyBlock(_block);
                _block.SetFloat("Dither", fade);
                part.SetPropertyBlock(_block);
                part.forceRenderingOff = fade >= 1f;
            }
        }

        void OnDisable()
        {
            _inside = false;
            _nextLookup = 0f;
            if (_fade > 0f) Apply(0f);
        }
    }
}
