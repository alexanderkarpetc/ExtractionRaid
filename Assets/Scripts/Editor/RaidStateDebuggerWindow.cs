using System.Collections.Generic;
using ApplicationCore;
using Constants;
using State;
using Systems;
using UnityEditor;
using UnityEngine;

namespace Editor
{
    public class RaidStateDebuggerWindow : EditorWindow
    {
        Vector2 _scrollPos;

        bool _foldPlayer = true;
        bool _foldPlayerWeapon;
        bool _foldPlayerHotbar;
        bool _foldBots = true;
        bool _foldProjectiles;
        bool _foldGrenades;
        bool _foldGroundItems;
        bool _foldInventory;
        bool _foldHealthMap;
        bool _foldStatusEffects;
        bool _foldLootables;
        bool _foldWorkbenches;
        bool _foldDeployPoints;
        bool _foldNpcs;

        readonly Dictionary<int, bool> _botFolds = new();
        readonly Dictionary<int, bool> _projFolds = new();
        readonly Dictionary<int, bool> _grenadeFolds = new();
        readonly Dictionary<int, bool> _lootableFolds = new();

        [MenuItem("Raid/Raid State Debugger")]
        static void Open()
        {
            GetWindow<RaidStateDebuggerWindow>("Raid State Debugger");
        }

        void Update()
        {
            if (EditorApplication.isPlaying)
                Repaint();
        }

        void OnGUI()
        {
            if (!EditorApplication.isPlaying)
            {
                EditorGUILayout.HelpBox("Enter Play Mode to inspect Raid State.", MessageType.Info);
                return;
            }

            RaidState state;
            try
            {
                var session = App.Instance?.RaidSession;
                if (session == null)
                {
                    EditorGUILayout.HelpBox("No active raid session.", MessageType.Warning);
                    return;
                }

                state = session.RaidState;
            }
            catch
            {
                EditorGUILayout.HelpBox("App not initialized.", MessageType.Warning);
                return;
            }

            if (state == null)
            {
                EditorGUILayout.HelpBox("RaidState is null.", MessageType.Warning);
                return;
            }

            _scrollPos = EditorGUILayout.BeginScrollView(_scrollPos);

            DrawGeneral(state);
            DrawArena(state);
            DrawPlayer(state);
            DrawBots(state);
            DrawProjectiles(state);
            DrawGrenades(state);
            DrawGroundItems(state);
            DrawInventory(state);
            DrawHealthMap(state);
            DrawStatusEffects(state);
            DrawLootables(state);
            DrawWorkbenches(state);
            DrawDeployPoints(state);
            DrawNpcs(state);

            EditorGUILayout.EndScrollView();
        }

        // ── General ──────────────────────────────────────────────

        void DrawGeneral(RaidState state)
        {
            EditorGUILayout.LabelField("General", EditorStyles.boldLabel);
            Field("Elapsed Time", $"{state.ElapsedTime:F2}s");
            Field("Player kills", state.PlayerKills);
            Field("Damage dealt", state.PlayerDamageDealt);
            Field("Raid Clock", Systems.RaidTimerSystem.HasClock(state)
                ? $"{Systems.RaidTimerSystem.TimeRemaining(state):F1}s left of {state.RaidDurationSeconds:F0}s"
                : "no limit");
            Field("Is Running", state.IsRunning);
            Field("Projectiles", state.Projectiles.Count);
            foreach (var c in state.PlasmaCharges)
                Field($"Plasma {c.Owner} → {c.Target}", $"{c.Hits} decay {c.NextDecay:F2}");
            foreach (var a in state.PlasmaAreas)
                Field($"Plasma {a.Owner} @ {a.Center}", $"r {a.Radius:F1} start {a.Start:F2} end {a.End:F2} tick {a.NextTick:F2} dmg {a.TickDamage:F1}");
            Field("Range DPS", state.RangeDps);
            Field("Range damage", state.RangeDamage);
            Field("Range first hit", state.RangeFirstHitTime);
            Field("Range last hit", state.RangeLastHitTime);
            Field("Grenades", state.Grenades.Count);
            Field("Bots", state.Bots.Count);
            if (state.Cleaner != null)
                Field("Cleaner", $"{state.Cleaner.RouteMode} · {state.Cleaner.Phase} · {state.Cleaner.Position} · {state.Cleaner.Remaining:F1}s");
            Field("Ground Items", state.GroundItems.Count);
            EditorGUILayout.Space(4);
        }

        // ── Arena ────────────────────────────────────────────────

        void DrawArena(RaidState state)
        {
            var arena = state.Arena;
            if (arena == null) return;

            EditorGUILayout.LabelField("Arena", EditorStyles.boldLabel);
            Field("Peer", $"{arena.LocalPeerId} ({(arena.IsHost ? "host" : "client")}), {arena.LocalTeam}");
            Field("Match", $"#{arena.MatchIndex} {arena.Phase}, winner {arena.Winner}");
            Field("Score", $"blue {arena.BlueScore} : {arena.RedScore} red, to {arena.TargetScore}");
            Field("Respawn At", $"{arena.RespawnAt:F1}s");
            Field("Restart At", $"{arena.RestartAt:F1}s");
            if (arena.IsHost)
                Field("Next Bot / Crate", $"{arena.NextBotSpawnAt:F1}s / {arena.NextCrateSpawnAt:F1}s");
            Field("Crates Tracked", arena.CrateSpawnTimes.Count);
            Field("Player Entities", arena.EntityPeers.Count);
            Field("Last Attackers", arena.LastAttackers.Count);
            Field("Kill Feed", arena.KillFeed.Count);
            foreach (var player in arena.Players)
                Field(player.Name, $"{player.Team}: {player.PlayerKills} players, {player.BotKills} bots, {player.Deaths} deaths");
            EditorGUILayout.Space(4);
        }

        // ── Player ───────────────────────────────────────────────

        void DrawPlayer(RaidState state)
        {
            var p = state.PlayerEntity;
            _foldPlayer = EditorGUILayout.Foldout(_foldPlayer, "Player", true, EditorStyles.foldoutHeader);
            if (!_foldPlayer) return;

            EditorGUI.indentLevel++;

            if (p == null)
            {
                EditorGUILayout.LabelField("(no player)");
                EditorGUI.indentLevel--;
                return;
            }

            Field("Id", p.Id);
            Field("Position", p.Position);
            Field("Velocity", p.Velocity);
            Field("Facing", p.FacingDirection);
            Field("Aim", p.AimDirection);
            Field("Raw Aim Point", p.RawAimPoint);
            Field("Weapon Aim Point", p.WeaponAimPoint);
            Field("Aim Visual Point", p.AimVisualPoint);
            if (p.ScopeReveal > 0f || p.ScopeRadius > 0f)
            {
                Field("Scope Reveal", $"{p.ScopeReveal:F2}");
                Field("Scope Radius", $"{p.ScopeRadius:F1}m");
                Field("Scope Center", p.ScopeCenter);
                Field("Aim Spring Vel", $"{p.WeaponAimVelocity.magnitude:F2}");
            }
            Field("Selected Slot", p.SelectedHotbarSlot);
            Field("Pending Slot", p.PendingHotbarSlot);
            Field("Is Rolling", p.IsRolling);
            if (p.IsRolling)
            {
                Field("Roll Direction", p.RollDirection);
                Field("Roll Start", $"{p.RollStartTime:F2}s");
            }

            Field("Roll Cooldown End", $"{p.RollCooldownEndTime:F2}s");
            Field("Grenade Mode", p.IsInGrenadeMode);
            Field("Grenade Charging", p.GrenadeThrowCharging);
            Field("Grenade Target Dist", p.GrenadeTargetDistance);
            Field("Selected Grenade", p.SelectedGrenade);
            for (int i = 0; i < Constants.GrenadeCatalog.Count; i++)
            {
                var spec = Constants.GrenadeCatalog.Get((GrenadeType)i);
                Field($"{spec.Type} Count", InventorySystem.CountItems(App.Instance.Player.Inventory, spec.ItemId));
            }
            Field("Using Medkit", p.IsUsingMedkit);
            if (p.IsUsingMedkit)
            {
                float delayRemaining = Mathf.Max(0f,
                    MedConstants.UseDelay - (state.ElapsedTime - p.MedkitUseStartTime));
                Field("Medkit Healing", p.MedkitHealingActive);
                if (!p.MedkitHealingActive)
                    Field("Medkit Delay", $"{delayRemaining:F2}s");
                Field("Active Slot", p.ActiveMedkitSlot);
            }
            Field("Medkit Count", CountMedkits(App.Instance.Player.Inventory));
            Field("Using Bandage", p.IsUsingBandage);
            if (p.IsUsingBandage)
            {
                float remaining = Mathf.Max(0f,
                    Constants.StatusEffectConstants.BandageUseTime - (state.ElapsedTime - p.BandageUseStartTime));
                Field("Bandage Remaining", $"{remaining:F2}s");
                Field("Active Bandage Slot", p.ActiveBandageSlot);
            }
            Field("Bandage Count", CountBandages(App.Instance.Player.Inventory));
            Field("Bleeding", StatusEffectActive(state, p.Id, State.StatusEffectType.Bleeding));
            Field("LootTargetId", p.LootTargetId != EId.None ? p.LootTargetId.ToString() : "None");
            Field("CraftTargetId", p.CraftTargetId != EId.None ? p.CraftTargetId.ToString() : "None");
            Field("DeployTargetId", p.DeployTargetId != EId.None ? p.DeployTargetId.ToString() : "None");
            Field("NpcTargetId", p.NpcTargetId != EId.None ? p.NpcTargetId.ToString() : "None");
            Field("IsQuestLogOpen", p.IsQuestLogOpen);
            Field("IsNotesOpen", p.IsNotesOpen);
            Field("IsInMenu", p.IsInMenu);
            Field("Sprinting", p.IsSprinting);
            Field("Stamina", $"{p.Stamina:F1} / {p.MaxStamina:F0}");
            Field("Exhausted", p.IsExhausted);
            Field("Active QuickSlot", p.ActiveQuickSlot == PlayerEntityState.InventoryUseQuickSlot
                ? "Inventory Use"
                : p.ActiveQuickSlot >= 0
                    ? $"{p.ActiveQuickSlot + InventoryState.QuickSlotKeyOffset} (slot {App.Instance.Player.Inventory.QuickSlotBindings[p.ActiveQuickSlot]})"
                    : "None");
            Field("QuickSlot Held", p.QuickSlotHeld);

            DrawHealth(p.Id, state.HealthMap);

            // Equipped weapon
            _foldPlayerWeapon = EditorGUILayout.Foldout(_foldPlayerWeapon,
                p.EquippedWeapon != null
                    ? $"Equipped Weapon [{p.EquippedWeapon.PrefabId}]"
                    : "Equipped Weapon [none]",
                true);
            if (_foldPlayerWeapon && p.EquippedWeapon != null)
            {
                EditorGUI.indentLevel++;
                DrawWeapon(p.EquippedWeapon, state.ElapsedTime);
                EditorGUI.indentLevel--;
            }

            // Hotbar
            _foldPlayerHotbar = EditorGUILayout.Foldout(_foldPlayerHotbar, "Hotbar", true);
            if (_foldPlayerHotbar)
            {
                EditorGUI.indentLevel++;
                for (int i = 0; i < PlayerEntityState.HotbarSize; i++)
                {
                    var w = p.Hotbar[i];
                    string sel = i == p.SelectedHotbarSlot ? " ◄" : "";
                    Field($"[{i + 1}]", w != null ? $"{w.PrefabId}{sel}" : $"[empty]{sel}");
                }

                EditorGUI.indentLevel--;
            }

            EditorGUI.indentLevel--;
            EditorGUILayout.Space(4);
        }

        // ── Bots ─────────────────────────────────────────────────

        void DrawBots(RaidState state)
        {
            _foldBots = EditorGUILayout.Foldout(_foldBots,
                $"Bots ({state.Bots.Count})", true, EditorStyles.foldoutHeader);
            if (!_foldBots) return;

            EditorGUI.indentLevel++;

            for (int i = 0; i < state.Bots.Count; i++)
            {
                var bot = state.Bots[i];
                int key = bot.Id.Value;

                if (!_botFolds.ContainsKey(key)) _botFolds[key] = false;
                _botFolds[key] = EditorGUILayout.Foldout(_botFolds[key],
                    $"[{bot.TypeId}] {bot.Id}", true);

                if (!_botFolds[key]) continue;

                EditorGUI.indentLevel++;

                if (bot.IsRemote)
                    Field("Remote", $"peer {bot.Remote.OwnerPeer}, {(bot.Remote.IsPlayer ? "player" : "bot")}, " +
                                    $"{bot.Team} {bot.DisplayName}, sprint {bot.Remote.IsSprinting}, samples {bot.Remote.Samples.Count}");
                Field("Position", bot.Position);
                Field("Velocity", bot.Velocity);
                Field("Aim Dir", bot.AimDirection);
                Field("Visible", $"{bot.IsVisibleToPlayer} ({bot.VisibilityFactor:F2})");
                Field("Dormant", bot.IsDormant);
                Field("Is Rolling", bot.IsRolling);
                if (bot.IsRolling)
                {
                    Field("Roll Direction", bot.RollDirection);
                    Field("Roll Start", $"{bot.RollStartTime:F2}s");
                }

                Field("Roll CD End", $"{bot.RollCooldownEndTime:F2}s");

                DrawHealth(bot.Id, state.HealthMap);

                if (bot.Weapon != null)
                {
                    Field("Weapon", bot.Weapon.PrefabId);
                }

                // Intents
                EditorGUILayout.LabelField("Intents", EditorStyles.miniLabel);
                EditorGUI.indentLevel++;
                Field("WantsToFire", bot.WantsToFire);
                Field("WantsToDodge", bot.WantsToDodge);
                Field("WantsToHeal", bot.WantsToHeal);
                Field("WantsToThrowGrenade", bot.WantsToThrowGrenade);
                EditorGUI.indentLevel--;

                if (bot.Ability != null) DrawAbility(bot.Ability, state.ElapsedTime);

                // Blackboard
                var bb = bot.Blackboard;
                if (bb != null)
                {
                    EditorGUILayout.LabelField("Blackboard", EditorStyles.miniLabel);
                    EditorGUI.indentLevel++;
                    Field("Status", bb.DebugStatus ?? "—");
                    Field("HasTarget", bb.HasTarget);
                    Field("CanSeeTarget", bb.CanSeeTarget);
                    Field("Inside Combat View", bb.IsInsideEngagementView);
                    if (bb.HasTarget)
                    {
                        Field("Distance", $"{bb.DistanceToTarget:F1}");
                        Field("Last Known Pos", bb.LastKnownTargetPos);
                        Field("IsAlert", bb.IsAlert);
                    }
                    if (bb.VisionAwareness01 > 0f && bb.VisionAwareness01 < 1f)
                        Field("Vision Awareness", $"{bb.VisionAwareness01:P0}");

                    // Personality (rolled per spawn)
                    Field("Personality", $"react ×{bb.ReactionTimeMult:F2}  acc ×{bb.AccuracyMult:F2}  aggr ×{bb.Aggression:F2}  head {bb.HeadshotChance:P0}");

                    if (bb.EffectiveAccuracy > 0f)
                        Field("Eff. Accuracy", $"{bb.EffectiveAccuracy:F2} (settle {bb.AimSettle01:P0})");
                    if (bb.BurstShotsLeft > 0)
                        Field("Burst Left", bb.BurstShotsLeft);
                    else if (bb.NextBurstTime > state.ElapsedTime)
                        Field("Burst Pause", $"{bb.NextBurstTime - state.ElapsedTime:F2}s");
                    if (bb.HealCastEndTime >= 0f)
                        Field("Heal Cast", $"{Mathf.Max(0f, bb.HealCastEndTime - state.ElapsedTime):F1}s left");
                    if (bb.SearchEndTime >= 0f)
                        Field("Searching", $"{Mathf.Max(0f, bb.SearchEndTime - state.ElapsedTime):F1}s left");
                    if (bb.CoverPhase != CoverPhase.None)
                    {
                        Field("Cover Phase", bb.CoverPhase.ToString());
                        Field("Cover Point", bb.CoverPoint);
                        Field("Cover Peek", bb.CoverPeekPos);
                        if (bb.CoverPhaseEndTime > state.ElapsedTime)
                            Field("Cover Timer", $"{bb.CoverPhaseEndTime - state.ElapsedTime:F1}s");
                    }

                    if (bb.HealCooldownTimer > 0f)
                        Field("Heal CD", $"{bb.HealCooldownTimer:F1}s");
                    if (bb.LastDamageTime > -900f)
                    {
                        float timeSinceDmg = state.ElapsedTime - bb.LastDamageTime;
                        Field("Time Since Damage", $"{timeSinceDmg:F1}s");
                    }

                    Field("Medkits", bb.MedkitsRemaining);
                    Field("IsDodging", bb.IsDodging);
                    Field("Grenades", bb.GrenadesRemaining);
                    if (bb.GrenadeThrowDelayTimer >= 0f)
                        Field("Grenade Delay", $"{bb.GrenadeThrowDelayTimer:F2}s");
                    if (bb.GrenadeCooldownTimer > 0f)
                        Field("Grenade CD", $"{bb.GrenadeCooldownTimer:F1}s");
                    EditorGUI.indentLevel--;
                }

                EditorGUI.indentLevel--;
            }

            EditorGUI.indentLevel--;
            EditorGUILayout.Space(4);
        }

        // ── Projectiles ──────────────────────────────────────────

        void DrawProjectiles(RaidState state)
        {
            _foldProjectiles = EditorGUILayout.Foldout(_foldProjectiles,
                $"Projectiles ({state.Projectiles.Count})", true, EditorStyles.foldoutHeader);
            if (!_foldProjectiles) return;

            EditorGUI.indentLevel++;

            for (int i = 0; i < state.Projectiles.Count; i++)
            {
                var proj = state.Projectiles[i];
                int key = proj.Id.Value;

                if (!_projFolds.ContainsKey(key)) _projFolds[key] = false;

                float age = state.ElapsedTime - proj.SpawnTime;
                string header = $"{proj.Id} → Owner({proj.OwnerId.Value})  [{age:F1}s / {proj.Lifetime:F1}s]";

                _projFolds[key] = EditorGUILayout.Foldout(_projFolds[key], header, true);
                if (!_projFolds[key]) continue;

                EditorGUI.indentLevel++;
                Field("Position", proj.Position);
                Field("Origin", proj.Origin);
                Field("Pattern", proj.Pattern.ToString());
                Field("Direction", proj.Direction);
                Field("Speed", proj.Speed);
                Field("Damage", proj.Damage);
                Field("Impact Impulse", proj.ImpactImpulse);
                Field("Pierce Remaining", proj.PierceRemaining);
                Field("Last Pierced", proj.LastPiercedId.Value);
                EditorGUI.indentLevel--;
            }

            EditorGUI.indentLevel--;
            EditorGUILayout.Space(4);
        }

        // ── Grenades ──────────────────────────────────────────────

        void DrawGrenades(RaidState state)
        {
            _foldGrenades = EditorGUILayout.Foldout(_foldGrenades,
                $"Grenades ({state.Grenades.Count})", true, EditorStyles.foldoutHeader);
            if (!_foldGrenades) return;

            EditorGUI.indentLevel++;

            for (int i = 0; i < state.Grenades.Count; i++)
            {
                var g = state.Grenades[i];
                int key = g.Id.Value;

                if (!_grenadeFolds.ContainsKey(key)) _grenadeFolds[key] = false;

                float fuseRemaining = Mathf.Max(0f, g.FuseTime - (state.ElapsedTime - g.SpawnTime));
                string header = $"{g.Id} {g.Type} → Owner({g.OwnerId.Value})  [fuse {fuseRemaining:F1}s]";

                _grenadeFolds[key] = EditorGUILayout.Foldout(_grenadeFolds[key], header, true);
                if (!_grenadeFolds[key]) continue;

            EditorGUI.indentLevel++;
            Field("Damage", g.Damage);
                Field("Explosion Radius", g.ExplosionRadius);
                Field("Impact Time", g.ImpactTime < 0f ? "In flight" : $"{g.ImpactTime:F2}s");
                EditorGUI.indentLevel--;
            }

            for (int i = 0; i < state.FireZones.Count; i++)
            {
                var zone = state.FireZones[i];
                Field($"Fire {zone.Id} r={zone.Radius:F1}",
                    $"{zone.Position} owner {zone.OwnerId}, {Mathf.Max(0f, zone.EndTime - state.ElapsedTime):F1}s left");
            }

            EditorGUI.indentLevel--;
            EditorGUILayout.Space(4);
        }

        // ── Ground Items ─────────────────────────────────────────

        void DrawGroundItems(RaidState state)
        {
            _foldGroundItems = EditorGUILayout.Foldout(_foldGroundItems,
                $"Ground Items ({state.GroundItems.Count})", true, EditorStyles.foldoutHeader);
            if (!_foldGroundItems) return;

            EditorGUI.indentLevel++;

            foreach (var item in state.GroundItems)
            {
                Field(item.DisplayName, item.Position);
                if (item.IsBehindWall) Field("  Behind Wall", true);
                if (item.CurrentDurability >= 0f)
                    Field("  Durability", $"{item.CurrentDurability:0.#} / {item.MaxDurability:0.#}");
            }

            EditorGUI.indentLevel--;
            EditorGUILayout.Space(4);
        }

        // ── Inventory ────────────────────────────────────────────

        void DrawInventory(RaidState state)
        {
            var inv = App.Instance?.Player?.Inventory;
            _foldInventory = EditorGUILayout.Foldout(_foldInventory, "Inventory", true, EditorStyles.foldoutHeader);
            if (!_foldInventory || inv == null) return;

            EditorGUI.indentLevel++;

            for (int i = 0; i < InventoryState.WeaponSlotCount; i++)
            {
                var item = inv.WeaponSlots[i];
                Field($"Weapon [{i}]", item != null ? FormatWeaponItem(item) : "[empty]");
            }

            if (state.PlayerEntity != null && state.ArmorMap.TryGetValue(state.PlayerEntity.Id, out var worn))
            {
                Field("Helmet factory max", (worn.Helmet?.FactoryDurability ?? 0f).ToString());
                Field("Body factory max", (worn.BodyArmor?.FactoryDurability ?? 0f).ToString());
            }
            Field("Helmet", inv.HelmetSlot != null ? inv.HelmetSlot.DisplayName : "[empty]");
            Field("Body Armor", inv.BodyArmorSlot != null ? inv.BodyArmorSlot.DisplayName : "[empty]");

            int backpackCount = 0;
            for (int i = 0; i < InventoryState.BackpackSize; i++)
            {
                if (inv.Backpack[i] != null) backpackCount++;
            }

            EditorGUILayout.LabelField($"Backpack ({backpackCount}/{InventoryState.BackpackSize})",
                EditorStyles.miniLabel);

            EditorGUI.indentLevel++;
            for (int i = 0; i < InventoryState.BackpackSize; i++)
            {
                var item = inv.Backpack[i];
                if (item == null) continue;
                var def = item.Definition;
                string label = def != null && def.IsStackable
                    ? $"{item.DisplayName} ({item.StackCount}/{def.MaxStackSize})"
                    : item.DisplayName;
                Field($"[{i}]", label);
            }

            EditorGUI.indentLevel--;

            EditorGUILayout.LabelField("Quick Slots", EditorStyles.miniLabel);
            EditorGUI.indentLevel++;
            for (int qi = 0; qi < InventoryState.QuickSlotCount; qi++)
            {
                int keyNum = qi + InventoryState.QuickSlotKeyOffset;
                int boundSlot = inv.QuickSlotBindings[qi];
                if (boundSlot >= 0)
                {
                    var boundItem = inv.Backpack[boundSlot];
                    Field($"[{keyNum}]", boundItem != null
                        ? $"Backpack[{boundSlot}] → {boundItem.DisplayName}"
                        : $"Backpack[{boundSlot}] → (empty)");
                }
                else
                {
                    Field($"[{keyNum}]", "[unbound]");
                }
            }
            EditorGUI.indentLevel--;

            EditorGUI.indentLevel--;
            EditorGUILayout.Space(4);
        }

        // ── Health Map ───────────────────────────────────────────

        void DrawHealthMap(RaidState state)
        {
            _foldHealthMap = EditorGUILayout.Foldout(_foldHealthMap,
                $"Health Map ({state.HealthMap.Count})", true, EditorStyles.foldoutHeader);
            if (!_foldHealthMap) return;

            EditorGUI.indentLevel++;

            foreach (var kvp in state.HealthMap)
            {
                var h = kvp.Value;
                string status = h.IsAlive ? "Alive" : "Dead";
                Field($"{kvp.Key}", $"{h.CurrentHp:F0} / {h.MaxHp:F0}  [{status}]");
            }

            EditorGUI.indentLevel--;
            EditorGUILayout.Space(4);
        }

        // ── Status Effects ───────────────────────────────────

        void DrawStatusEffects(RaidState state)
        {
            int totalEffects = 0;
            foreach (var kvp in state.StatusEffects)
                totalEffects += kvp.Value.Count;

            _foldStatusEffects = EditorGUILayout.Foldout(_foldStatusEffects,
                $"Status Effects ({totalEffects})", true, EditorStyles.foldoutHeader);
            if (!_foldStatusEffects) return;

            EditorGUI.indentLevel++;

            foreach (var kvp in state.StatusEffects)
            {
                var effects = kvp.Value;
                if (effects.Count == 0) continue;

                string entityLabel = kvp.Key == state.PlayerEntity?.Id ? $"{kvp.Key} (Player)" : kvp.Key.ToString();

                for (int i = 0; i < effects.Count; i++)
                {
                    float duration = state.ElapsedTime - effects[i].AppliedTime;
                    string left = effects[i].EndTime > 0f
                        ? $", {Mathf.Max(0f, effects[i].EndTime - state.ElapsedTime):F1}s left" : "";
                    Field(entityLabel, $"{effects[i].Type} ({duration:F1}s{left}) from {effects[i].SourceId}");
                }
            }

            EditorGUI.indentLevel--;
            EditorGUILayout.Space(4);
        }

        // ── Workbenches ─────────────────────────────────────────

        void DrawWorkbenches(RaidState state)
        {
            _foldWorkbenches = EditorGUILayout.Foldout(_foldWorkbenches,
                $"Workbenches [{state.Workbenches.Count}]");
            if (!_foldWorkbenches) return;

            EditorGUI.indentLevel++;
            for (int i = 0; i < state.Workbenches.Count; i++)
            {
                var wb = state.Workbenches[i];
                Field($"[{i}] Id={wb.Id}", wb.Position);
                Field("Interaction center", wb.InteractionCenter);
                Field("Interaction size", wb.InteractionSize);
                Field("Interaction rotation", wb.InteractionRotation.eulerAngles);
                Field("Player in interaction zone", wb.IsPlayerInInteractionZone);
            }
            EditorGUI.indentLevel--;
            EditorGUILayout.Space(4);
        }

        // ── Deploy Points ───────────────────────────────────────

        void DrawDeployPoints(RaidState state)
        {
            _foldDeployPoints = EditorGUILayout.Foldout(_foldDeployPoints,
                $"Deploy Points [{state.DeployPoints.Count}]");
            if (!_foldDeployPoints) return;

            EditorGUI.indentLevel++;
            for (int i = 0; i < state.DeployPoints.Count; i++)
            {
                var dp = state.DeployPoints[i];
                Field($"[{i}] Id={dp.Id}", dp.Position);
            }
            EditorGUI.indentLevel--;
            EditorGUILayout.Space(4);
        }

        // ── NPCs ────────────────────────────────────────────────

        void DrawNpcs(RaidState state)
        {
            _foldNpcs = EditorGUILayout.Foldout(_foldNpcs,
                $"NPCs [{state.Npcs.Count}]");
            if (!_foldNpcs) return;

            EditorGUI.indentLevel++;
            for (int i = 0; i < state.Npcs.Count; i++)
            {
                var npc = state.Npcs[i];
                Field($"[{i}] {npc.NpcId} (Id={npc.Id})", npc.Position);
            }
            EditorGUI.indentLevel--;
            EditorGUILayout.Space(4);
        }

        // ── Shared helpers ───────────────────────────────────────

        void DrawWeapon(WeaponEntityState w, float elapsedTime)
        {
            Field("Id", w.Id);
            Field("PrefabId", w.PrefabId);
            // Tier 8.x*: payload = weapon base (root), delivery = barrel insert (child).
            Field("BasePrefab",   w.BasePrefab   != null ? w.BasePrefab.name   : "<null — assembly failed>");
            Field("BarrelPrefab", w.BarrelPrefab != null ? w.BarrelPrefab.name : "<null — assembly failed>");

            // Phase status with remaining timer
            string phaseStatus;
            switch (w.Phase)
            {
                case State.WeaponPhase.Cooldown:
                    float cdRemaining = Mathf.Max(0f, w.Stats.FireInterval - (elapsedTime - w.PhaseStartTime));
                    phaseStatus = cdRemaining > 0.001f ? $"Cooldown ({cdRemaining:F2}s)" : "Ready";
                    break;
                case State.WeaponPhase.Equipping:
                    float eqRemaining = Mathf.Max(0f, w.Stats.EquipTime - (elapsedTime - w.PhaseStartTime));
                    phaseStatus = $"Equipping ({eqRemaining:F2}s)";
                    break;
                case State.WeaponPhase.Unequipping:
                    float uqRemaining = Mathf.Max(0f, w.Stats.UnequipTime - (elapsedTime - w.PhaseStartTime));
                    phaseStatus = $"Unequipping ({uqRemaining:F2}s)";
                    break;
                case State.WeaponPhase.Reloading:
                    float rlRemaining = Mathf.Max(0f, AmmoSystem.ReloadStepTime(w) - (elapsedTime - w.PhaseStartTime));
                    phaseStatus = $"Reloading ({rlRemaining:F2}s)";
                    break;
                default:
                    phaseStatus = w.Phase.ToString();
                    break;
            }

            Field("Phase", phaseStatus);

            // Composition identity (null-equivalent for non-builder weapons)
            if (!string.IsNullOrEmpty(w.PayloadCore.DefinitionId))
                Field("Payload", $"{w.PayloadCore.DefinitionId} ({w.PayloadCore.Rarity})");
            if (!string.IsNullOrEmpty(w.DeliveryCore.DefinitionId))
                Field("Delivery", $"{w.DeliveryCore.DefinitionId} ({w.DeliveryCore.Rarity})");
            if (w.HasExotic)
                Field("Exotic", w.ExoticMod.DefinitionId);
            if (w.Attachments != null && w.Attachments.Length > 0)
                Field("Mods", string.Join(", ", System.Array.ConvertAll(w.Attachments, a => a.DefinitionId)));

            Field("EquipTime", w.Stats.EquipTime);
            Field("UnequipTime", w.Stats.UnequipTime);

            if (!string.IsNullOrEmpty(w.AmmoType))
            {
                Field("AmmoType", w.AmmoType);
                Field("AmmoId", w.AmmoId);
                Field("Magazine", $"{w.AmmoInMagazine} / {w.Stats.MagazineSize}");
                Field("ReloadTime", w.Stats.ReloadTime);
            }

            Field("FireInterval", w.Stats.FireInterval);
            Field("Projectiles/Shot", w.Stats.ProjectilesPerShot);
            Field("SpreadAngle", $"{w.Stats.SpreadAngle}°");
            Field("Proj Speed", w.Stats.ProjectileSpeed);
            Field("Proj Lifetime", w.Stats.ProjectileLifetime);
            Field("Proj Damage", w.Stats.Damage);
            Field("Impact Impulse", w.Stats.ImpactImpulse);
            Field("ConeHalfAngle", $"{w.Stats.ConeHalfAngle}°");
            Field("BodyRotSpeed", w.Stats.BodyRotationSpeed);
            Field("AimFollowSharpness", w.Stats.AimFollowSharpness);
        }

        void DrawHealth(EId id, Dictionary<EId, HealthState> healthMap)
        {
            if (!healthMap.TryGetValue(id, out var h)) return;

            var rect = EditorGUILayout.GetControlRect(false, EditorGUIUtility.singleLineHeight);
            float labelW = EditorGUIUtility.labelWidth;

            var labelRect = new Rect(rect.x, rect.y, labelW, rect.height);
            var barRect = new Rect(rect.x + labelW, rect.y, rect.width - labelW, rect.height);

            EditorGUI.LabelField(labelRect, "Health");

            float ratio = h.MaxHp > 0f ? h.CurrentHp / h.MaxHp : 0f;
            EditorGUI.ProgressBar(barRect, ratio,
                $"{h.CurrentHp:F0} / {h.MaxHp:F0}  [{(h.IsAlive ? "Alive" : "Dead")}]");
        }

        static void Field(string label, object value)
        {
            EditorGUILayout.LabelField(label, value?.ToString() ?? "null");
        }

        static void Field(string label, Vector3 v)
        {
            EditorGUILayout.LabelField(label, $"({v.x:F2}, {v.y:F2}, {v.z:F2})");
        }

        static void Field(string label, bool value)
        {
            EditorGUILayout.LabelField(label, value ? "✓" : "✗");
        }

        static int CountBandages(InventoryState inventory)
        {
            int count = 0;
            for (int i = 0; i < InventoryState.BackpackSize; i++)
                if (inventory.Backpack[i]?.DefinitionId == "Bandage") count++;
            return count;
        }

        static bool StatusEffectActive(RaidState state, EId entityId, State.StatusEffectType type)
        {
            return Systems.StatusEffectSystem.HasEffect(state, entityId, type);
        }

        static void DrawAbility(BotAbilityState ability, float now)
        {
            EditorGUILayout.LabelField("Boss / Escort", EditorStyles.miniLabel);
            EditorGUI.indentLevel++;
            if (ability.LeaderId.IsValid)
                Field("Leader", $"{ability.LeaderId}, slot {ability.SquadSlot}, flank done {ability.FlankDone}");
            Field("Squad", $"{ability.SquadAlive} alive, order {ability.Order}, enraged {ability.Enraged}, rallies {ability.RalliesDone}");
            Field("Ability", ability.Phase == BotAbilityPhase.None
                ? $"ready in {Mathf.Max(0f, ability.NextAbilityTime - now):F1}s"
                : $"{ability.Phase}, {Mathf.Max(0f, ability.PhaseEndTime - now):F1}s left");
            Field("Next Order / Volley / Panic",
                $"{ability.NextOrderTime:F1} / {ability.NextVolleyTime:F1} / {ability.NextPanicTime:F1}");
            if (ability.Phase == BotAbilityPhase.Volley)
                Field("Volley", $"{ability.VolleyLeft} left, next {ability.NextThrowTime:F1}");
            if (ability.Phase == BotAbilityPhase.Aim)
                Field("Shots Left", ability.ShotsLeft);
            if (ability.Phase == BotAbilityPhase.Windup || ability.Phase == BotAbilityPhase.Charge)
                Field("Dash", $"to {ability.Point}");
            Field("Telegraph / Cue", $"{ability.Telegraph} {ability.TelegraphProgress:P0} / {ability.Cue}");
            EditorGUI.indentLevel--;
        }

        static int CountMedkits(InventoryState inventory)
        {
            int count = 0;
            for (int i = 0; i < InventoryState.BackpackSize; i++)
                if (inventory.Backpack[i]?.DefinitionId == "Medkit") count++;
            return count;
        }

        static void Field(string label, float value)
        {
            EditorGUILayout.LabelField(label, $"{value:F2}");
        }

        static void Field(string label, int value)
        {
            EditorGUILayout.LabelField(label, value.ToString());
        }

        void DrawLootables(RaidState state)
        {
            _foldLootables = EditorGUILayout.Foldout(_foldLootables,
                $"Lootables [{state.Lootables.Count}]");
            if (!_foldLootables) return;

            EditorGUI.indentLevel++;
            for (int i = 0; i < state.Lootables.Count; i++)
            {
                var loot = state.Lootables[i];
                int key = loot.Id.GetHashCode();
                if (!_lootableFolds.ContainsKey(key)) _lootableFolds[key] = false;

                string containerTag = loot.IsContainer ? (loot.IsOpened ? " [Opened]" : " [Container]") : " [Corpse]";
                _lootableFolds[key] = EditorGUILayout.Foldout(_lootableFolds[key],
                    $"[{i}] {loot.TypeId}{containerTag} (Id={loot.Id})");
                if (!_lootableFolds[key]) continue;

                EditorGUI.indentLevel++;
                Field("IsContainer", loot.IsContainer);
                if (loot.IsContainer) Field("IsOpened", loot.IsOpened);
                Field("IsBehindWall", loot.IsBehindWall);
                Field("Position", loot.Position.ToString("F1"));
                if (loot.Inventory != null)
                {
                    for (int w = 0; w < InventoryState.WeaponSlotCount; w++)
                    {
                        var wi = loot.Inventory.WeaponSlots[w];
                        Field($"Weapon[{w}]", wi != null ? FormatWeaponItem(wi) : "(empty)");
                    }
                    for (int b = 0; b < InventoryState.BackpackSize; b++)
                    {
                        var bi = loot.Inventory.Backpack[b];
                        if (bi != null)
                            Field($"Backpack[{b}]", $"{bi.DefinitionId} x{bi.StackCount}");
                    }
                }
                EditorGUI.indentLevel--;
            }
            EditorGUI.indentLevel--;
        }

        static string FormatWeaponItem(State.ItemState item)
        {
            if (item == null) return "(empty)";
            if (!item.HasWeaponConfiguration) return item.DefinitionId;
            var cfg = item.WeaponConfiguration;
            var exotic = cfg.Exotic.HasValue ? $" +{cfg.Exotic.Value.DefinitionId}" : string.Empty;

            var mods = string.Empty;
            if (cfg.Attachments != null && cfg.Attachments.Length > 0)
            {
                var parts = new System.Collections.Generic.List<string>(cfg.Attachments.Length);
                foreach (var a in cfg.Attachments)
                    if (!string.IsNullOrEmpty(a.DefinitionId))
                        parts.Add($"{a.Slot}:{a.DefinitionId}");
                if (parts.Count > 0) mods = $", mods=[{string.Join(", ", parts)}]";
            }

            return $"{item.DefinitionId} [{cfg.Payload.DefinitionId}/{cfg.Payload.Rarity}, " +
                   $"{cfg.Delivery.DefinitionId}/{cfg.Delivery.Rarity}{exotic}, mag={cfg.AmmoInMagazine} {cfg.AmmoId}{mods}]";
        }
    }
}
