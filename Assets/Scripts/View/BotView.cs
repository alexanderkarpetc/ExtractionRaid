using Constants;
using Dev;
using State;
using UnityEngine;

namespace View
{
    public class BotView : MonoBehaviour, IDamageableView
    {
        CharacterBody _body; // bound at runtime via BindBody()

        WorldHealthBar _healthBar;
        WorldStatusIcons _statusIcons;
        BotDebugLabel _debugLabel;

        // ── Hit feedback delegation ──────────────────────────────────
        // Lives on CharacterBody so it survives ragdoll detach (BotView gets
        // destroyed when bot dies; body GO continues into ragdoll).
        CharacterHitFx _hitFx;

        public EId EId { get; private set; }
        public string TypeId { get; private set; }
        public CharacterBody Body => _body;

        // FoW dissolve — drives the char shader's screen-space fade at the FOV boundary (soft
        // fade instead of a hard renderer pop). Get→Set preserves CharacterHitFx's decal MPB.
        static readonly int FoWDissolveId = Shader.PropertyToID("_FoWDissolveAmount");
        static readonly int FoWRevealId = Shader.PropertyToID("_FoWReveal");
        MaterialPropertyBlock _fowMpb;

        /// <summary>Bind a CharacterBody at runtime (shell+body composition).</summary>
        public void BindBody(CharacterBody body)
        {
            _body = body;
        }

        /// <summary>
        /// Tier 4a — bot visual init through Builder pipeline. Weapon мoдель композиться так
        /// само як player'а: Delivery._weaponPrefab + optional payload attachment, не legacy
        /// Resources.Load("Prefabs/Weapons/" + prefabId) шлях. Нulls tolerated — weapon може
        /// fail assembly під час migration або для test bots.
        /// </summary>
        public void Initialize(EId id, string typeId, WeaponEntityState weapon, float maxHp)
        {
            EId = id;
            TypeId = typeId;
            _healthBar = WorldHealthBar.Create(transform, maxHp);
            // Parent to HealthBar so row Y offset is "below the HP bar", not "below feet".
            _statusIcons = WorldStatusIcons.Create(_healthBar.transform, id);
            _debugLabel = BotDebugLabel.Create(transform);

            _shownWeapon = weapon;
            if (weapon != null && _body != null && weapon.BasePrefab != null)
                _body.SwapWeaponModel(weapon.BasePrefab, weapon.BarrelPrefab, weapon.PrefabId);
        }

        WeaponEntityState _shownWeapon;

        /// <summary>Arena: remote players switch guns after the view was created.</summary>
        public void SyncWeapon(WeaponEntityState weapon)
        {
            if (_body == null || ReferenceEquals(_shownWeapon, weapon)) return;
            _shownWeapon = weapon;

            if (weapon?.BasePrefab == null)
            {
                _body.ClearWeaponModel();
                return;
            }

            var model = _body.SwapWeaponModel(weapon.BasePrefab, weapon.BarrelPrefab, weapon.PrefabId);
            if (model != null) LayerUtils.SetLayerRecursively(model.gameObject, LayerUtils.Bot);
        }

        public void OnDamaged(float currentHp, float maxHp)
        {
            if (_healthBar != null)
                _healthBar.UpdateHealth(currentHp, maxHp);
        }

        public void UpdateArmor(float helmetDurPercent, float vestDurPercent)
        {
            if (_healthBar != null)
                _healthBar.UpdateArmor(helmetDurPercent, vestDurPercent);
        }

        // Gizmo data cached from state
        internal float GizmoVisionRange;
        internal float GizmoVisionAngle;
        internal bool GizmoHasTarget;
        internal Vector3 GizmoTargetPos;
        internal Vector3[] GizmoPatrolWaypoints;
        internal int GizmoPatrolIndex;

        public void SyncFromState(BotEntityState state, float currentHp, float maxHp)
        {
            // FOV visibility toggle. Renderer-based gating covers character meshes
            // (MeshRenderer / SkinnedMeshRenderer). The world health bar uses a Canvas
            // (CanvasRenderer, не Renderer) і не потрапляє у GetComponentsInChildren —
            // тягнемо її окремим SetVisible на CanvasGroup. BotDebugLabel — TextMesh +
            // MeshRenderer, ловиться loop'ом, але має власний FOV-gate з більш точними
            // умовами (показ DevCheats flags); тут шум не нашкодить.
            // FoW visibility: the character mesh now fades along the fog boundary in-shader
            // (soft screen-door dissolve), no hard renderer pop. Keep renderers enabled and drive
            // the dissolve amount; when FoW is off or force-show-all, dissolve 0 = fully opaque.
            // Health bar (Canvas — not caught by the mesh shader) stays bool-gated on raycast vis.
            bool fovActive = DevCheats.FOVEnabled && !DevCheats.ForceShowAllBots;
            float dissolve = fovActive ? 1f : 0f;
            float reveal = fovActive ? state.VisibilityFactor : 1f;
            // Shadow + through-wall silhouette dissolve in-shader too (all passes read _FoWReveal),
            // so they fade in sync with the mesh — no need to hard-toggle shadowCastingMode.
            _fowMpb ??= new MaterialPropertyBlock();
            foreach (var r in GetComponentsInChildren<Renderer>(true))
            {
                r.enabled = true;
                r.GetPropertyBlock(_fowMpb);
                _fowMpb.SetFloat(FoWDissolveId, dissolve);
                _fowMpb.SetFloat(FoWRevealId, reveal);
                r.SetPropertyBlock(_fowMpb);
            }
            _body?.SetArmorRenderersVisible(!fovActive || reveal > 0.001f);
            if (_healthBar != null)
                _healthBar.SetVisible(state.IsVisibleToPlayer || !fovActive);

            transform.position = state.Position;

            if (state.FacingDirection.sqrMagnitude > 0.001f)
                transform.rotation = Quaternion.LookRotation(state.FacingDirection, Vector3.up);

            if (_body != null)
            {
                if (_body.WeaponPivot != null && state.AimDirection.sqrMagnitude > 0.001f)
                    _body.WeaponPivot.rotation = Quaternion.LookRotation(state.AimDirection, Vector3.up);

                float maxSpeed = BotConstants.TryGetConfig(TypeId, out var botCfg) ? botCfg.ChaseSpeed : 5f;
                _body.SyncAnimatorState(state.IsRolling, state.Velocity, maxSpeed);
                _body.SyncRollVisual(state.IsRolling, state.RollDirection, transform);
            }

            if (_debugLabel != null)
                _debugLabel.UpdateLabel(state, currentHp, maxHp);

            var bb = state.Blackboard;
            GizmoHasTarget = bb.HasTarget;
            GizmoTargetPos = bb.LastKnownTargetPos;
            GizmoPatrolWaypoints = bb.PatrolWaypoints;
            GizmoPatrolIndex = bb.PatrolWaypointIndex;
        }

        // ── Hit feedback (delegates to CharacterHitFx on body) ──────

        /// <summary>
        /// Routes rim flash to the body's CharacterHitFx component. Lives on body
        /// so MPB drives survive ragdoll detach (BotView destroyed but body GO
        /// continues — CharacterHitFx Update keeps pushing per-bone decal positions).
        /// emissionBoost parameter retained для signature compat — unused.
        /// </summary>
        public void TriggerHitFlash(Color color, float intensity, float durationUnscaled, float emissionBoost)
        {
            ResolveHitFx()?.TriggerRimFlash(color, intensity, durationUnscaled);
        }

        /// <summary>
        /// Records a bullet impact at the given world position. CharacterHitFx
        /// finds the closest skeleton bone and stores the impact у that bone's
        /// local space, so decals follow live animation AND ragdoll physics.
        /// </summary>
        public void AddHitDecal(Vector3 worldPos, Color tint = default)
        {
            ResolveHitFx()?.AddHitDecal(worldPos, tint);
        }

        CharacterHitFx ResolveHitFx()
        {
            if (_hitFx == null && _body != null)
                _hitFx = _body.GetComponent<CharacterHitFx>();
            return _hitFx;
        }

        // ── Armor delegation ────────────────────────────────

        public void SwapHelmetModel(string prefabId) => _body?.SwapHelmetModel(prefabId);
        public void SwapArmorModel(string prefabId) => _body?.SwapArmorModel(prefabId);
        public void ClearHelmetModel() => _body?.ClearHelmetModel();
        public void ClearArmorModel() => _body?.ClearArmorModel();
        public GameObject DetachHelmetModel() => _body?.DetachHelmetModel();

#if UNITY_EDITOR
        void OnDrawGizmos()
        {
            var pos = transform.position + Vector3.up * 0.5f;
            var forward = transform.forward;

            DrawVisionCone(pos, forward);
            DrawTargetLine(pos);
            DrawPatrolPath();
        }

        void DrawVisionCone(Vector3 pos, Vector3 forward)
        {
            if (GizmoVisionRange <= 0f) return;

            Gizmos.color = new Color(1f, 1f, 0f, 0.3f);
            float halfAngle = GizmoVisionAngle * 0.5f;

            var leftDir = Quaternion.Euler(0f, -halfAngle, 0f) * forward;
            var rightDir = Quaternion.Euler(0f, halfAngle, 0f) * forward;

            Gizmos.DrawRay(pos, leftDir * GizmoVisionRange);
            Gizmos.DrawRay(pos, rightDir * GizmoVisionRange);

            int segments = 20;
            var prevPoint = pos + leftDir * GizmoVisionRange;
            for (int i = 1; i <= segments; i++)
            {
                float t = (float)i / segments;
                float angle = Mathf.Lerp(-halfAngle, halfAngle, t);
                var dir = Quaternion.Euler(0f, angle, 0f) * forward;
                var point = pos + dir * GizmoVisionRange;
                Gizmos.DrawLine(prevPoint, point);
                prevPoint = point;
            }
        }

        void DrawTargetLine(Vector3 pos)
        {
            if (!GizmoHasTarget) return;

            Gizmos.color = Color.red;
            Gizmos.DrawLine(pos, GizmoTargetPos + Vector3.up * 0.5f);
            Gizmos.DrawWireSphere(GizmoTargetPos + Vector3.up * 0.5f, 0.3f);
        }

        void DrawPatrolPath()
        {
            if (GizmoPatrolWaypoints == null || GizmoPatrolWaypoints.Length == 0) return;

            Gizmos.color = Color.green;
            for (int i = 0; i < GizmoPatrolWaypoints.Length; i++)
            {
                var wp = GizmoPatrolWaypoints[i];
                var next = GizmoPatrolWaypoints[(i + 1) % GizmoPatrolWaypoints.Length];
                Gizmos.DrawLine(wp + Vector3.up * 0.2f, next + Vector3.up * 0.2f);

                float sphereSize = (i == GizmoPatrolIndex) ? 0.5f : 0.2f;
                Gizmos.DrawWireSphere(wp + Vector3.up * 0.2f, sphereSize);
            }
        }
#endif
    }
}
