using ApplicationCore;
using Dev;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace View
{
    public class RaidCameraController : MonoBehaviour
    {
        [Header("Offset")]
        [SerializeField] Vector3 _offset = new Vector3(0f, 25.3f, -18.4f);
        [SerializeField] float _pitch = 55f;

        [Header("Follow")]
        [SerializeField] float _followSpeed = 12f;

        [Header("Cursor Offset")]
        [SerializeField] float _cursorInfluence = 4f;
        [SerializeField] float _cursorSmoothing = 8f;
        [SerializeField] [Range(0f, 1f)] float _deadZone = 0.3f;

        // Sniper scope (P4) — camera lean/zoom multipliers live in DevCheats.ADS (runtime-tunable).
        // The scope "lag" itself lives in AimingSystem (the aim gets heavy by ergo), so the camera
        // just follows the aim at its normal smoothing.

        Transform _target;
        public Transform FollowTarget => _target;
        Vector3 _cursorOffset;
        Vector3? _menuFollowOffset;

        // ADS visual interpolant (view-layer only)
        float _adsAmount;
        Vignette _vignette;
        float _baseVignetteIntensity;

        // Gunplay A.3 — additive shake offset, layered after main follow lerp.
        CameraShake _shake;
        CameraObstacleHider _obstacleHider;
        CullingGroup _shadowGroup;
        (float radius, int cascades, ViewCheatsRaidShadowsSection.MapSize resolution) _shadowSettings;
        readonly System.Collections.Generic.List<(MeshRenderer renderer, ShadowCastingMode mode)> _casters = new();

        // Track fixed scenery in native distance bands. Moving characters keep their own shadows.
        void StartLocalShadows()
        {
            var meshes = new System.Collections.Generic.List<MeshRenderer>();
            foreach (var root in gameObject.scene.GetRootGameObjects())
            {
                root.GetComponentsInChildren(true, meshes);
                foreach (var mesh in meshes)
                {
                    var mode = mesh.shadowCastingMode;
                    if (mode != ShadowCastingMode.On && mode != ShadowCastingMode.TwoSided) continue;
                    if (mesh.GetComponentInParent<Rigidbody>(true) || mesh.GetComponentInParent<Animator>(true)) continue;
                    _casters.Add((mesh, mode));
                }
            }

            var spheres = new BoundingSphere[_casters.Count];
            for (int i = 0; i < spheres.Length; i++)
            {
                var bounds = _casters[i].renderer.bounds;
                spheres[i] = new BoundingSphere(bounds.center, bounds.extents.magnitude);
            }
            _shadowGroup = new CullingGroup { targetCamera = GetComponent<Camera>() };
            _shadowGroup.SetDistanceReferencePoint(_target);
            _shadowGroup.SetBoundingSpheres(spheres);
            _shadowGroup.SetBoundingSphereCount(spheres.Length);
            _shadowGroup.onStateChanged = OnShadowDistanceChanged;
        }

        void RefreshLocalShadows()
        {
            var settings = ViewCheats.Config.RaidShadows;
            var next = (settings.Radius, settings.Cascades, settings.ShadowMapResolution);
            if (_shadowSettings == next) return;
            if (_shadowSettings.radius != settings.Radius || _shadowSettings.cascades == 0)
                _shadowGroup.SetBoundingDistances(new[] { settings.Radius, float.PositiveInfinity });
            _shadowSettings = next;
            GraphicsPreferences.SetRaidShadows(true);
        }

        void OnShadowDistanceChanged(CullingGroupEvent change)
        {
            if (change.currentDistance == change.previousDistance) return;
            var (mesh, mode) = _casters[change.index];
            if (mesh) mesh.shadowCastingMode = change.currentDistance == 0 ? mode : ShadowCastingMode.Off;
        }

        void OnDestroy()
        {
            if (_shadowGroup == null) return;
            _shadowGroup.Dispose();
            foreach (var (mesh, mode) in _casters)
                if (mesh) mesh.shadowCastingMode = mode;
            GraphicsPreferences.SetRaidShadows(false);
        }

        public void SetTarget(Transform target)
        {
            _target = target;
            if (_shadowGroup != null && target) _shadowGroup.SetDistanceReferencePoint(target);
            _menuFollowOffset = null;
            _obstacleHider?.SetTarget(target);

            if (_target != null)
                transform.position = _target.position + _offset;
        }

        void Start()
        {
            // Cache vignette from global Volume for ADS effect
            var volume = FindFirstObjectByType<Volume>();
            if (volume != null && volume.profile.TryGet(out Vignette v))
            {
                _vignette = v;
                _baseVignetteIntensity = v.intensity.value;
            }

            // Auto-attach CameraShake sibling so scene setup doesn't need manual wiring.
            // Presenter route: register with App.CameraShakePresenter.SetTarget so events
            // dispatch to this instance.
            _shake = GetComponent<CameraShake>();
            if (_shake == null)
                _shake = gameObject.AddComponent<CameraShake>();
            ApplicationCore.App.Instance?.CameraShakePresenter?.SetTarget(_shake);

            _obstacleHider = GetComponent<CameraObstacleHider>();
            if (_obstacleHider == null)
                _obstacleHider = gameObject.AddComponent<CameraObstacleHider>();
            _obstacleHider.SetTarget(_target);
        }

        void LateUpdate()
        {
            if (_target == null) return;
            if (_shadowGroup == null && gameObject.scene.name == "Level_01") StartLocalShadows();
            if (_shadowGroup != null) RefreshLocalShadows();

            var player = App.Instance?.RaidSession?.RaidState?.PlayerEntity;
            if (player != null && (player.IsInventoryOpen || player.IsInMenu))
            {
                // Hold the actual framing, including any unfinished cursor pan.
                // Inventory still permits walking, so follow the target's displacement.
                _menuFollowOffset ??= transform.position - _target.position;
                transform.position = _target.position + _menuFollowOffset.Value;
                _obstacleHider?.Refresh();
                return;
            }
            _menuFollowOffset = null;

            // Update ADS visual blend
            float adsTarget = (player != null && player.IsADS) ? 1f : 0f;
            float adsSpeed = 1f / Mathf.Max(0.01f, DevCheats.AdsTransitionTime);
            _adsAmount = Mathf.MoveTowards(_adsAmount, adsTarget, Time.deltaTime * adsSpeed);

            // ADS-scaled cursor influence, amplified further while scoped so the camera
            // travels far toward the aim point (the "look through the scope" reach).
            float scope = player != null ? player.ScopeReveal : 0f;
            float effectiveInfluence = _cursorInfluence
                * Mathf.Lerp(1f, DevCheats.AdsCursorInfluenceMultiplier, _adsAmount)
                * Mathf.Lerp(1f, DevCheats.ScopeCursorInfluenceMul, scope);

            var desiredCursorOffset = Vector3.zero;

            var mouse = Mouse.current;
            var cam = GetComponent<Camera>();
            if (cam != null && mouse != null)
            {
                var ray = cam.ScreenPointToRay(mouse.position.ReadValue());
                var plane = new Plane(Vector3.up, _target.position);
                if (plane.Raycast(ray, out var dist))
                {
                    var mouseWorld = ray.GetPoint(dist);
                    var dir = mouseWorld - _target.position;
                    dir.y = 0f;

                    float maxRange = cam.orthographic
                        ? cam.orthographicSize
                        : Vector3.Distance(cam.transform.position, _target.position);
                    float normalizedDist = Mathf.Clamp01(dir.magnitude / maxRange);

                    float remapped = normalizedDist > _deadZone
                        ? (normalizedDist - _deadZone) / (1f - _deadZone)
                        : 0f;

                    desiredCursorOffset = dir.normalized * remapped * effectiveInfluence;
                }
            }

            _cursorOffset = Vector3.Lerp(_cursorOffset, desiredCursorOffset,
                Time.deltaTime * _cursorSmoothing);

            // ADS zoom — scale offset to bring camera closer; scoped zooms in further.
            float zoomFactor = Mathf.Lerp(1f, DevCheats.AdsZoomFactor, _adsAmount)
                * Mathf.Lerp(1f, DevCheats.ScopeZoomMul, scope);
            var effectiveOffset = _offset * zoomFactor;

            var desiredPos = _target.position + _cursorOffset + effectiveOffset;
            transform.position = Vector3.Lerp(transform.position, desiredPos,
                Time.deltaTime * _followSpeed);

            // Gunplay A.3 — additive shake offset AFTER follow lerp so it doesn't
            // get smoothed away. Empty offset (no active shake) → no-op.
            if (_shake != null)
                transform.position += _shake.GetCurrentOffset();

            transform.rotation = Quaternion.Euler(_pitch, 0f, 0f);

            // ADS vignette
            if (_vignette != null)
            {
                _vignette.intensity.value = Mathf.Lerp(
                    _baseVignetteIntensity, DevCheats.AdsVignetteIntensity, _adsAmount);
            }

            _obstacleHider?.Refresh();
        }
    }
}
