using Constants;
using Dev;
using UnityEngine;

namespace View
{
    /// <summary>
    /// Shared character visual attachment logic — weapon, armor, roll animation,
    /// and weapon-wall pullback.
    /// Lives on the character MODEL prefab. PlayerView/BotView delegate to this.
    ///
    /// Execution order > 1000 so LateUpdate runs AFTER AppBootstrap.LateUpdate
    /// (which writes _weaponPivot.rotation via presenters). Otherwise the pullback
    /// SphereCast reads stale forward vectors and lags one frame behind aim.
    /// </summary>
    [DefaultExecutionOrder(2000)]
    public class CharacterBody : MonoBehaviour
    {
        [SerializeField] Transform _weaponPivot;
        [SerializeField] Transform _helmetSlot;
        [SerializeField] Transform _armorSlot;
        [SerializeField] Transform _capsuleVisual;
        [SerializeField] Animator _animator;
        [SerializeField] TwoBoneIK _rightHandIK; // optional; solves right hand → weapon RightHandGrip
        [SerializeField] Transform _swaySourceBone; // optional; spine/chest bone to drive weapon sway

        const int CharacterEquipmentRenderQueue = 2999; // Transparent-1: after x-ray, before normal transparents.

        // Stagger / flinch (B.4) — spine chain refs. Resolved lazily on first access если
        // serialized fields порожні: walk skeleton до bones named "Spine", "Neck", "Head".
        // Optional — null tolerated (FlinchPresenter degrades gracefully if missing).
        [SerializeField] Transform _spineBone;
        [SerializeField] Transform _neckBone;
        [SerializeField] Transform _headBone;
        bool _flinchBonesResolved;

        public Transform SpineBone { get { ResolveFlinchBones(); return _spineBone; } }
        public Transform NeckBone  { get { ResolveFlinchBones(); return _neckBone;  } }
        public Transform HeadBone  { get { ResolveFlinchBones(); return _headBone;  } }

        void ResolveFlinchBones()
        {
            if (_flinchBonesResolved) return;
            _flinchBonesResolved = true;
            if (_spineBone == null) _spineBone = FindDeepChild(transform, "Spine");
            if (_neckBone  == null) _neckBone  = FindDeepChild(transform, "Neck");
            if (_headBone  == null) _headBone  = FindDeepChild(transform, "Head");
        }

        string _currentWeaponPrefabId;
        GameObject _currentBarrelPrefab;
        GameObject _currentWeaponModel;
        WeaponView _currentWeaponView;

        string _currentHelmetPrefabId;
        GameObject _currentHelmetModel;

        string _currentArmorPrefabId;
        GameObject _currentArmorModel;

        bool _wasRollingLastFrame;
        bool _wasMovingLastFrame;

        static readonly int RollTriggerHash = Animator.StringToHash("Roll");
        int _hasRollParam = -1; // -1 unknown, 0 no, 1 yes — controllers without "Roll" skip it silently

        bool HasRollParam()
        {
            // parameterCount is 0 until the controller is bound/initialized — don't cache that.
            if (_hasRollParam < 0 && _animator.parameterCount > 0)
            {
                _hasRollParam = 0;
                foreach (var p in _animator.parameters)
                    if (p.nameHash == RollTriggerHash && p.type == AnimatorControllerParameterType.Trigger)
                    { _hasRollParam = 1; break; }
            }
            return _hasRollParam == 1;
        }

        // Solution 3a: WeaponPivot pullback
        Vector3 _weaponPivotRestLocalPos;
        bool _weaponPivotRestCached;
        static readonly RaycastHit[] PullbackHitBuffer = new RaycastHit[16];

        // Throttling / LOD state
        float _pullbackCheckTimer; // accumulator for throttled physics queries
        float _lastClosestDistance = float.PositiveInfinity; // persisted between throttled casts
        float _lastPivotDistFromOrigin; // pivot-along-ray distance for the last cast

        // Body sway: EMA-tracked baseline of bone local position (character-space)
        Vector3 _swayBaselineLocal;
        bool _swayBaselineInitialized;

        // Is this the player? Set by PlayerPresenter after instantiation. Bots = false → throttled.
        bool _isPlayerPullback;

#if UNITY_EDITOR
        // Debug gizmo state (last raycast result) — editor only
        Vector3 _gizmoOrigin;
        Vector3 _gizmoForward;
        float _gizmoRayLength;
        float _gizmoRadius;
        bool _gizmoHit;
        Vector3 _gizmoHitPoint;
        float _gizmoRetract;
#endif

        // ── Public access ──────────────────────────────────

        public Transform WeaponPivot => _weaponPivot;
        public WeaponView WeaponView => _currentWeaponView;

        /// <summary>
        /// Mark this body as the local player. Enables every-frame pullback updates;
        /// otherwise the body is throttled to a low rate (LOD for distant bots).
        /// </summary>
        public void SetIsPlayerPullback(bool isPlayer) => _isPlayerPullback = isPlayer;

        void Awake()
        {
            // Cache WeaponPivot rest pose deterministically — before any code (weapon swap,
            // ADS, recoil) can mutate its localPosition. This avoids the "rest = retracted"
            // foot-gun if a future refactor writes to pivot.localPosition before LateUpdate.
            if (_weaponPivot != null)
            {
                _weaponPivotRestLocalPos = _weaponPivot.localPosition;
                _weaponPivotRestCached = true;
            }
        }
        public Transform MuzzlePoint => _currentWeaponView != null ? _currentWeaponView.MuzzlePoint : null;
        public Animator Animator => _animator;

        public void SyncAnimatorState(bool isRolling, Vector3 velocity, float maxSpeed)
        {
            bool isMoving = velocity.sqrMagnitude > 0.01f;

            if (_animator == null)
            {
                _wasRollingLastFrame = isRolling;
                _wasMovingLastFrame = isMoving;
                return;
            }

            // Locomotion blend tree expects normalized strafe/forward in character-local space.
            // Body is rotated to FacingDirection (aim), so local X = strafe, Z = forward.
            // Damped SetFloat smooths Idle↔Run transitions without needing separate animator states.
            float invMax = maxSpeed > 0.001f ? 1f / maxSpeed : 0f;
            var localVel = transform.InverseTransformDirection(velocity);
            float damp = DevCheats.Config.Player.LocomotionBlendDampTime;
            _animator.SetFloat("SpeedX", Mathf.Clamp(localVel.x * invMax, -1f, 1f), damp, Time.deltaTime);
            _animator.SetFloat("SpeedY", Mathf.Clamp(localVel.z * invMax, -1f, 1f), damp, Time.deltaTime);

            // Roll: one-shot state entered from Any State (see Editor/Character01RollAnimSetup).
            if (HasRollParam())
            {
                if (isRolling && !_wasRollingLastFrame)
                    _animator.SetTrigger(RollTriggerHash);
                else if (!isRolling && _wasRollingLastFrame)
                    _animator.ResetTrigger(RollTriggerHash);
            }

            _wasRollingLastFrame = isRolling;
            _wasMovingLastFrame = isMoving;
        }

        // ── Weapon ─────────────────────────────────────────

        /// <summary>
        /// Tier 8.x* — equip composed weapon. Two prefabs:
        ///   <paramref name="basePrefab"/> = payload (weapon root, hand-held base)
        ///   <paramref name="barrelPrefab"/> = delivery (barrel insert)
        /// Pipeline: instantiate base as weapon root → WeaponView.AttachDelivery(barrel) →
        /// barrel становиться child of base's DeliverySocket. RightHandGrip resolves on base.
        /// Returns the new WeaponView (or null if assembly failed).
        /// </summary>
        public WeaponView SwapWeaponModel(GameObject basePrefab, GameObject barrelPrefab, string prefabIdForTracking = null, bool plasma = false)
        {
            if (_currentWeaponModel != null)
                Destroy(_currentWeaponModel);

            _currentWeaponPrefabId = prefabIdForTracking ?? basePrefab?.name;
            _currentBarrelPrefab = barrelPrefab;
            _currentWeaponView = null;

            if (basePrefab == null || _weaponPivot == null)
                return null;

            _currentWeaponModel = Instantiate(basePrefab, _weaponPivot);
            _currentWeaponModel.transform.localPosition = Vector3.zero;
            _currentWeaponModel.transform.localRotation = Quaternion.identity;

            _currentWeaponView = _currentWeaponModel.GetComponent<WeaponView>();
            if (plasma) _currentWeaponView?.TintPlasmaReceiver();
            _currentWeaponView?.AttachDelivery(barrelPrefab);

            if (_rightHandIK != null)
                _rightHandIK.SetTarget(FindDeepChild(_currentWeaponModel.transform, "RightHandGrip"));

            return _currentWeaponView;
        }

        public void ClearWeaponModel()
        {
            if (_currentWeaponModel != null)
                Destroy(_currentWeaponModel);

            _currentWeaponPrefabId = null;
            _currentBarrelPrefab = null;
            _currentWeaponModel = null;
            _currentWeaponView = null;

            if (_rightHandIK != null)
                _rightHandIK.SetTarget(null);
        }

        /// <summary>
        /// Body sway: sample a living bone (spine/chest) in character-local space, subtract an
        /// EMA-tracked baseline. The delta IS the sway — natural oscillation that auto-recenters
        /// when the character stops moving. Added additively to the pullback target so both
        /// effects coexist. Character-local space means body rotation (facing aim) doesn't count
        /// as sway — only animation-driven bone motion does.
        /// </summary>
        Vector3 ComputeBodySwayOffset()
        {
            var cfg = DevCheats.Config.Player;
            if (!cfg.WeaponSwayEnabled || _swaySourceBone == null) return Vector3.zero;

            Vector3 bonePosLocal = transform.InverseTransformPoint(_swaySourceBone.position);

            if (!_swayBaselineInitialized)
            {
                _swayBaselineLocal = bonePosLocal;
                _swayBaselineInitialized = true;
                return Vector3.zero;
            }

            float tau = Mathf.Max(0.05f, cfg.WeaponSwayAvgTime);
            float alpha = 1f - Mathf.Exp(-Time.deltaTime / tau);
            _swayBaselineLocal = Vector3.Lerp(_swayBaselineLocal, bonePosLocal, alpha);

            return (bonePosLocal - _swayBaselineLocal) * cfg.WeaponSwayWeight;
        }

        static Transform FindDeepChild(Transform parent, string name)
        {
            if (parent.name == name) return parent;
            for (int i = 0; i < parent.childCount; i++)
            {
                var found = FindDeepChild(parent.GetChild(i), name);
                if (found != null) return found;
            }
            return null;
        }

        static void ConfigureEquipmentXRayIgnore(GameObject root)
        {
            if (root == null) return;

            LayerUtils.SetLayerRecursively(root, LayerUtils.CharacterEquipment);

            var renderers = root.GetComponentsInChildren<Renderer>(true);
            foreach (var renderer in renderers)
            {
                var materials = renderer.materials;
                for (int i = 0; i < materials.Length; i++)
                {
                    if (materials[i] != null)
                        materials[i].renderQueue = CharacterEquipmentRenderQueue;
                }
            }
        }

        public string CurrentWeaponPrefabId => _currentWeaponPrefabId;
        public GameObject CurrentBarrelPrefab => _currentBarrelPrefab;

        // ── Helmet ─────────────────────────────────────────

        public void SwapHelmetModel(string prefabId)
        {
            if (prefabId == _currentHelmetPrefabId) return;
            ClearHelmetModel();
            _currentHelmetPrefabId = prefabId;
            if (string.IsNullOrEmpty(prefabId) || _helmetSlot == null) return;

            var prefab = Resources.Load<GameObject>("Prefabs/Armor/" + prefabId);
            if (prefab == null)
            {
                Debug.LogWarning($"[CharacterBody] Helmet prefab not found: Prefabs/Armor/{prefabId}");
                return;
            }

            _currentHelmetModel = Instantiate(prefab, _helmetSlot);
            _currentHelmetModel.transform.localPosition = Vector3.zero;
            _currentHelmetModel.transform.localRotation = Quaternion.identity;
            ConfigureEquipmentXRayIgnore(_currentHelmetModel);
        }

        public void ClearHelmetModel()
        {
            if (_currentHelmetModel != null)
                Destroy(_currentHelmetModel);
            _currentHelmetPrefabId = null;
            _currentHelmetModel = null;
        }

        /// <summary>Detach helmet for fly-off effect. Returns the GO without destroying it.</summary>
        public GameObject DetachHelmetModel()
        {
            var model = _currentHelmetModel;
            _currentHelmetPrefabId = null;
            _currentHelmetModel = null;
            return model;
        }

        // ── Body Armor ─────────────────────────────────────

        public void SwapArmorModel(string prefabId)
        {
            if (prefabId == _currentArmorPrefabId) return;
            ClearArmorModel();
            _currentArmorPrefabId = prefabId;
            if (string.IsNullOrEmpty(prefabId) || _armorSlot == null) return;

            var prefab = Resources.Load<GameObject>("Prefabs/Armor/" + prefabId);
            if (prefab == null)
            {
                Debug.LogWarning($"[CharacterBody] Armor prefab not found: Prefabs/Armor/{prefabId}");
                return;
            }

            _currentArmorModel = Instantiate(prefab, _armorSlot);
            _currentArmorModel.transform.localPosition = Vector3.zero;
            _currentArmorModel.transform.localRotation = Quaternion.identity;
            ConfigureEquipmentXRayIgnore(_currentArmorModel);
        }

        public void ClearArmorModel()
        {
            if (_currentArmorModel != null)
                Destroy(_currentArmorModel);
            _currentArmorPrefabId = null;
            _currentArmorModel = null;
        }

        /// <summary>
        /// Hard visibility fallback for equipment materials that do not implement the character
        /// FoW dissolve properties. The owning view still drives soft reveal where supported.
        /// </summary>
        public void SetArmorRenderersVisible(bool visible)
        {
            SetRenderersVisible(_currentHelmetModel, visible);
            SetRenderersVisible(_currentArmorModel, visible);
        }

        static void SetRenderersVisible(GameObject root, bool visible)
        {
            if (root == null) return;
            foreach (var renderer in root.GetComponentsInChildren<Renderer>(true))
                renderer.enabled = visible;
        }

        // ── Roll animation ─────────────────────────────────

        /// <summary>Drive roll visual. Call every frame from SyncFromState.</summary>
        public void SyncRollVisual(bool isRolling, Vector3 rollDirection, Transform characterTransform)
        {
            if (_capsuleVisual != null)
                _capsuleVisual.localRotation = Quaternion.identity;
        }

        // ── Weapon pullback (Solution 3a) ───────────────────
        // Runs in LateUpdate (execution order 2000) so _weaponPivot.forward is already rotated
        // by PlayerView/BotView.SyncFromState invoked from AppBootstrap.LateUpdate (order 1000).
        // Muzzle point is a grandchild of WeaponPivot → pulling the pivot back automatically retracts
        // the muzzle flash and visible barrel, preventing wall clipping without explicit VFX suppression.
        //
        // Uses SphereCast (not Raycast) with a small radius + origin backoff:
        //   - SphereCast returns hit.distance==0 when the sphere overlaps a collider at the start —
        //     reliably catches "weapon already clipped into wall" case that Raycast misses.
        //   - Origin is offset backward along -forward so the cast starts inside the character body,
        //     never inside a wall collider (which can produce inconsistent hit results in Unity).
        //
        // Throttling: bots cast at a lower rate and skip entirely when far from the camera.
        // Lerp to current retract target runs every frame regardless, so visuals stay smooth.
        void LateUpdate()
        {
            if (_weaponPivot == null) return;

            // Cache weapon section once — avoids 9 property-chain accesses per frame.
            var cfg = DevCheats.Config.Weapon;

            float lerpAlpha = 1f - Mathf.Exp(-cfg.WeaponPullbackSpeed * Time.deltaTime);

            if (!cfg.WeaponPullbackEnabled)
            {
                _weaponPivot.localPosition = Vector3.Lerp(
                    _weaponPivot.localPosition, _weaponPivotRestLocalPos, lerpAlpha);
                _lastClosestDistance = float.PositiveInfinity;
#if UNITY_EDITOR
                _gizmoHit = false;
                _gizmoRetract = 0f;
#endif
                return;
            }

            // LOD + throttle: bots run physics queries at a low rate (and skip when far from camera).
            // Player always runs every frame for snappy first-person-like feedback.
            bool shouldCastThisFrame = _isPlayerPullback;
            if (!shouldCastThisFrame)
            {
                // Distance LOD — skip pullback physics for bots far from the camera.
                if (Camera.main != null)
                {
                    float lodSqr = cfg.BotPullbackLodDistance * cfg.BotPullbackLodDistance;
                    if ((transform.position - Camera.main.transform.position).sqrMagnitude > lodSqr)
                    {
                        _lastClosestDistance = float.PositiveInfinity;
                        _weaponPivot.localPosition = Vector3.Lerp(
                            _weaponPivot.localPosition, _weaponPivotRestLocalPos, lerpAlpha);
                        return;
                    }
                }

                _pullbackCheckTimer += Time.deltaTime;
                float tickInterval = 1f / Mathf.Max(1f, cfg.BotPullbackCheckRateHz);
                if (_pullbackCheckTimer >= tickInterval)
                {
                    _pullbackCheckTimer = 0f;
                    shouldCastThisFrame = true;
                }
            }

            float weaponLength = cfg.WeaponLength;

            if (shouldCastThisFrame)
            {
                float radius = cfg.WeaponPullbackRadius;
                float spawnHeight = DevCheats.Config.Parallax.ProjectileSpawnHeight;

                // Origin matches Solution 2 (ShootingSystem muzzle-block): player body at bullet
                // spawn height. Ensures S3a sees the SAME walls as S2 — avoids the desync where
                // the barrel would visually stick past a wall edge that the bullet ray was clamping.
                var origin = new Vector3(
                    transform.root.position.x,
                    spawnHeight,
                    transform.root.position.z);

                // Direction from body toward muzzle tip (projected at spawn height, same as S2).
                // Use MuzzlePoint if available; fall back to pivot + forward*weaponLength.
                Vector3 muzzleWorld = _currentWeaponView != null && _currentWeaponView.MuzzlePoint != null
                    ? _currentWeaponView.MuzzlePoint.position
                    : _weaponPivot.position + _weaponPivot.forward * weaponLength;
                var muzzleAtSpawnY = new Vector3(muzzleWorld.x, spawnHeight, muzzleWorld.z);

                var toMuzzle = muzzleAtSpawnY - origin;
                float bodyToMuzzleDist = toMuzzle.magnitude;
                if (bodyToMuzzleDist < 0.001f)
                {
                    _lastClosestDistance = float.PositiveInfinity;
                    _lastPivotDistFromOrigin = 0f;
                }
                else
                {
                    var rayDir = toMuzzle / bodyToMuzzleDist;
                    // Cast extends past the muzzle by weaponLength so retract math has headroom.
                    float castDist = bodyToMuzzleDist + weaponLength;

                    // Project pivot onto the ray to get its scalar distance from origin.
                    // This is the reference point for retract (retract=1 when wall is at pivot).
                    float pivotDistFromOrigin = Vector3.Dot(_weaponPivot.position - origin, rayDir);

                    // SphereCast — robust vs Raycast: catches walls even when pivot is inside a collider,
                    // and the small radius provides a "barrel width" tolerance for edge cases.
                    // Mask = walls (VisionBlockingMask) + live character shells (Player/Bot layers) so the
                    // barrel also retracts when pressed against another character — bullet then spawns at
                    // their front, not past, and projectile collision lands the hit at point-blank.
                    int pullbackMask = BotConstants.VisionBlockingMask
                                       | (1 << LayerUtils.Player)
                                       | (1 << LayerUtils.Bot);
                    int count = Physics.SphereCastNonAlloc(origin, radius, rayDir, PullbackHitBuffer,
                        castDist, pullbackMask);

                    float closest = float.PositiveInfinity;
                    Vector3 closestPoint = default;
                    var selfRoot = transform.root;
                    for (int i = 0; i < count; i++)
                    {
                        var hitRoot = PullbackHitBuffer[i].collider.transform.root;
                        // Hierarchy filter: ignore own character (shell + body + armor).
                        // Tiled-wall safe (position-based filter would misclassify bricks near the player).
                        if (hitRoot == selfRoot) continue;
                        // Skip ragdolls — running over a corpse shouldn't twitch the barrel back.
                        // Live characters (PlayerView/BotView) are intentionally treated as blockers.
                        if (hitRoot.GetComponent<RagdollController>() != null) continue;

                        if (PullbackHitBuffer[i].distance < closest)
                        {
                            closest = PullbackHitBuffer[i].distance;
                            closestPoint = PullbackHitBuffer[i].point;
                        }
                    }

                    _lastClosestDistance = closest;
                    _lastPivotDistFromOrigin = pivotDistFromOrigin;

#if UNITY_EDITOR
                    _gizmoOrigin = origin;
                    _gizmoForward = rayDir;
                    _gizmoRayLength = castDist;
                    _gizmoRadius = radius;
                    _gizmoHit = !float.IsPositiveInfinity(closest);
                    _gizmoHitPoint = closestPoint;
#endif
                }
            }

            float retract = WeaponPullbackMath.ComputeRetract(
                _lastClosestDistance, _lastPivotDistFromOrigin, weaponLength);

            Vector3 swayOffset = ComputeBodySwayOffset();
            var target = _weaponPivotRestLocalPos + swayOffset + Vector3.back * (cfg.WeaponPullbackAmount * retract);
            _weaponPivot.localPosition = Vector3.Lerp(
                _weaponPivot.localPosition, target, lerpAlpha);

#if UNITY_EDITOR
            _gizmoRetract = retract;
#endif
        }

#if UNITY_EDITOR
        void OnDrawGizmosSelected()
        {
            if (!DevCheats.WeaponPullbackDebugGizmos) return;
            if (_weaponPivot == null) return;

            // Ray path (green = clear, red = retracting)
            Gizmos.color = _gizmoRetract > 0f
                ? Color.Lerp(Color.yellow, Color.red, _gizmoRetract)
                : Color.green;
            Gizmos.DrawLine(_gizmoOrigin, _gizmoOrigin + _gizmoForward * _gizmoRayLength);

            // Start sphere
            Gizmos.color = new Color(0f, 1f, 1f, 0.5f);
            Gizmos.DrawWireSphere(_gizmoOrigin, _gizmoRadius);

            // End sphere
            Gizmos.color = new Color(1f, 1f, 0f, 0.3f);
            Gizmos.DrawWireSphere(_gizmoOrigin + _gizmoForward * _gizmoRayLength, _gizmoRadius);

            if (_gizmoHit)
            {
                Gizmos.color = Color.red;
                Gizmos.DrawSphere(_gizmoHitPoint, 0.06f);
            }

            // Weapon pivot position marker
            Gizmos.color = Color.white;
            Gizmos.DrawWireCube(_weaponPivot.position, Vector3.one * 0.04f);
        }
#endif
    }
}
