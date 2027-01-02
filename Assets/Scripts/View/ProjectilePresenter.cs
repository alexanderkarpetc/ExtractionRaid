using System.Collections.Generic;
using Adapters;
using Dev;
using Session;
using State;
using UnityEngine;

namespace View
{
    public class ProjectilePresenter
    {
        readonly PlasmaEffects _plasma = new();
        readonly GameObject _projectilePrefab;
        readonly GameObject _laserTrailPrefab;
        readonly GameObject _surfaceImpactPrefab;
        readonly GameObject _bodyImpactPrefab;
        readonly GameObject _headImpactPrefab;
        readonly GameObject _armorImpactPrefab;
        readonly GameObject _ricochetSparkPrefab;
        readonly Dictionary<EId, ProjectileView> _views = new();
        readonly Audio.FootstepSurfaceProbe _ground = new();

        public ProjectilePresenter()
        {
            _projectilePrefab = Resources.Load<GameObject>("Prefabs/Projectile");
            _laserTrailPrefab = Resources.Load<GameObject>("Vfx/Prefabs/Weapons/TrailBullet02");
            _surfaceImpactPrefab = Resources.Load<GameObject>("Vfx/Prefabs/Impacts/BulletImpact");
            _bodyImpactPrefab = Resources.Load<GameObject>("Vfx/Prefabs/Impacts/BodyImpact");
            _headImpactPrefab = Resources.Load<GameObject>("Vfx/Prefabs/Impacts/HeadImpact");
            _armorImpactPrefab = Resources.Load<GameObject>("Vfx/Prefabs/Impacts/ArmorImpact");
            _ricochetSparkPrefab = Resources.Load<GameObject>("Vfx/Prefabs/Impacts/RicochetSpark");

            // Fallback: if body/head not found, reuse surface
            if (_bodyImpactPrefab == null) _bodyImpactPrefab = _surfaceImpactPrefab;
            if (_headImpactPrefab == null) _headImpactPrefab = _surfaceImpactPrefab;
            if (_armorImpactPrefab == null) _armorImpactPrefab = _surfaceImpactPrefab;
            if (_ricochetSparkPrefab == null) _ricochetSparkPrefab = _surfaceImpactPrefab;

            if (_projectilePrefab == null)
                Debug.LogWarning("[ProjectilePresenter] Prefab not found at Resources/Prefabs/Projectile");
        }

        public void LateTick(RaidSession session)
        {
            if (session == null) return;

            _plasma.Draw(session.RaidState);
            var events = session.ConsumeEvents();

            foreach (var e in events.All)
            {
                switch (e.Type)
                {
                    case RaidEventType.ProjectileSpawned:
                    {
                        // Find targeted entity and combat stats from state
                        EId targeted = default;
                        EId ownerId = default;
                        float penetration = 0f;
                        float armorDamage = 0f;
                        float bleedChance = 0f;
                        foreach (var p in session.RaidState.Projectiles)
                        {
                            if (p.Id == e.Id)
                            {
                                targeted = p.TargetedEntityId;
                                ownerId = p.OwnerId;
                                penetration = p.Penetration;
                                armorDamage = p.ArmorDamage;
                                bleedChance = p.BleedChance;
                                break;
                            }
                        }
                        SpawnView(e.Id, e.Position, e.Direction, e.Damage, targeted, penetration, armorDamage, bleedChance, e.StringPayload, ownerId);
                        break;
                    }
                    case RaidEventType.ProjectileHit:
                        if (_views.TryGetValue(e.Id, out var hitView))
                            hitView.ApplyImpact(e.ImpactImpulse, e.Position);
                        SpawnImpactVfx(e.Position, e.Direction, e.StringPayload, e.Archetype);
                        break;
                    case RaidEventType.ProjectileRicochet:
                        SpawnRicochetVfx(e.Position);
                        DespawnView(e.Id);
                        break;
                    case RaidEventType.ProjectileDespawned:
                        DespawnView(e.Id);
                        break;
                }
            }

            foreach (var proj in session.RaidState.Projectiles)
            {
                if (_views.TryGetValue(proj.Id, out var view))
                {
                    // Pass targetedEntityId on first sync (Initialize only sets basics)
                    view.SyncFromState(proj);
                }
                else
                {
                    // View not yet created — will be created on next ProjectileSpawned event
                }
            }
        }

        void SpawnView(EId id, Vector3 position, Vector3 direction, float damage,
            EId targetedEntityId = default, float penetration = 0f, float armorDamage = 0f,
            float bleedChance = 0f, string payloadArchetype = null, EId ownerId = default)
        {
            if (_projectilePrefab == null) return;

            var rotation = direction.sqrMagnitude > 0.001f
                ? Quaternion.LookRotation(direction, Vector3.up)
                : Quaternion.identity;

            var go = Object.Instantiate(_projectilePrefab, position, rotation);
            var view = go.GetComponent<ProjectileView>();
            view.Initialize(id, damage, targetedEntityId, penetration, armorDamage, bleedChance, ownerId, _ground);
            _views[id] = view;

            // Per-archetype trail swap: laser uses TrailBullet02 (energy beam look),
            // ballistic keeps prefab default (TrailBullet).
            if (payloadArchetype == "Plasma") _plasma.Bolt(go);
            else if (payloadArchetype == "Laser" && _laserTrailPrefab != null)
            {
                var existingTrail = go.transform.Find("TrailBullet");
                if (existingTrail != null) Object.Destroy(existingTrail.gameObject);
                var newTrail = Object.Instantiate(_laserTrailPrefab, go.transform);
                newTrail.transform.localPosition = Vector3.zero;
                newTrail.transform.localRotation = Quaternion.identity;
            }
        }

        void SpawnImpactVfx(Vector3 position, Vector3 bulletDirection, string hitType,
            PayloadArchetypeKey archetype)
        {
            if (archetype == PayloadArchetypeKey.Plasma) return; // PlasmaEffects draws the actual blast.
            // Parse hitType format: "body:0.45" or "head:0.00" or legacy "body"/"head"/"surface"
            string baseType = hitType;
            float absorption = 0f;
            int colonIdx = hitType.IndexOf(':');
            if (colonIdx >= 0)
            {
                baseType = hitType.Substring(0, colonIdx);
                float.TryParse(hitType.Substring(colonIdx + 1),
                    System.Globalization.NumberStyles.Float,
                    System.Globalization.CultureInfo.InvariantCulture,
                    out absorption);
            }

            // Orient impact prefab so its local +Z faces back toward the shooter —
            // particle systems' cones emit along +Z, so droplets spray outward
            // у напрямку звідки прилетіла куля. Surface hits keep identity rotation.
            Quaternion impactRotation = Quaternion.identity;
            if ((baseType == "body" || baseType == "head") && bulletDirection.sqrMagnitude > 0.001f)
                impactRotation = Quaternion.LookRotation(-bulletDirection, Vector3.up);

            // A2 — Laser archetype: prefer authored LaserBodyImpact/LaserHeadImpact prefab,
            // otherwise fall back to ballistic prefab з runtime recolor (Approach C hybrid).
            var impactCfg = ViewCheats.Config?.ImpactVfx;
            var surfacePrefab = impactCfg != null
                ? impactCfg.ResolveSurfaceImpact(baseType, _surfaceImpactPrefab)
                : _surfaceImpactPrefab;
            bool isLaser = archetype == PayloadArchetypeKey.Laser
                           && impactCfg != null && impactCfg.Enabled;

            // Flesh VFX — spawned when absorption < 1. For laser hits, blood spray is replaced
            // entirely by laser-flavor flash+smoke+embers (no red splatter — cauterize identity).
            if (absorption < 0.95f)
            {
                GameObject fleshPrefab;
                if (isLaser)
                {
                    fleshPrefab = baseType switch
                    {
                        "head" => impactCfg.LaserHeadImpactPrefab != null
                                    ? impactCfg.LaserHeadImpactPrefab : _headImpactPrefab,
                        "body" => impactCfg.LaserBodyImpactPrefab != null
                                    ? impactCfg.LaserBodyImpactPrefab : _bodyImpactPrefab,
                        _      => surfacePrefab,
                    };
                }
                else
                {
                    fleshPrefab = baseType switch
                    {
                        "head" => _headImpactPrefab,
                        "body" => _bodyImpactPrefab,
                        _      => surfacePrefab,
                    };
                }

                if (fleshPrefab != null)
                {
                    var go = Object.Instantiate(fleshPrefab, position, impactRotation);
                    // Scale down blood/spray when armor absorbs most damage
                    if (absorption > 0.1f)
                        go.transform.localScale *= (1f - absorption * 0.7f);

                    // Programmatic fallback: laser hit using ballistic prefab → recolor particle
                    // systems to laser flash tint. Used when authored Laser*ImpactPrefab is null.
                    bool usingLaserAuthoredPrefab = isLaser
                        && ((baseType == "head" && impactCfg.LaserHeadImpactPrefab != null)
                         || (baseType == "body" && impactCfg.LaserBodyImpactPrefab != null));
                    if (isLaser && !usingLaserAuthoredPrefab)
                        ApplyLaserTint(go, impactCfg.LaserFlashColor);

                    Object.Destroy(go, 2f);
                }
            }

            // Armor VFX (sparks) — spawned when absorption > 0.1
            if (absorption > 0.1f && _armorImpactPrefab != null)
            {
                var go = Object.Instantiate(_armorImpactPrefab, position, impactRotation);
                // Scale up sparks with more absorption
                go.transform.localScale *= (0.3f + absorption * 0.7f);
                Object.Destroy(go, 2f);
            }
        }

        // Walk all ParticleSystems on a spawned impact GO and recolor main.startColor.
        // Used коли authored LaserImpactPrefab is null — fallback "tint everything orange"
        // approximation of laser flavor.
        static void ApplyLaserTint(GameObject root, Color tint)
        {
            var systems = root.GetComponentsInChildren<ParticleSystem>(true);
            for (int i = 0; i < systems.Length; i++)
            {
                var main = systems[i].main;
                main.startColor = tint;
            }
        }

        void SpawnRicochetVfx(Vector3 position)
        {
            if (_ricochetSparkPrefab == null) return;
            var go = Object.Instantiate(_ricochetSparkPrefab, position, Quaternion.identity);
            Object.Destroy(go, 1.5f);
        }

        void DespawnView(EId id)
        {
            if (_views.TryGetValue(id, out var view))
            {
                Object.Destroy(view.gameObject);
                _views.Remove(id);
            }
        }

        public void Dispose()
        {
            foreach (var kvp in _views)
            {
                if (kvp.Value != null)
                    Object.Destroy(kvp.Value.gameObject);
            }

            _plasma.Dispose();
            _views.Clear();
        }
    }
}
