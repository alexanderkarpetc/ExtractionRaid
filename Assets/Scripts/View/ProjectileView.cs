using ApplicationCore;
using State;
using UnityEngine;
using View.Audio;

namespace View
{
    public class ProjectileView : MonoBehaviour
    {
        // Shared buffer for the start-overlap probe. Size 8 covers worst-case overlap
        // count (character capsule + own armor + nearby props) without GC alloc.
        static readonly Collider[] OverlapBuffer = new Collider[8];

        public EId EId { get; private set; }
        float _damage;
        float _penetration;
        float _armorDamage;
        float _bleedChance;
        bool _hit;
        ImpactReactiveProp _impactTarget;
        RangeTargetView _rangeTarget;
        EId _targetedEntityId;
        EId _ownerId;
        FootstepSurfaceProbe _ground;
        int _piercesLeft = -1;
        EId _piercedId;

        const int MaxCastPasses = 4;

        public void Initialize(EId id, float damage, EId targetedEntityId = default,
            float penetration = 0f, float armorDamage = 0f, float bleedChance = 0f,
            EId ownerId = default, FootstepSurfaceProbe ground = null)
        {
            _ground = ground;
            _hit = false;
            _rangeTarget = null;
            _impactTarget = null;
            _piercesLeft = -1;
            _piercedId = default;
            EId = id;
            _damage = damage;
            _penetration = penetration;
            _armorDamage = armorDamage;
            _bleedChance = bleedChance;
            _targetedEntityId = targetedEntityId;
            _ownerId = ownerId;
        }

        public void SyncFromState(ProjectileEntityState state)
        {
            if (_hit) return;
            // Piercing budget is read once: state decrements it a tick later, after the hit lands.
            if (_piercesLeft < 0) _piercesLeft = state.PierceRemaining;

            var oldPos = transform.position;
            var newPos = state.Position;
            float hitRadius = Dev.DevCheats.ProjectileHitRadius;

            // Start-overlap probe. SphereCast skips colliders the sphere already overlaps
            // at the start (Unity behaviour — backfaces don't generate hits by default).
            // At point-blank, CharacterBody pullback can retract the muzzle inside an enemy
            // capsule, so the bullet spawns inside its target and the SphereCast below
            // would silently miss. Resolve the damageable hit directly.
            int overlapCount = Physics.OverlapSphereNonAlloc(oldPos, hitRadius, OverlapBuffer,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Collide);
            for (int i = 0; i < overlapCount; i++)
            {
                var col = OverlapBuffer[i];
                if (col == null) continue;
                if (col.GetComponent<ProjectileView>() != null) continue;
                var dmg = col.GetComponent<IDamageableView>();
                var prop = col.attachedRigidbody != null
                    ? col.attachedRigidbody.GetComponent<ImpactReactiveProp>() : null;
                if (dmg == null && (col.isTrigger || (!(prop && prop.isActiveAndEnabled) &&
                    !RangeTargetView.FindActive(col)))) continue;
                // Skip the shooter's own capsule — spawn pos sits inside it when the bot fires
                // straight forward (FeedbackRange turrets, point-blank shots). Without this gate
                // the projectile self-hits on frame 0 and stalls visually.
                if (dmg != null && dmg.EId == _ownerId) continue;
                if (dmg != null && IsPierced(dmg.EId)) continue;

                var startDelta = newPos - oldPos;
                var startNormal = startDelta.sqrMagnitude > 0.0001f
                    ? -startDelta.normalized
                    : Vector3.up;
                ReportHit(col, oldPos, startNormal);
                if (!TryPierce(dmg)) { _hit = true; return; }
            }

            var delta = newPos - oldPos;
            float dist = delta.magnitude;

            if (dist > 0.001f)
            {
                // SphereCast along movement path — small radius compensates for
                // camera-angle parallax between crosshair and bullet trajectory.
                // A piercing shot casts again from each body it passes through.
                var dir = delta / dist;
                var origin = oldPos;
                float remaining = dist;
                for (int pass = 0; pass < MaxCastPasses && remaining > 0.001f; pass++)
                {
                    // Zero is a configured point projectile. A zero-radius sphere sweep is undefined.
                    RaycastHit hit;
                    bool collided = hitRadius > 0f
                        ? Physics.SphereCast(origin, hitRadius, dir, out hit, remaining,
                            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Collide)
                        : Physics.Raycast(origin, dir, out hit, remaining,
                            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Collide);
                    if (!collided) break;

                    // Skip other projectiles + the shooter's own capsule.
                    if (hit.collider.GetComponent<ProjectileView>() != null) break;
                    var dmg = hit.collider.GetComponent<IDamageableView>();
                    if (dmg != null && dmg.EId == _ownerId) break;

                    if (dmg == null || !IsPierced(dmg.EId))
                    {
                        ReportHit(hit.collider, hit.point, hit.normal);
                        if (!TryPierce(dmg)) { _hit = true; return; }
                    }

                    float advance = Mathf.Max(hit.distance, 0.01f);
                    origin += dir * advance;
                    remaining -= advance;
                }
            }

            transform.position = newPos;
        }

        bool IsPierced(EId id) => _piercedId.Value != 0 && id == _piercedId;

        /// <summary>True when the shot keeps flying through this damageable.</summary>
        bool TryPierce(IDamageableView damageable)
        {
            if (damageable == null || _piercesLeft <= 0) return false;
            _piercesLeft--;
            _piercedId = damageable.EId;
            return true;
        }

        public void ApplyImpact(Vector3 impulse, Vector3 point)
        {
            if (_rangeTarget && _rangeTarget.isActiveAndEnabled)
                _rangeTarget.React();
            _rangeTarget = null;
            if (_impactTarget != null) _impactTarget.ApplyImpulse(impulse, point);
            _impactTarget = null;
        }

        void ReportHit(Collider other, Vector3 hitPoint, Vector3 hitNormal)
        {
            var session = App.Instance.RaidSession;
            if (session == null) return;

            var damageable = other.GetComponent<IDamageableView>();
            if (damageable != null)
            {
                session.ReportHit(new HitSignal
                {
                    ProjectileId = EId,
                    TargetId = damageable.EId,
                    Damage = _damage,
                    Penetration = _penetration,
                    ArmorDamage = _armorDamage,
                    BleedChance = _bleedChance,
                    HitPoint = hitPoint,
                    TargetedEntityId = _targetedEntityId,
                });
            }
            else
            {
                _impactTarget = other.attachedRigidbody != null
                    ? other.attachedRigidbody.GetComponent<ImpactReactiveProp>() : null;
                _rangeTarget = RangeTargetView.FindActive(other);
                session.ReportCollision(new CollisionSignal
                {
                    IsRangeTarget = _rangeTarget != null,
                    ProjectileId = EId,
                    Position = hitPoint,
                    Normal   = hitNormal,
                    SurfaceType = SurfaceAudioClassifier.Resolve(other),
                    AudioSurface = SurfaceAudioClassifier.ResolveAudio(other, hitPoint, _ground),
                });
            }
        }
    }
}
