using Adapters;
using Cysharp.Threading.Tasks;
using Quests;
using Save;
using Session;
using State;
using Unity.Profiling;
using UnityEngine;
using View;
using View.Audio;
using View.Audio.Ambience;

namespace ApplicationCore
{
    public class App
    {
        public const string HideoutSceneName = "HideoutScene_V3";

        static App _instance;

        public static bool IsInitialized => _instance != null;

        public static App Instance =>
            _instance ?? throw new System.InvalidOperationException(
                "App not initialized. Ensure AppBootstrap runs first.");

        public Player Player { get; private set; }
        public RaidSession RaidSession { get; private set; }
        public bool IsInHideout { get; private set; }
        public ArenaSession Arena { get; private set; }
        string _testFightLevelId;
        public bool IsTestFight => _testFightLevelId != null;
        public QuestDatabase QuestDatabase { get; private set; }
        public CoreDefinitionDatabase CoreDefinitionDatabase { get; private set; }
        internal View.UI.WeaponIconCache WeaponIcons { get; private set; }
        public ICoreDefinitionRegistry CoreDefinitions { get; private set; }

        // Set when a raid ends (death from ProcessDeathEvents, or RequestExtraction).
        // Consumed by the end-of-raid screen; reset to None once the player returns
        // to the hideout via ReturnToHideout().
        public RaidOutcome LastRaidOutcome { get; private set; }
        public bool LastRaidTimedOut { get; private set; }
        // Extraction disposes the session before the result screen opens. KIA leaves it stopped.
        RaidStats _extractedStats;
        public RaidStats LastRaidStats => LastRaidOutcome == RaidOutcome.Extracted
            ? _extractedStats : RaidSession?.RaidState.Stats ?? default;

        int _nextEIdValue;

        public EId AllocateEId()
        {
            _nextEIdValue++;
            return new EId(_nextEIdValue);
        }

        readonly ITimeAdapter _timeAdapter;
        readonly UnityInputAdapter _inputAdapter;
        readonly INavMeshAdapter _navMeshAdapter;
        readonly IPhysicsAdapter _physicsAdapter;
        readonly UnityCombatViewportAdapter _combatViewportAdapter;
        readonly GrenadePositionAdapter _grenadePositionAdapter;
        readonly PlayerPresenter _playerPresenter;
        readonly ProjectilePresenter _projectilePresenter;
        readonly DestructiblePresenter _destructiblePresenter;
        readonly GroundItemPresenter _groundItemPresenter;
        readonly BotPresenter _botPresenter;
        public BotPresenter BotPresenter => _botPresenter;
        readonly GrenadePresenter _grenadePresenter;
        readonly LootablePresenter _lootablePresenter;
        readonly HitPausePresenter _hitPausePresenter;
        readonly CameraShakePresenter _cameraShakePresenter;
        public CameraShakePresenter CameraShakePresenter => _cameraShakePresenter;
        readonly BloodDecalPresenter _bloodDecalPresenter;
        readonly BulletHoleDecalPresenter _bulletHoleDecalPresenter;
        readonly CasingEjectorPresenter _casingEjectorPresenter;
        readonly MagazineDropPresenter _magazineDropPresenter;
        readonly RagdollPresenter _ragdollPresenter;
        readonly FlinchPresenter _flinchPresenter;
        readonly BeamFlashPresenter _beamFlashPresenter;
        readonly DamageNumberPresenter _damageNumberPresenter;
        readonly CrosshairPresenter _crosshairPresenter;
        readonly HudDamagePresenter _hudDamagePresenter;
        readonly GameAudioPresenter _gameAudioPresenter;
        readonly InteriorZonePresenter _interiorZonePresenter;
        readonly AmbiencePresenter _ambiencePresenter;
        readonly AmbientEmitterPresenter _ambientEmitterPresenter;
        readonly RandomAmbiencePresenter _randomAmbiencePresenter;
        readonly BirdReactionPresenter _birdReactionPresenter;
        readonly ReactiveAmbiencePresenter _reactiveAmbiencePresenter;
        readonly AcousticsPresenter _acousticsPresenter;
        readonly AudioListenerPresenter _audioListenerPresenter;

        App()
        {
            _timeAdapter = new UnityTimeAdapter();
            _inputAdapter = new UnityInputAdapter();
            _navMeshAdapter = new UnityNavMeshAdapter();
            _physicsAdapter = new UnityPhysicsAdapter();
            _combatViewportAdapter = new UnityCombatViewportAdapter();
            _grenadePositionAdapter = new GrenadePositionAdapter();
            _playerPresenter = new PlayerPresenter(_inputAdapter.SetMuzzlePoint);
            _projectilePresenter = new ProjectilePresenter();
            _destructiblePresenter = new DestructiblePresenter();
            _groundItemPresenter = new GroundItemPresenter();
            _botPresenter = new BotPresenter();
            _grenadePresenter = new GrenadePresenter(_grenadePositionAdapter,
                (point, speed) => _gameAudioPresenter.PlayGrenadeBounce(point, speed));
            _lootablePresenter = new LootablePresenter();
            _hitPausePresenter = new HitPausePresenter();
            _cameraShakePresenter = new CameraShakePresenter();
            _bloodDecalPresenter = new BloodDecalPresenter();
            _bulletHoleDecalPresenter = new BulletHoleDecalPresenter();
            _gameAudioPresenter = new GameAudioPresenter();
            var ambienceConfig = AmbienceConfig.LoadOrDefault();
            _interiorZonePresenter = new InteriorZonePresenter(InteriorZoneConfig.LoadOrDefault());
            _ambiencePresenter = new AmbiencePresenter(ambienceConfig);
            _ambientEmitterPresenter = new AmbientEmitterPresenter(AmbientEmitterConfig.LoadOrDefault());
            _randomAmbiencePresenter = new RandomAmbiencePresenter(RandomAmbienceConfig.LoadOrDefault(), () => _ambiencePresenter.CurrentType);
            _birdReactionPresenter = new BirdReactionPresenter(BirdReactionConfig.LoadOrDefault());
            _reactiveAmbiencePresenter = new ReactiveAmbiencePresenter(ReactiveAmbienceConfig.LoadOrDefault());
            _randomAmbiencePresenter.Suppress = _birdReactionPresenter.Suppresses;
            _acousticsPresenter = new AcousticsPresenter(AcousticsConfig.LoadOrDefault(), () => _ambiencePresenter.CurrentType);
            _audioListenerPresenter = new AudioListenerPresenter(ambienceConfig);
            _casingEjectorPresenter = new CasingEjectorPresenter(_gameAudioPresenter.PlayRifleCasing);
            _magazineDropPresenter = new MagazineDropPresenter();
            _ragdollPresenter = new RagdollPresenter();
            _flinchPresenter = new FlinchPresenter();
            _beamFlashPresenter = new BeamFlashPresenter();
            _damageNumberPresenter = new DamageNumberPresenter();
            _crosshairPresenter = new CrosshairPresenter();
            _hudDamagePresenter = new HudDamagePresenter();
            Player = new Player();

            QuestDatabase = Resources.Load<QuestDatabase>("Quests/QuestGraph");
            if (QuestDatabase == null)
                Debug.LogError("[App] QuestDatabase not found in Resources. Create a quest graph at Resources/QuestDatabase.questgraph.");

            CoreDefinitionDatabase = Resources.Load<CoreDefinitionDatabase>("WeaponBuilder/CoreDefinitionDatabase");
            if (CoreDefinitionDatabase != null)
            {
                CoreDefinitions = new DatabaseCoreDefinitionRegistry(CoreDefinitionDatabase);
                WeaponIcons = new View.UI.WeaponIconCache(CoreDefinitions);
            }
            else
            {
                // Database is not yet populated during Tier 0a. Registry stays null until
                // stub assets land in Cluster D. Runtime code that depends on the registry
                // arrives in Tier 0b; both sides tolerate null until then.
                Debug.LogWarning("[App] CoreDefinitionDatabase not found at Resources/WeaponBuilder/CoreDefinitionDatabase. " +
                                 "Weapon Builder registry will be null until the asset is created.");
            }
        }

        internal static void Initialize()
        {
            if (_instance != null)
            {
                Debug.LogWarning("[App] Already initialized.");
                return;
            }

            _instance = new App();

            LayerUtils.InitCollisionMatrix();

#if UNITY_EDITOR
            // Editor-only convenience: "Raid → Remove Save On Start" menu toggle wipes
            // the save file before load so Play Mode starts with a fresh player. Default
            // ON for dev velocity; toggle off when explicitly testing save persistence.
            // Pref key duplicated from Editor.RaidToolsMenu.RemoveSaveOnStartPrefKey
            // (Game asmdef can't reference Editor asmdef directly).
            const string removeSaveOnStartPrefKey = "ExtractionRaid.RemoveSaveOnStart";
            if (UnityEditor.EditorPrefs.GetBool(removeSaveOnStartPrefKey, false))
                SaveManager.Delete();
#endif

            var save = SaveManager.Load();
            if (save != null)
                _instance.Player.LoadFrom(save);

            Debug.Log("[App] Initialized.");
        }

        public void StartRaid(string levelId)
        {
            if (RaidSession != null && RaidSession.IsActive)
            {
                Debug.LogWarning("[App] Ending existing raid before starting new one.");
                EndRaid();
            }

            RaidSession = new RaidSession(levelId, AllocateEId, _timeAdapter, _inputAdapter,
                _navMeshAdapter, _physicsAdapter, _grenadePositionAdapter, CoreDefinitions,
                _combatViewportAdapter);
            if (Arena != null) RaidSession.AttachArena(Arena);
            RaidSession.Start();
            if (Arena == null && Systems.ShopSystem.ExpireBuybackOnEntry(Player, levelId))
                SavePlayer();

            var cam = Camera.main;
            _combatViewportAdapter.SetCamera(cam);
            if (cam != null)
            {
                _inputAdapter.SetCamera(cam);
            }

            Debug.Log($"[App] Raid started on level '{levelId}'.");
        }

        /// <summary>
        /// Network team fight. Runs on a throwaway Player, and <see cref="SavePlayer"/> is off
        /// until the app shuts down: both test windows share one save file.
        /// </summary>
        public void EnterArena()
        {
            Player = new Player();
            Arena = new ArenaSession(new NgoArenaLink(), CoreDefinitions, UseEIdRangeOfPeer);
            StartRaid(Constants.ArenaConstants.LevelId);
        }

        /// <summary>
        /// Editor-only fight on any map (docs/ai/boss-test.md). Runs on a throwaway Player and
        /// never writes the save file.
        /// </summary>
        public void EnterTestFight(string levelId)
        {
            Player = new Player();
            _testFightLevelId = levelId;
            StartRaid(levelId);
        }

        /// <summary>Starts the test fight over on the same map, with full health and a new loadout.</summary>
        public void RestartTestFight()
        {
            if (!IsTestFight) return;
            EndRaid();
            DisposePresenters();
            LastRaidOutcome = RaidOutcome.None;
            LastRaidTimedOut = false;
            SetGameplayInputBlocked(false);
            StartRaid(_testFightLevelId);
        }

        void ResetArena()
        {
            DisposePresenters();
            Player.Inventory.ClearAll();
            _nextEIdValue = 0; // leave the old peer's range, the next one may differ
            StartRaid(Constants.ArenaConstants.LevelId);
        }

        // Every peer allocates ids from its own range, so entities never clash on the wire.
        void UseEIdRangeOfPeer(int peer)
        {
            _nextEIdValue = Systems.ArenaIds.FirstOf(peer);
        }

        public void EnterHideout()
        {
            StartRaid("hideout");
            IsInHideout = true;
            Debug.Log("[App] Entered hideout.");
        }

        public UniTask DeployToRaid(string sceneName, string levelId) =>
            SceneTransition.Load(sceneName, "RAID", LeaveLevel, () => StartRaid(levelId),
                () => _randomAmbiencePresenter.PrepareAnchors());

        void LeaveLevel()
        {
            EndRaid();
            DisposePresenters();
        }

        /// <summary>
        /// Ends the current raid and marks the outcome as Extracted. Does NOT swap
        /// scenes — the end-of-raid screen takes over and routes the user to the
        /// hideout via <see cref="ReturnToHideout"/> when the player clicks Next.
        /// </summary>
        public void RequestExtraction()
        {
            if (LastRaidOutcome != RaidOutcome.None || RaidSession?.IsActive != true) return;
            _extractedStats = RaidSession.RaidState.Stats;
            LastRaidOutcome = RaidOutcome.Extracted;
            EndRaid();
            if (Arena == null) _gameAudioPresenter.QueueRaidResult(LastRaidOutcome, false);
        }

        internal void ConfirmPlayerDeath(bool timedOut)
        {
            if (LastRaidOutcome != RaidOutcome.None) return;
            LastRaidOutcome = RaidOutcome.KIA;
            LastRaidTimedOut = timedOut;
            _gameAudioPresenter.QueueRaidResult(LastRaidOutcome, timedOut);
        }

        /// <summary>
        /// Disposes raid presenters, loads the hideout scene, and re-enters hideout.
        /// Called by the end-of-raid screen's Next button after the player has seen
        /// the extraction/KIA result. Resets <see cref="LastRaidOutcome"/> on the
        /// way out so the screen doesn't re-trigger.
        /// </summary>
        public async UniTask ReturnToHideout()
        {
            if (IsTestFight)
            {
                RestartTestFight();
                return;
            }

            // EndRaid is a no-op if RaidSession was already cleared (e.g. extraction
            // path nulls it; KIA path leaves the session live so the dead body still
            // ticks while the screen is up).
            await SceneTransition.Load(HideoutSceneName, "HIDEOUT", LeaveLevel, () =>
            {
                EnterHideout();
                LastRaidOutcome = RaidOutcome.None;
                LastRaidTimedOut = false;
                _extractedStats = default;
            });
        }

        void DisposePresenters()
        {
            _playerPresenter.Dispose();
            _projectilePresenter.Dispose();
            _destructiblePresenter.Dispose();
            _groundItemPresenter.Dispose();
            _botPresenter.Dispose();
            _grenadePresenter.Dispose();
            _lootablePresenter.Dispose();
            _hitPausePresenter.Dispose();
            _cameraShakePresenter.Dispose();
            _bloodDecalPresenter.Dispose();
            _bulletHoleDecalPresenter.Dispose();
            _casingEjectorPresenter.Dispose();
            _magazineDropPresenter.Dispose();
            _ragdollPresenter.Dispose();
            _flinchPresenter.Dispose();
            _beamFlashPresenter.Dispose();
            _damageNumberPresenter.Dispose();
            _crosshairPresenter.Dispose();
            _hudDamagePresenter.Dispose();
            _gameAudioPresenter.Dispose();
            _interiorZonePresenter.Dispose();
            _ambiencePresenter.Dispose();
            _ambientEmitterPresenter.Dispose();
            _randomAmbiencePresenter.Dispose();
            _birdReactionPresenter.Dispose();
            _reactiveAmbiencePresenter.Dispose();
            _acousticsPresenter.Dispose();
            _audioListenerPresenter.Dispose();
        }

        /// <summary>
        /// True while leaving the game would cost the player their carried gear: a live combat
        /// raid whose result is not decided yet. The hideout and the arena are never at risk.
        /// </summary>
        public bool LeavingForfeitsGear =>
            RaidSession != null && !IsInHideout && Arena == null && !IsTestFight && LastRaidOutcome == RaidOutcome.None;

        /// <summary>
        /// Leaving mid-raid counts as a death. Only marks the outcome; the shutdown that
        /// follows wipes the gear and saves through <see cref="EndRaid"/>, exactly once.
        /// </summary>
        public void AbandonRaid()
        {
            if (LeavingForfeitsGear) LastRaidOutcome = RaidOutcome.KIA;
        }

        public void EndRaid()
        {
            if (RaidSession == null) return;

            string endedLevelId = RaidSession.LevelState?.LevelId;
            RaidSession.End();
            IsInHideout = false;
            if (LastRaidOutcome == RaidOutcome.Extracted)
                Systems.QuestSystem.OnPlayerExtracted(Player.QuestProgress, QuestDatabase, endedLevelId);
            Systems.QuestSystem.OnRaidEnded(Player.QuestProgress, QuestDatabase);

            // Risk loop (M1.1): dying forfeits everything carried into the raid —
            // equipped weapons + armor + backpack. Stash on base is a separate
            // collection and stays safe. Only KIA wipes (AbandonRaid counts as one);
            // extraction (and the outcome-None hideout-exit path) preserves the inventory.
            if (LastRaidOutcome == RaidOutcome.KIA)
                Player.Inventory.ClearAll();

            SavePlayer();
            Debug.Log("[App] Raid ended.");
            RaidSession = null;
        }

        public void SetGameplayInputBlocked(bool blocked)
        {
            _inputAdapter.BlockGameplayInput = blocked;
        }

        public void SetPointerOverUi(bool over)
        {
            _inputAdapter.IsPointerOverUi = over;
        }

        public bool IsPointerOverUi => _inputAdapter.IsPointerOverUi;

        public void Tick()
        {
            if (Arena != null && Arena.NeedsReset) ResetArena();
            RaidSession?.Tick();
            FinishCompletedExtraction();
        }

        // Runs after the whole session tick, so a death confirmed in the same frame stands:
        // RequestExtraction ignores a raid that already has a result.
        void FinishCompletedExtraction()
        {
            if (Systems.ExtractionSystem.IsComplete(RaidSession?.RaidState)) RequestExtraction();
        }

        // The whole presenter fan-out shows up in the profiler as a single opaque
        // AppBootstrap.LateUpdate self-time entry, because none of these calls carry a
        // marker of their own. One marker per presenter makes that column readable without
        // needing Deep Profile. ProfilerMarker compiles out of non-development builds.
        static readonly ProfilerMarker MkDestructible     = new("App.LateTick.Destructible");
        static readonly ProfilerMarker MkPlayer           = new("App.LateTick.Player");
        static readonly ProfilerMarker MkRagdoll          = new("App.LateTick.Ragdoll");
        static readonly ProfilerMarker MkFlinch           = new("App.LateTick.Flinch");
        static readonly ProfilerMarker MkBot              = new("App.LateTick.Bot");
        static readonly ProfilerMarker MkProjectile       = new("App.LateTick.Projectile");
        static readonly ProfilerMarker MkGrenade          = new("App.LateTick.Grenade");
        static readonly ProfilerMarker MkGroundItem       = new("App.LateTick.GroundItem");
        static readonly ProfilerMarker MkLootable         = new("App.LateTick.Lootable");
        static readonly ProfilerMarker MkHitPause         = new("App.LateTick.HitPause");
        static readonly ProfilerMarker MkCameraShake      = new("App.LateTick.CameraShake");
        static readonly ProfilerMarker MkBloodDecal       = new("App.LateTick.BloodDecal");
        static readonly ProfilerMarker MkBulletHoleDecal  = new("App.LateTick.BulletHoleDecal");
        static readonly ProfilerMarker MkCasingEjector    = new("App.LateTick.CasingEjector");
        static readonly ProfilerMarker MkMagazineDrop     = new("App.LateTick.MagazineDrop");
        static readonly ProfilerMarker MkBeamFlash        = new("App.LateTick.BeamFlash");
        static readonly ProfilerMarker MkDamageNumber     = new("App.LateTick.DamageNumber");
        static readonly ProfilerMarker MkCrosshair        = new("App.LateTick.Crosshair");
        static readonly ProfilerMarker MkHudDamage        = new("App.LateTick.HudDamage");
        static readonly ProfilerMarker MkGameAudio        = new("App.LateTick.GameAudio");
        static readonly ProfilerMarker MkAmbience         = new("App.LateTick.Ambience");

        public void LateTick()
        {
            WeaponIcons?.Tick();
            using (MkDestructible.Auto()) _destructiblePresenter.LateTick(RaidSession);
            using (MkPlayer.Auto()) _playerPresenter.LateTick(RaidSession);
            // RagdollPresenter MUST run before BotPresenter — it grabs character body GO
            // from the bot view before BotDespawned destroys the shell + body together.
            using (MkRagdoll.Auto()) _ragdollPresenter.LateTick(RaidSession);
            // FlinchPresenter consumes EntityHit events to drive spine lean; needs to run
            // while bot views still exist. Order before BotPresenter (which clears views).
            using (MkFlinch.Auto()) _flinchPresenter.LateTick(RaidSession);
            using (MkBot.Auto()) _botPresenter.LateTick(RaidSession);
            using (MkProjectile.Auto()) _projectilePresenter.LateTick(RaidSession);
            using (MkGrenade.Auto()) _grenadePresenter.LateTick(RaidSession);
            using (MkGroundItem.Auto()) _groundItemPresenter.LateTick(RaidSession);
            using (MkLootable.Auto()) _lootablePresenter.LateTick(RaidSession);
            using (MkHitPause.Auto()) _hitPausePresenter.LateTick(Arena == null ? RaidSession : null);
            using (MkCameraShake.Auto()) _cameraShakePresenter.LateTick(RaidSession);
            using (MkBloodDecal.Auto()) _bloodDecalPresenter.LateTick(RaidSession);
            using (MkBulletHoleDecal.Auto()) _bulletHoleDecalPresenter.LateTick(RaidSession);
            using (MkCasingEjector.Auto()) _casingEjectorPresenter.LateTick(RaidSession);
            using (MkMagazineDrop.Auto()) _magazineDropPresenter.LateTick(RaidSession);
            using (MkBeamFlash.Auto()) _beamFlashPresenter.LateTick(RaidSession);
            using (MkDamageNumber.Auto()) _damageNumberPresenter.LateTick(RaidSession);
            using (MkCrosshair.Auto()) _crosshairPresenter.LateTick(RaidSession);
            using (MkHudDamage.Auto()) _hudDamagePresenter.LateTick(RaidSession);
            using (MkGameAudio.Auto())
            {
                var inventory = View.UI.Inventory.InventoryWindow.Instance;
                _gameAudioPresenter.LateTick(RaidSession, inventory != null && Arena == null
                    ? inventory.SearchFeedback : default);
            }
            using (MkAmbience.Auto())
            {
                _audioListenerPresenter.LateTick(RaidSession);
                _interiorZonePresenter.LateTick(RaidSession);
                _ambiencePresenter.LateTick(RaidSession);
                _ambientEmitterPresenter.LateTick(RaidSession);
                var trees = RaidSession?.RaidState?.PlayerEntity != null
                    ? _randomAmbiencePresenter.PrepareAnchors() : System.Array.Empty<Vector3>();
                _birdReactionPresenter.LateTick(RaidSession, trees);
                _randomAmbiencePresenter.LateTick(RaidSession);
                _reactiveAmbiencePresenter.LateTick(RaidSession, trees);
                _acousticsPresenter.LateTick(RaidSession);
            }
            Arena?.FlushEvents();
            RaidSession?.ClearEvents();
        }

        void SavePlayer()
        {
            if (Arena != null || IsTestFight) return;
            SaveManager.Save(Player.ToSaveData());
        }

        internal static void Shutdown()
        {
            if (_instance == null) return;

            _instance.WeaponIcons?.Dispose();
            _instance.DisposePresenters();
            _instance.EndRaid();
            _instance.Arena?.Dispose();
            _instance._inputAdapter?.Dispose();
            _instance = null;
            Debug.Log("[App] Shutdown.");
        }
    }
}
