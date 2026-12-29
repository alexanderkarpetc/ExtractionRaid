using System.Collections.Generic;
using Adapters;
using Constants;
using Dev;
using Session;
using State;
using UnityEngine;

namespace View
{
    public class BotPresenter
    {
        readonly Dictionary<EId, BotView> _views = new();
        readonly Dictionary<EId, BotAbilityView> _abilityViews = new();
        readonly Dictionary<string, GameObject> _prefabCache = new();

        // CharacterHitFx of bodies handed off to ragdoll. EntityHit + EntityDied for a
        // one-shot kill arrive in the same tick; RagdollPresenter (which runs first)
        // releases the body before BotPresenter sees the EntityHit, so _views lookup
        // misses. We keep the surviving CharacterHitFx here so the kill still leaves
        // a decal on the corpse. Entries become null when the body GO is destroyed
        // after ragdoll Lifetime — pruned lazily on lookup.
        readonly Dictionary<EId, CharacterHitFx> _releasedHitFx = new();

        public void LateTick(RaidSession session)
        {
            if (session == null) return;

            var events = session.ConsumeEvents();

            foreach (var e in events.All)
            {
                switch (e.Type)
                {
                    case RaidEventType.BotSpawned:
                        SpawnView(e.Id, e.Position, e.StringPayload, session);
                        break;
                    case RaidEventType.BotDespawned:
                        DespawnView(e.Id);
                        break;
                    case RaidEventType.EntityDamaged:
                        if (_views.TryGetValue(e.Id, out var damagedView))
                            damagedView.OnDamaged(e.CurrentHp, e.MaxHp);
                        break;
                    case RaidEventType.ArmorBroken:
                        if (_views.TryGetValue(e.Id, out var armorView))
                        {
                            bool isHelmet = e.Damage > 0.5f;
                            if (isHelmet)
                            {
                                var helmet = armorView.DetachHelmetModel();
                                if (helmet != null)
                                    ArmorBreakHelper.FlyOffHelmet(helmet);
                            }
                            else
                            {
                                armorView.ClearArmorModel();
                            }
                        }
                        break;
                    case RaidEventType.EntityHit:
                        if (_views.TryGetValue(e.Id, out var hitView))
                        {
                            ApplyHitFlash(hitView, e);
                        }
                        else if (_releasedHitFx.TryGetValue(e.Id, out var releasedFx))
                        {
                            // Body just handed off to ragdoll this tick (one-shot kill).
                            if (releasedFx == null) _releasedHitFx.Remove(e.Id);
                            else ApplyHitFlash(releasedFx, e);
                        }
                        break;
                }
            }

            foreach (var bot in session.RaidState.Bots)
            {
                if (_views.TryGetValue(bot.Id, out var view))
                {
                    view.SetDormant(bot.IsDormant);
                    if (bot.IsDormant) continue;

                    float hp = 0f, maxHp = 0f;
                    if (session.RaidState.HealthMap.TryGetValue(bot.Id, out var health))
                    {
                        hp = health.CurrentHp;
                        maxHp = health.MaxHp;
                    }
                    view.SyncFromState(bot, hp, maxHp);
                    if (bot.IsRemote) SyncRemoteLook(view, bot, hp, maxHp, session.RaidState);

                    if (bot.Ability != null)
                    {
                        // Medics heal the boss without a damage event.
                        view.OnDamaged(hp, maxHp);
                        SyncAbilityView(view, bot, session.RaidState.ElapsedTime);
                    }

                    // Sync armor bar
                    if (session.RaidState.ArmorMap.TryGetValue(bot.Id, out var armorSlots))
                    {
                        float helmetDur = armorSlots.Helmet?.DurabilityPercent ?? 0f;
                        float vestDur = armorSlots.BodyArmor?.DurabilityPercent ?? 0f;
                        view.UpdateArmor(helmetDur, vestDur);
                    }
                }
            }
        }

        void SyncAbilityView(BotView view, BotEntityState bot, float now)
        {
            if (!_abilityViews.TryGetValue(bot.Id, out var abilityView) || abilityView == null)
                _abilityViews[bot.Id] = abilityView = BotAbilityView.Create(view.transform);
            bool visible = bot.IsVisibleToPlayer || !DevCheats.FOVEnabled || DevCheats.ForceShowAllBots;
            abilityView.Sync(bot, now, visible);
        }

        // Arena: remote characters swap guns, heal and change armor without local events.
        static void SyncRemoteLook(BotView view, BotEntityState bot, float hp, float maxHp, RaidState state)
        {
            view.SyncWeapon(bot.Weapon);
            view.OnDamaged(hp, maxHp);
            if (!bot.Remote.IsPlayer) return;

            state.ArmorMap.TryGetValue(bot.Id, out var armor);
            view.SwapHelmetModel(ArmorPrefab(armor?.HelmetDefinitionId, armor?.Helmet));
            view.SwapArmorModel(ArmorPrefab(armor?.BodyArmorDefinitionId, armor?.BodyArmor));
            if (armor == null) view.UpdateArmor(0f, 0f);
        }

        static string ArmorPrefab(string definitionId, ArmorState armor)
        {
            if (armor == null || armor.IsBroken || string.IsNullOrEmpty(definitionId)) return null;
            return ItemDefinition.Get(definitionId)?.ArmorPrefabId;
        }

        void SpawnView(EId id, Vector3 position, string typeId, RaidSession session)
        {
            if (!BotConstants.TryGetConfig(typeId, out var config))
                return;

            // Tier 4a: bot weapon entity already built by BotSpawnSystem (Builder pipeline).
            // Look it up so visual mesh resolves через Delivery._weaponPrefab + payload, not
            // legacy WeaponPrefabId Resources.Load.
            WeaponEntityState weapon = null;
            for (int i = 0; i < session.RaidState.Bots.Count; i++)
            {
                if (session.RaidState.Bots[i].Id == id)
                {
                    weapon = session.RaidState.Bots[i].Weapon;
                    break;
                }
            }

            // 1. Shell (View + Collider)
            var shellPrefab = GetPrefab(config.PrefabId);
            if (shellPrefab == null) return;

            var shellGo = Object.Instantiate(shellPrefab, position, Quaternion.identity);
            var view = shellGo.GetComponent<BotView>();
            if (view == null)
                view = shellGo.AddComponent<BotView>();

            // 2. Body as child (CharacterBody + visual mesh).
            // Direct override (set by BotTypeConfigAsset) takes priority over Resources.Load by id.
            var bodyPrefab = BotConstants.GetBodyPrefabOverride(typeId);
            if (bodyPrefab == null && !string.IsNullOrEmpty(config.BodyPrefabId))
                bodyPrefab = GetPrefab("Bodies/" + config.BodyPrefabId);
            if (bodyPrefab != null)
            {
                var bodyGo = Object.Instantiate(bodyPrefab, shellGo.transform);
                bodyGo.transform.localPosition = Vector3.zero;
                bodyGo.transform.localRotation = Quaternion.identity;

                var body = bodyGo.GetComponent<CharacterBody>();
                if (body != null)
                    view.BindBody(body);
            }

            view.Initialize(id, typeId, weapon, config.MaxHp);
            view.GizmoVisionRange = config.VisionRange;
            view.GizmoVisionAngle = config.VisionAngle;

            // Authoritative layer assignment — CharacterBody prefab is authored on Player
            // layer (shared з player); override до Bot per-instance so raycast filters
            // distinguish player from bots.
            LayerUtils.SetLayerRecursively(shellGo, LayerUtils.Bot);

            // Show the armor the bot actually wears: a pool or an override may have picked
            // something other than the fixed ids in its config.
            session.RaidState.ArmorMap.TryGetValue(id, out var armor);
            view.SwapHelmetModel(ArmorPrefab(armor?.HelmetDefinitionId, armor?.Helmet));
            view.SwapArmorModel(ArmorPrefab(armor?.BodyArmorDefinitionId, armor?.BodyArmor));

            _views[id] = view;
        }

        /// <summary>
        /// Look up a bot's <see cref="CharacterBody"/> by EId for cross-presenter access
        /// (FlinchPresenter уses це для spine IK lean). Returns false якщо no view, no body,
        /// or already despawned.
        /// </summary>
        public bool TryGetCharacterBody(EId botId, out CharacterBody body)
        {
            body = null;
            if (!_views.TryGetValue(botId, out var view) || view == null) return false;
            body = view.Body;
            return body != null;
        }

        void DespawnView(EId id)
        {
            _abilityViews.Remove(id); // the object is a child of the bot view
            if (_views.TryGetValue(id, out var view))
            {
                Object.Destroy(view.gameObject);
                _views.Remove(id);
            }
        }

        GameObject GetPrefab(string prefabId)
        {
            if (_prefabCache.TryGetValue(prefabId, out var cached))
                return cached;

            var prefab = Resources.Load<GameObject>("Prefabs/" + prefabId);
            if (prefab == null)
                Debug.LogError($"[BotPresenter] Prefab not found: Prefabs/{prefabId}");

            _prefabCache[prefabId] = prefab;
            return prefab;
        }

        public void Dispose()
        {
            foreach (var kvp in _views)
            {
                if (kvp.Value != null)
                    Object.Destroy(kvp.Value.gameObject);
            }
            _views.Clear();
        }

        /// <summary>
        /// Gunplay A.9 — release character body GO from bot's view hierarchy for ragdoll
        /// transfer. Detaches body from shell, removes BotView from tracking dict, destroys
        /// shell. Caller (typically <see cref="RagdollPresenter"/>) reparents returned body
        /// + activates ragdoll. Returns false if bot has no view (already despawned).
        /// </summary>
        public bool TryReleaseCharacterBody(EId botId, out GameObject bodyGameObject)
        {
            bodyGameObject = null;
            if (!_views.TryGetValue(botId, out var view) || view == null) return false;
            if (view.Body == null)
            {
                // No body bound — destroy shell only, return false.
                Object.Destroy(view.gameObject);
                _views.Remove(botId);
                return false;
            }

            bodyGameObject = view.Body.gameObject;
            // Detach body so subsequent shell destroy doesn't take ragdoll з собою.
            // Preserve world-space pose — character keeps its current animation pose at moment of death.
            bodyGameObject.transform.SetParent(null, worldPositionStays: true);

            // Stash the surviving hit-fx so any EntityHit emitted in the same tick
            // (e.g. the killing shot itself) still routes a decal onto the corpse.
            var hitFx = bodyGameObject.GetComponent<CharacterHitFx>();
            if (hitFx != null) _releasedHitFx[botId] = hitFx;

            Object.Destroy(view.gameObject);
            _views.Remove(botId);
            return true;
        }

        // Gunplay A.2 + 2026-05-05 VibeCharacterShader — pick flash color per hit kind,
        // route rim flash + bullet decal to BotView. Ricochet skips decal: bullet bounced
        // off helmet, no flesh wound to mark.
        static void ApplyHitFlash(BotView view, RaidEvent e)
        {
            var cfg = ViewCheats.Config?.HitFlash;
            if (cfg == null || !cfg.Enabled) return;
            if (!ResolveHitKind(e, cfg, out var color, out var isRicochet)) return;
            color = TintForArchetype(color, e.Archetype);
            view.TriggerHitFlash(color, cfg.Intensity, cfg.Duration, cfg.EmissionBoost);
            if (!isRicochet) view.AddHitDecal(e.Position, DecalTintForArchetype(e.Archetype));
        }

        // Direct path for bodies already released to ragdoll (one-shot kills) — bypasses
        // the destroyed BotView and writes straight into the surviving CharacterHitFx.
        static void ApplyHitFlash(CharacterHitFx fx, RaidEvent e)
        {
            var cfg = ViewCheats.Config?.HitFlash;
            if (cfg == null || !cfg.Enabled) return;
            if (!ResolveHitKind(e, cfg, out var color, out var isRicochet)) return;
            color = TintForArchetype(color, e.Archetype);
            fx.TriggerRimFlash(color, cfg.Intensity, cfg.Duration);
            if (!isRicochet) fx.AddHitDecal(e.Position, DecalTintForArchetype(e.Archetype));
        }

        // A2 — blend rim flash toward laser tint при laser hit. Keeps kill/headshot/ricochet
        // hierarchy intact (priority colors still readable), просто додає payload character.
        static Color TintForArchetype(Color baseColor, State.PayloadArchetypeKey archetype)
        {
            if (archetype != State.PayloadArchetypeKey.Laser) return baseColor;
            var cfg = ViewCheats.Config?.ImpactVfx;
            if (cfg == null || !cfg.Enabled) return baseColor;
            return Color.Lerp(baseColor, cfg.LaserRimFlashTint, cfg.LaserRimFlashBlend);
        }

        // Per-decal tint pushed into shader's _HitDecalColors array. Ballistic returns
        // clear (alpha=0) → shader uses material _HitDecalColor (red blood). Laser returns
        // ImpactVfx.LaserDecalTint with alpha=1 → shader uses per-decal scorch color.
        static Color DecalTintForArchetype(State.PayloadArchetypeKey archetype)
        {
            if (archetype != State.PayloadArchetypeKey.Laser) return default;
            var cfg = ViewCheats.Config?.ImpactVfx;
            if (cfg == null || !cfg.Enabled) return default;
            // Force alpha = 1 so shader recognizes "use this color" вибір.
            var c = cfg.LaserDecalTint; c.a = 1f;
            return c;
        }

        // RaidEventBuffer.EntityHit packs:
        //   CurrentHp = isHeadshot ? 1 : 0
        //   MaxHp     = isKill     ? 1 : 0
        //   KillerId.Value = isRicochet ? 1 : 0
        //   Position  = hitPoint (world space)
        // Priority: Ricochet > Kill > Headshot > Normal — ricochet ловиться першим
        // бо there's no damage taken (different kind of feedback).
        static bool ResolveHitKind(RaidEvent e, ViewCheatsHitFlashSection cfg,
                                   out Color color, out bool isRicochet)
        {
            bool isHeadshot = e.CurrentHp > 0.5f;
            bool isKill     = e.MaxHp     > 0.5f;
            isRicochet      = e.KillerId.Value == 1;
            if      (isRicochet) color = cfg.RicochetColor;
            else if (isKill)     color = cfg.KillColor;
            else if (isHeadshot) color = cfg.HeadshotColor;
            else                 color = cfg.NormalColor;
            return true;
        }
    }
}
