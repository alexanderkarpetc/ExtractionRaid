using System.Collections.Generic;
using Adapters;
using Constants;
using Dev;
using Session;
using State;
using Systems;
using UnityEngine;
using View.UI.Inventory;

namespace View.Audio
{
    public enum MedicineCue { None, Open, Work, Close, Tear, Wrap, Tie }

    public struct MedicinePlayback
    {
        public MedicineCue Cue { get; private set; }
        public bool Paused { get; private set; }

        // Keep Open latched during the preparation delay, even after the clip ends.
        // IsPlaying is false on a paused source, so resume before testing for clip end.
        public void Update(PlayerEntityState player, bool playing, MedicineCue completion)
        {
            if (player == null)
            {
                this = default;
                return;
            }
            bool stillPlaying = playing || Paused;
            Paused = player.IsPaused;
            if (completion != MedicineCue.None)
                Cue = completion;
            else if (Paused)
                return;
            else if (player.IsUsingMedkit)
                Cue = player.MedkitHealingActive ? MedicineCue.Work : MedicineCue.Open;
            else if (player.IsUsingBandage)
            {
                if (Cue == MedicineCue.Tear && !stillPlaying) Cue = MedicineCue.Wrap;
                else if (Cue != MedicineCue.Wrap) Cue = MedicineCue.Tear;
            }
            else if (!stillPlaying || (Cue != MedicineCue.Close && Cue != MedicineCue.Tie))
                Cue = MedicineCue.None;
        }
    }

    public struct BackpackLatch
    {
        bool _open;

        public (bool Opened, bool Closed) Update(PlayerEntityState player)
        {
            // Losing the player ends the session silently, even with the bag open.
            bool wasOpen = _open;
            _open = player?.IsInventoryOpen == true;
            return (!wasOpen && _open, player != null && wasOpen && !_open);
        }
    }

    // A search can finish while the lid stays open. A tab change can also hide
    // the loot panel temporarily without ending the interaction.
    public struct ContainerLatch
    {
        EId _open;

        public (bool Opened, bool Closed) Update(EId target, LootSearchFeedback panel)
        {
            if (_open == target) return default;
            bool closed = _open.IsValid;
            _open = panel.IsContainer && panel.Target == target ? target : EId.None;
            return (_open.IsValid, closed);
        }
    }

    // Both shooters emit the pellets of one shot immediately before its WeaponFired event.
    public sealed class ShotgunImpactTracker
    {
        sealed class Volley
        {
            public string FirstSurface;
            public bool PlayedSecondary;
        }

        readonly List<EId> _pending = new();
        readonly Dictionary<EId, Volley> _pellets = new();

        public void Track(RaidEvent e)
        {
            switch (e.Type)
            {
                case RaidEventType.ProjectileSpawned:
                    if (e.StringPayload == "Ballistic") _pending.Add(e.Id);
                    break;
                case RaidEventType.WeaponFired:
                    if (e.StringPayload == "Ballistic" && e.DeliveryPattern == FiringPattern.Scatter)
                    {
                        var volley = new Volley();
                        foreach (var id in _pending) _pellets[id] = volley;
                    }
                    _pending.Clear();
                    break;
                case RaidEventType.ProjectileDespawned:
                case RaidEventType.ProjectileRicochet:
                    _pellets.Remove(e.Id);
                    break;
            }
        }

        public float ImpactGain(EId id, string surface, out bool scatter)
        {
            scatter = _pellets.TryGetValue(id, out var volley);
            if (!scatter) return 1f;
            if (volley.FirstSurface == null)
            {
                volley.FirstSurface = surface ?? "surface";
                return 1f;
            }
            if (volley.PlayedSecondary || volley.FirstSurface == (surface ?? "surface")) return 0f;
            volley.PlayedSecondary = true;
            return 0.45f;
        }

        public void Clear()
        {
            _pending.Clear();
            _pellets.Clear();
        }
    }

    public sealed partial class GameAudioPresenter
    {
        const int PoolSize = 32;
        // Dedicated player cues outrank pooled voices (128) and ambience (150-200).
        const int CuePriority = 64;
        const float PistolMaxDistance = 55f;
        const float RifleMaxDistance = 70f;
        const float ShotgunMaxDistance = 65f;
        const float DistantBlendStart = 12f;
        const float DistantBlendEnd = 42f;
        const float OccludedNearVolume = 0.88f;
        const float OccludedFarVolume = 0.65f;
        const float OccludedNearCutoff = 9000f;
        const float OccludedFarCutoff = 2600f;
        const float WalkStepInterval = 0.5f;
        const float AimStepInterval = 0.8f;
        const float AimStepGain = 0.35f;
        const float SprintStepInterval = 0.32f;
        const float PlayerRifleShotGain = 1.67f;
        const float MusicFadeDuration = 1.5f;
        const float BotVoiceMaxDistance = 36f;
        const float LostVisualDelay = 1.25f;
        const float NearbyDeathCalloutRange = 22f;

        enum BotVoiceFaction : byte
        {
            None,
            Pmc,
            Scav,
        }

        sealed class Voice
        {
            public GameObject GameObject;
            public AudioSource Source;
            public AudioLowPassFilter LowPass;
            public float StartedAt;
            public float BaseVolume;
            public bool Paused;

            public void SetMix(float volume, float reverbMix = 1f)
            {
                // Pooled sources can switch from gunfire to footsteps or speech.
                Source.reverbZoneMix = reverbMix;
                BaseVolume = Mathf.Clamp01(volume);
                Source.volume = BaseVolume * AudioPreferences.EffectsGain;
            }
        }

        struct DelayedSound
        {
            public float PlayAt;
            public Vector3 Position;
            public AudioClip[] Clips;
            public float Volume;
        }

        sealed class BotVoiceMemory
        {
            public BotVoiceFaction Faction;
            public Vector3 Position;
            public bool HasTarget;
            public bool CanSeeTarget;
            public float LastFireTime;
            public WeaponPhase WeaponPhase;
            public float LostSightAt = -1f;
            public bool LostVisualOffered;
            public float NextAmbientTime;
            public float NextVoiceTime;
        }

        struct BotVoiceCandidate
        {
            public EId SpeakerId;
            public BotVoiceFaction Faction;
            public AudioClip[] Clips;
            public Vector3 Position;
            public Vector3 ListenerPosition;
            public int Priority;
            public float DistanceSq;
        }

        readonly GameAudioClipLibrary _clips = new();
        readonly FootstepSurfaceProbe _stepSurface = new();
        readonly List<Voice> _voices = new(PoolSize);
        readonly List<DelayedSound> _delayed = new();
        readonly List<Vector3> _laserImpactsThisFrame = new();
        readonly ShotgunImpactTracker _shotgunImpacts = new();
        readonly Dictionary<AudioClip[], int> _lastClipIndices = new();
        readonly Dictionary<EId, BotVoiceMemory> _botVoiceMemories = new();
        readonly List<EId> _staleBotVoiceIds = new();

        Transform _root;
        AudioSource _musicSource;
        AudioSource _chargeSource;
        bool _voicesPaused;
        Voice _reloadVoice;
        float _musicFade;
        readonly System.Random _ambienceRandom = new();
        AudioSource _wind, _birds;
        float _ambienceFade, _nextBirdTime;
        AudioLowPassFilter _windFilter, _birdFilter;
        float _indoorBlend, _nextEnclosureCheck;
        bool _indoors;
        int _lastBird = -1;
        float _lastEffectsGain;
        float _stepProgress = 1f;
        bool _arenaRollPlayed;
        BackpackLatch _backpack;
        readonly HashSet<WorkbenchState> _activeTerminals = new();
        bool _canOfferBotVoice;
        bool _hasBotVoiceCandidate;
        BotVoiceCandidate _botVoiceCandidate;
        float _botVoicePlayingUntil;
        float _nextBotVoiceTime;

        AudioSource _searchLoop;
        AudioSource _medicineSource;
        MedicinePlayback _medicine;
        ContainerLatch _latch;
        EId _searchTarget;
        bool _searchPaused;

        public void LateTick(RaidSession session, LootSearchFeedback search = default)
        {
            EnsurePool();
            // A confirmed extraction already cleared the session by this point.
            TickRaidSignals(session?.IsActive == true && session.Arena == null ? session.RaidState : null);
            TickLootSearch(session?.IsActive == true ? session.RaidState.PlayerEntity : null, search);
            TickMusic(session);
            // AmbiencePresenter plays the raid background; the built-in map wind/birds would double it.
            TickMapAmbience(false, session?.RaidState?.PlayerEntity);
            if (_lastEffectsGain != AudioPreferences.EffectsGain)
            {
                _lastEffectsGain = AudioPreferences.EffectsGain;
                foreach (var voice in _voices)
                    voice.Source.volume = voice.BaseVolume * _lastEffectsGain;
            }
            if (session == null || session.RaidState == null)
            {
                TickMedicine(null, MedicineCue.None);
                ResetConditions();
                _arenaRollPlayed = false;
                _chargeSource.Stop();
                StopReload();
                StopPausedVoices();
                _delayed.Clear();
                _shotgunImpacts.Clear();
                _backpack = default;
                _stepProgress = 1f;
                _activeTerminals.Clear();
                _botVoiceMemories.Clear();
                StopFireLoops();
                return;
            }

            var state = session.RaidState;
            var player = state.PlayerEntity;
            var listenerPosition = player != null ? player.Position : Vector3.zero;

            TickSupplyTerminal(state);
            TickDelayed();
            // Only the single-player menu freezes the simulation. The arena keeps running.
            bool paused = session.Arena == null && player?.IsPaused == true;
            if (!paused) TickLaserCharge(player?.EquippedWeapon, state.ElapsedTime);
            if (_reloadVoice != null)
            {
                if (player?.EquippedWeapon?.Phase != WeaponPhase.Reloading)
                    StopReload();
                else
                    _reloadVoice.GameObject.transform.position = ListenerPlanePosition(player.Position);
            }

            var events = session.ConsumeEvents().All;
            var completion = MedicineCue.None;
            _laserImpactsThisFrame.Clear();
            foreach (var e in events)
            {
                if (e.Type == RaidEventType.MedkitCompleted) completion = MedicineCue.Close;
                if (e.Type == RaidEventType.BandageApplied) completion = MedicineCue.Tie;
                _shotgunImpacts.Track(e);
                HandleEvent(e, state, player, listenerPosition);
            }

            HealthState health = null;
            bool localAlive = session.IsActive && session.Arena == null && player != null
                && state.HealthMap.TryGetValue(player.Id, out health) && health.IsAlive;
            TickMedicine(localAlive ? player : null, completion);
            if (localAlive) TickConditions(state, player, health);
            else ResetConditions();
            TickBotVoices(state, player, events, listenerPosition);
            TickBackpack(session.IsActive ? player : null, session.Arena == null);
            TickFootsteps(player, session.Arena != null);
            TickVoicePause(paused);
            TickFireLoops(state, paused);
        }

        void HandleEvent(RaidEvent e, RaidState state, PlayerEntityState player, Vector3 listenerPosition)
        {
            switch (e.Type)
            {
                case RaidEventType.LootTaken:
                    PlayLocal(_clips.Take, Volume(.52f, Audio.Loot), 1f, 0f);
                    break;
                case RaidEventType.LootTakenAll:
                    PlayLocal(_clips.TakeAll, Volume(.6f, Audio.Loot), 1f, 0f);
                    break;
                case RaidEventType.LootDropped:
                    PlaySpatial(_clips.Drop, e.Position, Volume(.65f, Audio.Loot), 14f);
                    break;
                case RaidEventType.LootDeposited:
                    PlayLocal(_clips.Deposit, Volume(.48f, Audio.Loot), Random.Range(.96f, 1f), 0f);
                    break;
                case RaidEventType.ItemMoved:
                    PlayLocal(_clips.Move, Volume(.32f, Audio.Loot), Random.Range(.96f, 1.04f), 0f);
                    break;
                case RaidEventType.StackSplit:
                    PlayLocal(_clips.Split, Volume(.37f, Audio.Loot), 1f, 0f);
                    break;
                case RaidEventType.StacksMerged:
                    PlayLocal(_clips.Merge, Volume(.37f, Audio.Loot), 1f, 0f);
                    break;
                case RaidEventType.InventorySorted:
                    PlayLocal(_clips.Sort, Volume(.4f, Audio.Loot), 1f, 0f);
                    break;
                case RaidEventType.ItemSold:
                    PlayLocal(_clips.Sale, Volume(.54f, Audio.Trade), 1f, 0f);
                    break;
                case RaidEventType.ItemPurchased:
                    PlayLocal(_clips.Purchase, Volume(.54f, Audio.Trade), 1f, 0f);
                    break;
                case RaidEventType.ItemCrafted:
                    PlayLocal(_clips.Craft, Volume(.56f, Audio.Craft), 1f, 0f);
                    break;
                case RaidEventType.PurchaseRejected:
                    PlayLocal(_clips.Rejected, Volume(.48f, Audio.Trade), 1f, 0f);
                    break;
                case RaidEventType.CraftRejected:
                    PlayLocal(_clips.Rejected, Volume(.48f, Audio.Craft), 1f, 0f);
                    break;
                case RaidEventType.BuildingUpgraded:
                    PlayLocal(_clips.BuildingUpgrade, Volume(.42f, Audio.BuildingUpgrade), 1f, 0f);
                    break;
                case RaidEventType.WeaponBuilt:
                    PlayLocal(_clips.Assembly, Volume(.62f, Audio.Workbench), 1f, 0f);
                    break;
                case RaidEventType.AttachmentInstalled:
                    PlayLocal(_clips.Attach, Volume(.48f, Audio.Workbench), 1f, 0f);
                    break;
                case RaidEventType.AttachmentRemoved:
                    PlayLocal(_clips.Detach, Volume(.46f, Audio.Workbench), 1f, 0f);
                    break;
                case RaidEventType.QuestAccepted:
                    PlayLocal(_clips.QuestAccept, Volume(.51f, Audio.Quests), 1f, 0f);
                    break;
                case RaidEventType.QuestClaimed:
                    PlayLocal(_clips.QuestClaim, Volume(.59f, Audio.Quests), 1f, 0f);
                    break;
                case RaidEventType.ProgressionUnlocked:
                    PlayLocal(_clips.Unlock, Volume(.57f, Audio.Progression), 1f, 0f);
                    break;
                case RaidEventType.WorkbenchRejected:
                    PlayLocal(_clips.Rejected, Volume(.48f, Audio.Workbench), 1f, 0f);
                    break;
                case RaidEventType.QuestRejected:
                    PlayLocal(_clips.Rejected, Volume(.48f, Audio.Quests), 1f, 0f);
                    break;
                case RaidEventType.ProgressionRejected:
                    PlayLocal(_clips.Rejected, Volume(.48f, Audio.Progression), 1f, 0f);
                    break;
                case RaidEventType.ArmorEquipped:
                    PlayLocal(_clips.EquipArmor, Volume(.55f, Audio.Loot), 1f, 0f);
                    break;
                case RaidEventType.ArmorUnequipped:
                    PlayLocal(_clips.UnequipArmor, Volume(.5f, Audio.Loot), 1f, 0f);
                    break;
                case RaidEventType.InventoryWeaponEquipped:
                case RaidEventType.InventoryWeaponUnequipped:
                {
                    var bank = _clips.Weapon(e.DeliveryPattern) ?? _clips.Weapon(FiringPattern.Auto);
                    bool equip = e.Type == RaidEventType.InventoryWeaponEquipped;
                    PlayLocal(equip ? bank.Unholster : bank.Holster, Volume(.42f, Audio.Loot), 1f, 0f);
                    break;
                }
                case RaidEventType.WeaponFired:
                    if (e.StringPayload == "Ballistic")
                        PlayBallisticShot(e, player != null && e.Id == player.Id, listenerPosition);
                    else if (e.StringPayload == "Laser")
                        PlayLaserShot(e, player != null && e.Id == player.Id, listenerPosition);
                    break;
                case RaidEventType.WeaponDryFired:
                case RaidEventType.WeaponReloadStarted:
                case RaidEventType.WeaponEquipStarted:
                case RaidEventType.WeaponUnequipStarted:
                    PlayHandling(e, player);
                    break;
                case RaidEventType.WeaponReloadFinished:
                    StopReload();
                    break;
                case RaidEventType.WeaponRoundLoaded:
                    PlayRoundLoaded(e, player != null && e.Id == player.Id);
                    break;
                case RaidEventType.ProjectileHit:
                    // Nearby scatter pellets can otherwise stack seven identical impact sounds.
                    if (e.Archetype == PayloadArchetypeKey.Laser &&
                        !RegisterLaserImpact(_laserImpactsThisFrame, e.Position)) break;
                    // DamageSystem also emits ProjectileHit. Preserve its original sound and gain.
                    if (IsCharacterImpact(e.StringPayload))
                        PlaySpatial(_clips.HardSurfaceImpacts, e.Position, Volume(0.82f, Audio.HardSurfaceImpact), 38f);
                    else
                        PlayWorldImpact(e);
                    break;
                case RaidEventType.EntityHit:
                    PlayEntityHit(e);
                    break;
                case RaidEventType.GrenadeSpawned:
                    PlaySpatial(_clips.GrenadeThrow, e.Position, Volume(0.7f, Audio.Grenades), 20f);
                    break;
                case RaidEventType.GrenadeExploded:
                    PlayGrenadeBurst(e, listenerPosition);
                    break;
                case RaidEventType.StatusEffectApplied:
                    if (e.StringPayload == nameof(StatusEffectType.Stunned)
                        && TryGetEntityPosition(state, e.Id, out var stunPosition))
                        PlaySpatial(_clips.Stunned, stunPosition, Volume(0.6f, Audio.Grenades), 24f);
                    if (e.StringPayload == "Bleeding" && TryGetEntityPosition(state, e.Id, out var bleedPosition))
                        PlaySpatial(_clips.Bleeding, bleedPosition, Volume(0.72f, Audio.Bleeding), 24f);
                    break;
                case RaidEventType.EntityDied:
                    _delayed.Add(new DelayedSound
                    {
                        PlayAt = Time.time + 0.42f,
                        Position = e.Position,
                        Clips = _clips.BodyFalls,
                        Volume = Volume(0.78f, Audio.BodyFall),
                    });
                    break;
            }
        }

        public static bool IsCharacterImpact(string id) =>
            id == "body" || id == "head" || (id != null &&
                (id.StartsWith("body:", System.StringComparison.Ordinal) ||
                 id.StartsWith("head:", System.StringComparison.Ordinal)));

        void PlayWorldImpact(RaidEvent hit)
        {
            string surface = hit.StringPayload2 ?? hit.StringPayload;
            float weight = _shotgunImpacts.ImpactGain(hit.Id, surface, out bool scatter);
            if (weight <= 0f) return;
            float gain = surface == "metal" ? Audio.MetalImpact : Audio.HardSurfaceImpact;
            // The short masonry transients have less sustained energy than the other banks.
            if (hit.Archetype == PayloadArchetypeKey.Ballistic &&
                surface is "concrete" or "brick" or "stone" or "surface")
                gain *= 1.22f;
            PlaySpatial(_clips.WorldImpacts(surface, hit.Archetype, scatter), hit.Position,
                Volume(1.0f * weight * Random.Range(0.95f, 1.05f), gain), 38f, 0.95f, 1.05f);
        }

        public static bool RegisterLaserImpact(List<Vector3> positions, Vector3 hit)
        {
            const float radius = 3f;
            foreach (var previous in positions)
                if ((previous - hit).sqrMagnitude <= radius * radius) return false;
            positions.Add(hit);
            return true;
        }

        // The lever rifle has no recordings of its own: ballistic borrows the rifle set (pitched
        // down), laser the pistol set, whose full charge is the closest to one heavy discharge.
        static FiringPattern SoundPattern(FiringPattern pattern, bool laser) =>
            pattern != FiringPattern.LeverAction ? pattern
            : laser ? FiringPattern.Single : FiringPattern.Auto;

        static float ShotLevel(FiringPattern pattern) => pattern switch
        {
            FiringPattern.Single => Audio.CloseShot,
            FiringPattern.Auto => Audio.RifleShot,
            _ => Audio.ShotgunShot
        };

        void TickLaserCharge(WeaponEntityState weapon, float elapsed)
        {
            if (weapon?.Phase != WeaponPhase.Charging || weapon.PayloadDefinition?.Archetype != "Laser")
            {
                if (_chargeSource.isPlaying) _chargeSource.Stop();
                return;
            }

            var delivery = weapon.DeliveryDefinition?.Pattern ?? FiringPattern.Single;
            var pattern = SoundPattern(delivery, laser: true);
            var chargeClip = _clips.LaserCharge(pattern);
            if (_chargeSource.clip != chargeClip)
            {
                _chargeSource.Stop();
                _chargeSource.clip = chargeClip;
            }
            if (chargeClip == null) return;
            var config = DevCheats.Config?.Laser;
            float duration = Systems.WeaponChargeResolver.GetChargeTime(weapon,
                config?.ChargeTimeMultiplierFor(delivery) ?? 1f, config?.ChargeTimeOverrideSeconds ?? 0f);
            float age = elapsed - weapon.ChargeStartTime;
            float progress = duration > 0f ? Mathf.Clamp01(age / duration) : 1f;
            float ratio = config != null ? config.EvaluateChargeRatio(progress) : progress;
            _chargeSource.pitch = Mathf.Lerp(0.8f, 2.1f, ratio);
            float gain = LaserChargeGain(ratio, age - duration) * Mathf.Clamp01(age / 0.045f);
            if (pattern == FiringPattern.Scatter) gain *= 1.25f;
            _chargeSource.volume = Volume(gain, ShotLevel(pattern)) * AudioPreferences.EffectsGain;
            if (!_chargeSource.isPlaying) _chargeSource.Play();
        }

        public static float LaserChargeGain(float ratio, float heldAtFull)
        {
            float gain = Mathf.Lerp(0.16f, 0.38f, ratio) + 0.14f * Mathf.InverseLerp(0.8f, 1f, ratio);
            return gain * Mathf.Lerp(1f, 0.62f, heldAtFull / 0.32f);
        }

        public static (float Gain, float Pitch, float Power, bool FullCharge) LaserShotMix(
            FiringPattern pattern, float chargeRatio)
        {
            float power = Mathf.InverseLerp(0.7f, 1f, chargeRatio);
            bool fullCharge = chargeRatio >= 1f;
            // Full-charge layers replace the partial-charge impact on each captured pulse.
            var (boost, impact) = pattern switch
            {
                FiringPattern.Single => (0.8f, fullCharge ? 1.64f : 1.08f),
                // Leave room for the pitched sweep during a six-pulse burst.
                FiringPattern.Auto => fullCharge ? (0.20f, 1.45f) : (0.54f, 0.74f),
                FiringPattern.Scatter => (1.08f, 1.54f),
                _ => (0f, 0f)
            };
            return (Mathf.Lerp(0.68f, 1.18f, chargeRatio) + boost * power,
                Mathf.Lerp(1.12f, 0.94f, chargeRatio), impact * power, fullCharge);
        }

        // Compensate both layers together as the extra discharge fades in above 70%.
        public static float LocalLaserTrim(FiringPattern pattern, float chargeRatio)
        {
            float overlap = pattern switch
            {
                FiringPattern.Single => 0.66f,
                FiringPattern.Auto => 0.52f,
                FiringPattern.Scatter => 0.35f,
                _ => 0f
            };
            return 1.08f / (1f + overlap * Mathf.InverseLerp(0.7f, 1f, chargeRatio));
        }

        // AcousticsPresenter owns the room and disables it outdoors. Keep bursts
        // clear and send only the main discharge, not the extra charge layer.
        public static float ShotReverbMix(FiringPattern pattern) => pattern switch
        {
            FiringPattern.Auto => 0.78f,
            FiringPattern.Single => 1.03f,
            FiringPattern.Scatter => 1.04f,
            _ => 1f
        };

        void PlayLaserShot(RaidEvent shot, bool local, Vector3 listener)
        {
            var pattern = SoundPattern(shot.DeliveryPattern, laser: true);
            var clips = _clips.LaserShot(pattern);
            // WeaponFired carries the captured charge in Damage, including each burst pulse.
            var (gain, pitch, power, fullCharge) = LaserShotMix(pattern, shot.Damage);
            var impact = _clips.LaserPower(pattern, fullCharge);
            float level = ShotLevel(pattern);
            if (local) level *= LocalLaserTrim(pattern, shot.Damage);
            float volume = Volume(gain, level);
            if (local)
            {
                PlayLocal(clips, volume, pitch * Random.Range(0.98f, 1.02f), ShotReverbMix(pattern));
                if (power > 0f) PlayLocal(impact, Volume(power, level), pitch, 0f);
                return;
            }

            float range = pattern == FiringPattern.Single ? PistolMaxDistance :
                pattern == FiringPattern.Auto ? RifleMaxDistance : ShotgunMaxDistance;
            float distance = HorizontalDistance(shot.Position, listener);
            if (distance > range) return;
            ResolveShotOcclusion(shot.Position, listener, distance, out float attenuation, out float cutoff);
            PlaySpatial(clips, shot.Position, volume * attenuation, range, pitch * 0.98f, pitch * 1.02f, cutoff,
                reverbMix: ShotReverbMix(pattern) * (1f - DistantShotBlend(distance)));
            if (power > 0f)
                PlaySpatial(impact, shot.Position, Volume(power, level) * attenuation,
                    range, pitch, pitch, cutoff, reverbMix: 0f);
        }

        void PlayBallisticShot(RaidEvent shot, bool local, Vector3 listener)
        {
            var pattern = SoundPattern(shot.DeliveryPattern, laser: false);
            float heavyPitch = shot.DeliveryPattern == FiringPattern.LeverAction ? 0.8f : 1f;
            var clips = _clips.Weapon(pattern);
            if (clips == null) return;

            var mix = Audio;
            var (gain, range, casing) = pattern switch
            {
                FiringPattern.Single => (mix.CloseShot, PistolMaxDistance, mix.PistolCasing),
                FiringPattern.Auto => (mix.RifleShot, RifleMaxDistance, mix.RifleCasing),
                _ => (mix.ShotgunShot, ShotgunMaxDistance, mix.ShotgunCasing)
            };
            if (local)
            {
                bool rifle = pattern == FiringPattern.Auto;
                float shotGain = rifle ? PlayerRifleShotGain * Random.Range(0.96f, 1.04f) : 1f;
                float pitch = (rifle ? Random.Range(0.97f, 1.03f) : 1f) * heavyPitch;
                PlayLocal(clips.Local, Volume(shotGain, gain), pitch, ShotReverbMix(pattern));
                // The player's rifle casing rings on its first physical contact.
                if (rifle) return;
                float delay = pattern == FiringPattern.Scatter
                    ? Random.Range(0.34f, 0.43f) : Random.Range(0.18f, 0.28f);
                _delayed.Add(new DelayedSound
                {
                    PlayAt = Time.time + delay,
                    Position = shot.Position,
                    Clips = clips.Casings,
                    Volume = Volume(1f, casing),
                });
                return;
            }

            float distance = HorizontalDistance(shot.Position, listener);
            if (distance > range) return;
            float blend = DistantShotBlend(distance);
            float distantGain = pattern == FiringPattern.Single ? mix.DistantShot : gain;
            ResolveShotOcclusion(shot.Position, listener, distance, out float volume, out float cutoff);
            PlaySpatial(clips.Close, shot.Position, Volume((1f - blend) * volume, gain),
                range, 0.98f * heavyPitch, 1.02f * heavyPitch, cutoff, reverbMix: ShotReverbMix(pattern));
            PlaySpatial(clips.Distant, shot.Position, Volume(blend * 0.9f * volume, distantGain),
                range, 0.97f * heavyPitch, 1.01f * heavyPitch, cutoff, reverbMix: 0f);
        }

        public static float DistantShotBlend(float distance) =>
            Mathf.InverseLerp(DistantBlendStart, DistantBlendEnd, distance);

        public static float ReloadTrim(FiringPattern pattern, bool laser) => pattern switch
        {
            FiringPattern.Single => laser ? 1.58f : 0.88f,
            FiringPattern.Auto => laser ? 1.12f : 0.8f,
            FiringPattern.Scatter => laser ? 1f : 1.44f,
            _ => 1f
        };

        void PlayHandling(RaidEvent action, PlayerEntityState player)
        {
            var weapon = player?.EquippedWeapon;
            var archetype = weapon?.PayloadDefinition?.Archetype;
            bool laser = archetype == "Laser";
            if ((!laser && archetype != "Ballistic") || weapon.DeliveryDefinition == null)
                return;
            var pattern = SoundPattern(weapon.DeliveryDefinition.Pattern, laser);
            var clips = _clips.Weapon(pattern);
            if (clips == null) return;

            var mix = Audio;
            var (dry, reload, holster, draw) = pattern switch
            {
                FiringPattern.Single => (mix.DryFire, mix.Reload, mix.Holster, mix.Unholster),
                FiringPattern.Auto => (mix.RifleDryFire, mix.RifleReload, mix.RifleHolster, mix.RifleUnholster),
                _ => (mix.ShotgunDryFire, mix.ShotgunReload, mix.ShotgunHolster, mix.ShotgunUnholster)
            };
            switch (action.Type)
            {
                case RaidEventType.WeaponDryFired:
                    // Laser weapons share the same empty-cell clip across three mixer levels.
                    float dryGain = laser ? (pattern == FiringPattern.Auto ? 0.82f : 1.42f)
                        : (pattern == FiringPattern.Auto ? 0.64f : 0.75f);
                    PlaySpatial(laser ? _clips.LaserEmpty : clips.DryFire, player.Position,
                        Volume(dryGain, dry), 18f);
                    break;
                case RaidEventType.WeaponReloadStarted:
                    StopReload();
                    if (AmmoSystem.LoadsByRound(weapon)) break; // a click per round instead
                    _reloadVoice = PlaySpatial(laser ? _clips.LaserReload(pattern) : clips.Reload,
                        player.Position, Volume(0.85f * ReloadTrim(pattern, laser), reload),
                        22f, 1f, 1f, duration: action.ReloadDuration);
                    break;
                case RaidEventType.WeaponUnequipStarted:
                    StopReload();
                    PlaySpatial(clips.Holster, player.Position, Volume(0.75f, holster), 18f);
                    break;
                case RaidEventType.WeaponEquipStarted:
                    PlaySpatial(clips.Unholster, player.Position, Volume(0.75f, draw), 18f);
                    break;
            }
        }

        // Enemies are heard too: the clicks tell when a shotgunner or a sniper is busy.
        void PlayRoundLoaded(RaidEvent loaded, bool local)
        {
            float range = local ? 22f : 18f;
            PlaySpatial(_clips.RoundLoaded, loaded.Position, Volume(1.2f, Audio.ShotgunReload), range);
            if (loaded.ReloadDuration <= 0f)
                PlaySpatial(_clips.ActionClosed, loaded.Position, Volume(1f, Audio.ShotgunReload), range);
        }

        void StopReload()
        {
            if (_reloadVoice == null) return;
            _reloadVoice.Source.Stop();
            _reloadVoice = null;
        }

        public static float ReloadPitch(float length, float duration) =>
            duration > 0f ? Mathf.Clamp(length / duration, 0.8f, 1.5f) : 1f;

        static void ResolveShotOcclusion(Vector3 position, Vector3 listenerPosition, float distance,
            out float volume, out float cutoff)
        {
            bool occluded = Physics.Linecast(position, listenerPosition + Vector3.up,
                BotConstants.VisionBlockingMask, QueryTriggerInteraction.Ignore);
            volume = 1f;
            cutoff = 22000f;
            if (!occluded) return;

            float occlusionDistance = Mathf.InverseLerp(DistantBlendStart, DistantBlendEnd, distance);
            volume = Mathf.Lerp(OccludedNearVolume, OccludedFarVolume, occlusionDistance);
            cutoff = Mathf.Lerp(OccludedNearCutoff, OccludedFarCutoff, occlusionDistance);
        }

        void PlayEntityHit(RaidEvent e)
        {
            bool ricochet = e.KillerId.Value == 1;
            bool headshot = e.CurrentHp > 0.5f;
            float absorption = Mathf.Clamp01(e.Damage);
            if (ricochet)
            {
                PlaySpatial(_clips.Ricochets, e.Position, Volume(1f, Audio.Ricochet), 42f);
                return;
            }

            PlaySpatial(_clips.FleshImpacts, e.Position,
                Volume(Mathf.Clamp01(1f - absorption * 0.75f), Audio.FleshImpact), 32f);
            if (absorption > 0.08f)
                PlaySpatial(_clips.ArmorImpacts, e.Position, Volume(absorption, Audio.ArmorImpact), 36f);
            if (headshot)
                PlaySpatial(_clips.Headshots, e.Position, Volume(0.7f, Audio.Headshot), 36f);
        }

        void TickBotVoices(RaidState state, PlayerEntityState player,
            IReadOnlyList<RaidEvent> events, Vector3 listenerPosition)
        {
            float now = Time.unscaledTime;
            _canOfferBotVoice = now >= _botVoicePlayingUntil && now >= _nextBotVoiceTime;
            _hasBotVoiceCandidate = false;

            ProcessBotVoiceEvents(state, player, events, listenerPosition);

            for (int i = 0; i < state.Bots.Count; i++)
            {
                var bot = state.Bots[i];
                var faction = GetBotVoiceFaction(bot.TypeId);
                if (faction == BotVoiceFaction.None) continue;

                if (!_botVoiceMemories.TryGetValue(bot.Id, out var memory))
                {
                    memory = new BotVoiceMemory
                    {
                        Faction = faction,
                        Position = bot.Position,
                        LastFireTime = bot.Weapon?.LastFireTime ?? -999f,
                        WeaponPhase = bot.Weapon?.Phase ?? WeaponPhase.Ready,
                        NextAmbientTime = now + Random.Range(12f, 22f),
                    };
                    _botVoiceMemories.Add(bot.Id, memory);
                }

                var bb = bot.Blackboard;
                if (bb.CanSeeTarget && !memory.CanSeeTarget)
                {
                    OfferBotVoice(bot.Id, faction,
                        faction == BotVoiceFaction.Pmc ? _clips.PmcContact : _clips.ScavContact,
                        bot.Position, priority: 70, listenerPosition);
                    memory.LostSightAt = -1f;
                    memory.LostVisualOffered = false;
                }
                else if (bb.HasTarget && !bb.CanSeeTarget && !memory.HasTarget)
                {
                    OfferBotVoice(bot.Id, faction,
                        faction == BotVoiceFaction.Pmc ? _clips.PmcHeardSomething : _clips.ScavHeardSomething,
                        bot.Position, priority: 65, listenerPosition);
                }

                if (memory.CanSeeTarget && !bb.CanSeeTarget)
                {
                    memory.LostSightAt = now;
                    memory.LostVisualOffered = false;
                }
                else if (bb.CanSeeTarget)
                {
                    memory.LostSightAt = -1f;
                    memory.LostVisualOffered = false;
                }

                if (faction == BotVoiceFaction.Pmc && memory.LostSightAt >= 0f
                    && !memory.LostVisualOffered && now - memory.LostSightAt >= LostVisualDelay)
                {
                    if (OfferBotVoice(bot.Id, faction, _clips.PmcLostVisual,
                        bot.Position, priority: 55, listenerPosition))
                        memory.LostVisualOffered = true;
                }

                float lastFireTime = bot.Weapon?.LastFireTime ?? -999f;
                if (lastFireTime > memory.LastFireTime && Random.value < 0.5f)
                {
                    OfferBotVoice(bot.Id, faction,
                        faction == BotVoiceFaction.Pmc ? _clips.PmcCoverMe : _clips.ScavHelp,
                        bot.Position, priority: 45, listenerPosition);
                }

                var weaponPhase = bot.Weapon?.Phase ?? WeaponPhase.Ready;
                if (weaponPhase == WeaponPhase.Reloading && memory.WeaponPhase != WeaponPhase.Reloading
                    && Random.value < 0.9f)
                {
                    OfferBotVoice(bot.Id, faction,
                        faction == BotVoiceFaction.Pmc ? _clips.PmcReloading : _clips.ScavReloading,
                        bot.Position, priority: 60, listenerPosition);
                }

                if (faction == BotVoiceFaction.Pmc && now >= memory.NextAmbientTime)
                {
                    memory.NextAmbientTime = now + Random.Range(18f, 35f);
                    if (!bb.HasTarget)
                    {
                        bool patrolling = bb.DebugStatus != null
                                          && bb.DebugStatus.StartsWith("Patrol")
                                          && bb.PatrolWaitTimer <= 0f;
                        OfferBotVoice(bot.Id, faction,
                            patrolling ? _clips.PmcMoving : _clips.PmcStaySharp,
                            bot.Position, priority: 20, listenerPosition);
                    }
                }

                memory.Faction = faction;
                memory.Position = bot.Position;
                memory.HasTarget = bb.HasTarget;
                memory.CanSeeTarget = bb.CanSeeTarget;
                memory.LastFireTime = lastFireTime;
                memory.WeaponPhase = weaponPhase;
            }

            RemoveStaleBotVoiceMemories(state);
            if (_hasBotVoiceCandidate)
                PlayBotVoice(in _botVoiceCandidate, now);
        }

        void ProcessBotVoiceEvents(RaidState state, PlayerEntityState player,
            IReadOnlyList<RaidEvent> events, Vector3 listenerPosition)
        {
            for (int i = 0; i < events.Count; i++)
            {
                var e = events[i];
                if (e.Type == RaidEventType.EntityHit && e.MaxHp < 0.5f
                    && TryGetBotVoiceIdentity(state, e.Id, out var hitFaction, out var hitPosition))
                {
                    var clips = hitFaction == BotVoiceFaction.Pmc
                        ? _clips.PmcHit
                        : e.CurrentHp > 0.5f ? _clips.ScavHeadshot : _clips.ScavHit;
                    if (Random.value < (e.CurrentHp > 0.5f ? 0.8f : 0.5f))
                        OfferBotVoice(e.Id, hitFaction, clips, hitPosition,
                            priority: e.CurrentHp > 0.5f ? 85 : 75, listenerPosition);
                    continue;
                }

                if (e.Type == RaidEventType.GrenadeSpawned)
                {
                    OfferNearestBotVoice(state, BotVoiceFaction.Pmc, e.Position, 28f,
                        _clips.PmcGrenade, priority: 95, listenerPosition);
                    continue;
                }

                if (e.Type != RaidEventType.EntityDied) continue;
                if (player != null && e.Id == player.Id)
                {
                    OfferNearestBotVoice(state, BotVoiceFaction.Pmc, player.Position, float.MaxValue,
                        _clips.PmcAreaSecure, priority: 100, listenerPosition);
                    OfferNearestBotVoice(state, BotVoiceFaction.Scav, player.Position, float.MaxValue,
                        _clips.ScavCheckPockets, priority: 100, listenerPosition);
                    continue;
                }

                if (!TryGetBotVoiceIdentity(state, e.Id, out var deadFaction, out var deadPosition))
                    continue;
                OfferNearestBotVoice(state, deadFaction, deadPosition, NearbyDeathCalloutRange,
                    deadFaction == BotVoiceFaction.Pmc ? _clips.PmcManDown : _clips.ScavBastard,
                    priority: 90, listenerPosition, excludedId: e.Id);
            }
        }

        void OfferNearestBotVoice(RaidState state, BotVoiceFaction faction, Vector3 origin,
            float maxDistance, AudioClip[] clips, int priority, Vector3 listenerPosition,
            EId excludedId = default)
        {
            BotEntityState nearest = null;
            float nearestDistanceSq = maxDistance * maxDistance;
            for (int i = 0; i < state.Bots.Count; i++)
            {
                var bot = state.Bots[i];
                if (bot.Id == excludedId || GetBotVoiceFaction(bot.TypeId) != faction) continue;
                float distanceSq = HorizontalDistanceSq(bot.Position, origin);
                if (distanceSq > nearestDistanceSq) continue;
                nearest = bot;
                nearestDistanceSq = distanceSq;
            }
            if (nearest != null)
                OfferBotVoice(nearest.Id, faction, clips, nearest.Position, priority, listenerPosition);
        }

        bool OfferBotVoice(EId speakerId, BotVoiceFaction faction, AudioClip[] clips,
            Vector3 position, int priority, Vector3 listenerPosition)
        {
            if (!_canOfferBotVoice || clips == null || clips.Length == 0) return false;
            if (_botVoiceMemories.TryGetValue(speakerId, out var memory)
                && Time.unscaledTime < memory.NextVoiceTime) return false;

            float distanceSq = HorizontalDistanceSq(position, listenerPosition);
            if (distanceSq > BotVoiceMaxDistance * BotVoiceMaxDistance) return false;
            if (_hasBotVoiceCandidate && (priority < _botVoiceCandidate.Priority
                || priority == _botVoiceCandidate.Priority && distanceSq >= _botVoiceCandidate.DistanceSq))
                return false;

            _botVoiceCandidate = new BotVoiceCandidate
            {
                SpeakerId = speakerId,
                Faction = faction,
                Clips = clips,
                Position = position,
                ListenerPosition = listenerPosition,
                Priority = priority,
                DistanceSq = distanceSq,
            };
            _hasBotVoiceCandidate = true;
            return true;
        }

        void PlayBotVoice(in BotVoiceCandidate candidate, float now)
        {
            var clip = PickClip(candidate.Clips);
            if (clip == null) return;

            float distance = Mathf.Sqrt(candidate.DistanceSq);
            ResolveShotOcclusion(candidate.Position, candidate.ListenerPosition, distance,
                out float occlusionVolume, out float cutoff);
            float categoryVolume = candidate.Faction == BotVoiceFaction.Pmc
                ? Audio.PmcVoice : Audio.ScavVoice;

            var voice = AcquireVoice();
            voice.GameObject.transform.position = ListenerPlanePosition(candidate.Position);
            voice.Source.clip = clip;
            voice.SetMix(Volume(occlusionVolume, categoryVolume));
            voice.Source.pitch = Random.Range(0.98f, 1.02f);
            voice.Source.maxDistance = BotVoiceMaxDistance;
            voice.Source.minDistance = 2f;
            voice.LowPass.enabled = true;
            voice.LowPass.cutoffFrequency = cutoff;
            voice.Source.Play();
            voice.StartedAt = now;

            _botVoicePlayingUntil = now + clip.length / voice.Source.pitch;
            _nextBotVoiceTime = _botVoicePlayingUntil + Random.Range(2f, 3f);
            if (_botVoiceMemories.TryGetValue(candidate.SpeakerId, out var memory))
                memory.NextVoiceTime = _botVoicePlayingUntil + (candidate.Faction == BotVoiceFaction.Pmc
                    ? Random.Range(4f, 8f)
                    : Random.Range(3f, 6f));
        }

        bool TryGetBotVoiceIdentity(RaidState state, EId id,
            out BotVoiceFaction faction, out Vector3 position)
        {
            for (int i = 0; i < state.Bots.Count; i++)
            {
                if (state.Bots[i].Id != id) continue;
                faction = GetBotVoiceFaction(state.Bots[i].TypeId);
                position = state.Bots[i].Position;
                return faction != BotVoiceFaction.None;
            }
            if (_botVoiceMemories.TryGetValue(id, out var memory))
            {
                faction = memory.Faction;
                position = memory.Position;
                return faction != BotVoiceFaction.None;
            }
            faction = BotVoiceFaction.None;
            position = default;
            return false;
        }

        void RemoveStaleBotVoiceMemories(RaidState state)
        {
            _staleBotVoiceIds.Clear();
            foreach (var pair in _botVoiceMemories)
            {
                bool found = false;
                for (int i = 0; i < state.Bots.Count; i++)
                {
                    if (state.Bots[i].Id != pair.Key) continue;
                    found = true;
                    break;
                }
                if (!found) _staleBotVoiceIds.Add(pair.Key);
            }
            for (int i = 0; i < _staleBotVoiceIds.Count; i++)
                _botVoiceMemories.Remove(_staleBotVoiceIds[i]);
        }

        static BotVoiceFaction GetBotVoiceFaction(string typeId)
        {
            if (typeId == BotConstants.PMC.TypeId) return BotVoiceFaction.Pmc;
            if (typeId == BotConstants.Scav.TypeId) return BotVoiceFaction.Scav;
            return BotVoiceFaction.None;
        }

        public static (float Gain, float Interval) FootstepMix(bool sprinting, float adsBlend)
        {
            if (sprinting) return (0.9f, SprintStepInterval);
            return (0.68f * Mathf.Lerp(1f, AimStepGain, adsBlend),
                    Mathf.Lerp(WalkStepInterval, AimStepInterval, adsBlend));
        }

        void TickFootsteps(PlayerEntityState player, bool arena)
        {
            if (player == null || player.IsInMenu)
            {
                _stepProgress = 1f;
                _arenaRollPlayed = false;
                return;
            }
            if (player.IsRolling)
            {
                _stepProgress = 1f;
                // Solo rolls have their own pausable source. Keep arena audio unchanged.
                if (arena && !_arenaRollPlayed)
                {
                    PlaySpatial(_clips.Footsteps, player.Position,
                        Volume(1f, Audio.SprintFootsteps), 22f, 0.88f, 0.94f);
                    _arenaRollPlayed = true;
                }
                return;
            }

            _arenaRollPlayed = false;
            bool sprinting = player.IsSprinting;
            var (gain, interval) = FootstepMix(sprinting, player.AdsBlend);
            // Preserve the fraction of the current stride when entering or leaving ADS.
            _stepProgress = Mathf.Min(1f, _stepProgress + Time.deltaTime / interval);
            if (_stepProgress < 1f || new Vector2(player.Velocity.x, player.Velocity.z).sqrMagnitude < 0.16f)
                return;

            var steps = _clips.Steps(_stepSurface.Sample(player.Position), sprinting);
            PlaySpatial(steps, player.Position,
                Volume(gain, sprinting ? Audio.SprintFootsteps : Audio.WalkFootsteps), 20f,
                sprinting ? 0.94f : 0.98f, sprinting ? 1.01f : 1.03f);
            _stepProgress = 0f;
        }

        void TickMedicine(PlayerEntityState player, MedicineCue completion)
        {
            var source = _medicineSource;
            var previous = _medicine;
            _medicine.Update(player, source.isPlaying, completion);
            var cue = _medicine.Cue;
            if (cue == MedicineCue.None)
            {
                if (source.clip == null) return;
                if (player != null && source.isPlaying && !previous.Paused)
                {
                    source.volume = Mathf.MoveTowards(source.volume, 0f, Time.unscaledDeltaTime * 12f);
                    if (source.volume > 0f) return;
                }
                source.Stop();
                source.clip = null;
                return;
            }

            bool changed = previous.Cue != cue;
            if (changed)
            {
                source.Stop();
                var clips = cue switch
                {
                    MedicineCue.Open => _clips.MedkitOpen,
                    MedicineCue.Work => _clips.MedkitWork,
                    MedicineCue.Close => _clips.MedkitClose,
                    MedicineCue.Tear => _clips.BandageTear,
                    MedicineCue.Wrap => _clips.BandageWrap,
                    _ => _clips.BandageTie
                };
                source.clip = clips.Length > 0 ? PickClip(clips) : null;
                source.loop = cue == MedicineCue.Work || cue == MedicineCue.Wrap;
                source.volume = 0f;
            }
            float gain = Volume(source.loop ? .23f : .52f, Audio.Medicine) * AudioPreferences.EffectsGain;
            source.volume = source.loop ? Mathf.Min(gain, source.volume + Time.unscaledDeltaTime * 3f) : gain;
            if (changed && source.clip != null) source.Play();
            if (_medicine.Paused && (changed || !previous.Paused)) source.Pause();
            else if (!_medicine.Paused && previous.Paused && !changed) source.UnPause();
        }

        void TickLootSearch(PlayerEntityState player, LootSearchFeedback search)
        {
            if (player == null)
                _latch = default;
            else
            {
                var (opened, closed) = _latch.Update(player.LootTargetId, search);
                if (closed) PlayLocal(_clips.SearchLatch, Volume(.36f, Audio.Loot), .78f, 0f);
                if (opened) PlayLocal(_clips.SearchLatch, Volume(.42f, Audio.Loot), 1f, 0f);
            }
            if (player == null || !search.Target.IsValid || search.Target != player.LootTargetId)
                search = default;
            if (search.Revealed)
                PlayLocal(_clips.Reveal, Volume(.38f, Audio.Loot), 1f, 0f);
            if (!search.Searching)
            {
                if (_searchTarget.IsValid)
                {
                    if (player != null && !_searchPaused && _searchLoop.isPlaying)
                    {
                        _searchLoop.volume = Mathf.MoveTowards(_searchLoop.volume, 0f, Time.unscaledDeltaTime * 4f);
                        if (_searchLoop.volume > 0f) return;
                    }
                    _searchLoop.Stop();
                    _searchTarget = EId.None;
                    _searchPaused = false;
                }
                return;
            }
            bool paused = search.Suspended || player.IsPaused;
            if (search.Target != _searchTarget)
            {
                _searchLoop.Stop();
                _searchTarget = EId.None;
                _searchPaused = false;
                if (paused) return;
                _searchTarget = search.Target;
                if (!search.IsContainer)
                    PlayLocal(_clips.SearchCloth, Volume(.42f, Audio.Loot), 1f, 0f);
                _searchLoop.volume = 0f;
                if (_searchLoop.clip != null) _searchLoop.Play();
            }
            float gain = Volume(.24f, Audio.Loot) * AudioPreferences.EffectsGain;
            _searchLoop.volume = Mathf.Min(gain, _searchLoop.volume + Time.unscaledDeltaTime * 2f);
            if (_searchPaused == paused) return;
            _searchPaused = paused;
            if (_searchPaused) _searchLoop.Pause();
            else _searchLoop.UnPause();
        }

        void TickBackpack(PlayerEntityState player, bool playClose)
        {
            var (opened, closed) = _backpack.Update(player);
            if (opened || (closed && playClose))
                PlaySpatial(opened ? _clips.BackpackOpen : _clips.BackpackClose,
                    player.Position, Volume(.75f, Audio.BackpackOpen), 18f, .98f, 1.02f);
        }

        public void PlayRifleCasing(Vector3 point)
        {
            if (_root == null) return;
            PlaySpatial(_clips.Weapon(FiringPattern.Auto).Casings, point, Volume(0.8f, Audio.RifleCasing), 30f);
        }

        void TickDelayed()
        {
            // Scaled time holds casings and body falls while the pause menu is open.
            float now = Time.time;
            for (int i = _delayed.Count - 1; i >= 0; i--)
            {
                var delayed = _delayed[i];
                if (now < delayed.PlayAt) continue;
                PlaySpatial(delayed.Clips, delayed.Position, delayed.Volume, 30f);
                _delayed.RemoveAt(i);
            }
        }

        // Filters affect every source on their GameObject. Keep them off the music host.
        AudioSource CreateAmbienceSource(string name, out AudioLowPassFilter filter)
        {
            var host = new GameObject(name);
            host.transform.SetParent(_root, false);
            var source = host.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 0f;
            filter = host.AddComponent<AudioLowPassFilter>();
            filter.cutoffFrequency = 22000f;
            return source;
        }

        static bool ProbeEnclosure(Vector3 feet, bool wasInside)
        {
            var origin = feet + Vector3.up * 1.75f;
            int mask = BotConstants.VisionBlockingMask;
            const QueryTriggerInteraction ignore = QueryTriggerInteraction.Ignore;
            bool covered = Physics.Raycast(origin, Vector3.up, out var roof, 10f, mask, ignore)
                && roof.normal.y < -.5f && roof.collider.bounds.size.x >= 2f
                && roof.collider.bounds.size.z >= 2f;

            // Top-down buildings may have no physical roof. Sample above low cover.
            // Require walls on different axes so a narrow street doesn't count as a room.
            const int rays = 16;
            int walls = 0;
            Vector3 firstNormal = default;
            bool corner = false;
            for (int i = 0; i < rays; i++)
            {
                float angle = i * (2f * Mathf.PI / rays);
                var dir = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                if (!Physics.Raycast(origin, dir, out var hit, 13f, mask, ignore)
                    || Mathf.Abs(hit.normal.y) > .35f) continue;
                var size = hit.collider.bounds.size;
                if (Mathf.Max(size.x, size.z) < 1.2f || size.y < 1.4f) continue;
                if (walls == 0) firstNormal = hit.normal;
                else if (Mathf.Abs(Vector3.Dot(firstNormal, hit.normal)) < .65f) corner = true;
                walls++;
            }

            if (covered && walls >= 4) return true;
            return corner && walls >= (wasInside ? 10 : 12);
        }

        void UpdateEnclosure(PlayerEntityState player)
        {
            if (player == null) _indoors = false;
            else if (Time.unscaledTime >= _nextEnclosureCheck)
            {
                _indoors = ProbeEnclosure(player.Position, _indoors);
                _nextEnclosureCheck = Time.unscaledTime + .1f;
            }

            float target = _indoors ? 1f : 0f;
            if (_indoorBlend == target) return;
            _indoorBlend = Mathf.MoveTowards(_indoorBlend, target,
                Time.unscaledDeltaTime / (_indoors ? .65f : 1.2f));
            float blend = Mathf.SmoothStep(0f, 1f, _indoorBlend);
            _windFilter.cutoffFrequency = _birdFilter.cutoffFrequency =
                22000f * Mathf.Pow(1600f / 22000f, blend);
        }

        // Dedicated 2D sources keep background sounds out of the combat voice pool.
        void TickMapAmbience(bool onMainMap, PlayerEntityState player)
        {
            if (!onMainMap && _ambienceFade <= 0f) return;
            if (_wind == null)
            {
                _wind = CreateAmbienceSource("Map wind", out _windFilter);
                _birds = CreateAmbienceSource("Map birds", out _birdFilter);
                _wind.loop = true;
                _wind.clip = _clips.MapWind;
            }

            if (onMainMap && _ambienceFade <= 0f)
            {
                _wind.volume = 0f;
                if (_wind.clip != null) _wind.Play();
                _nextBirdTime = Time.unscaledTime + _ambienceRandom.Next(3, 7);
            }

            _ambienceFade = Mathf.MoveTowards(_ambienceFade, onMainMap ? 1f : 0f,
                Time.unscaledDeltaTime * (onMainMap ? .5f : 2f));
            if (onMainMap) UpdateEnclosure(player);
            float gain = _ambienceFade * AudioPreferences.AmbienceGain
                * Mathf.SmoothStep(1f, .25f, _indoorBlend);
            _wind.volume = .12f * gain;
            _birds.volume = .035f * gain;
            if (!onMainMap)
            {
                if (_ambienceFade <= 0f)
                {
                    _wind.Stop();
                    _birds.Stop();
                }
                return;
            }

            if (Time.unscaledTime < _nextBirdTime) return;
            _nextBirdTime = Time.unscaledTime + _ambienceRandom.Next(9, 21);
            var calls = _clips.MapBirds;
            if (gain <= 0f || calls.Length == 0) return;
            int index = _ambienceRandom.Next(calls.Length);
            if (index == _lastBird && calls.Length > 1)
                index = (index + _ambienceRandom.Next(1, calls.Length)) % calls.Length;
            _lastBird = index;
            if (calls[index] == null) return;
            _birds.panStereo = _ambienceRandom.Next(-65, 66) * .01f;
            _birds.pitch = _ambienceRandom.Next(92, 109) * .01f;
            _birds.PlayOneShot(calls[index], _ambienceRandom.Next(70, 101) * .01f);
        }

        void TickSupplyTerminal(RaidState state)
        {
            // The screen follows the interaction zone even while its dialogue is open.
            foreach (var terminal in state.Workbenches)
            {
                if (terminal.Kind != BuildingKind.SupplyTerminal) continue;
                bool active = terminal.IsPlayerInInteractionZone;
                bool changed = active ? _activeTerminals.Add(terminal) : _activeTerminals.Remove(terminal);
                if (!changed) continue;
                // Proximity is already gated by the zone. The overhead camera listener can be
                // farther from the console than the entire audible range of a spatial cue.
                PlayLocal(active ? _clips.TerminalOn : _clips.TerminalOff, Volume(.6f, 1f), 1f, 0f);
            }
        }

        void TickMusic(RaidSession session)
        {
            bool inHideout = session?.LevelState?.LevelId == MapIds.HideoutLevelId;
            if (inHideout && !_musicSource.isPlaying && _clips.HideoutMusic.Length > 0)
            {
                _musicSource.clip = _clips.HideoutMusic[0];
                _musicFade = 0f;
                _musicSource.Play();
            }

            float targetVolume = inHideout ? Audio.Music : 0f;
            _musicFade = Mathf.MoveTowards(_musicFade, targetVolume,
                Time.unscaledDeltaTime / MusicFadeDuration);
            _musicSource.volume = _musicFade * AudioPreferences.MusicGain;

            if (!inHideout && _musicSource.isPlaying && _musicFade <= 0.001f)
            {
                _musicSource.Stop();
                _musicSource.clip = null;
            }
        }

        Voice PlaySpatial(AudioClip[] clips, Vector3 position, float volume, float maxDistance,
            float minPitch = 0.97f, float maxPitch = 1.03f, float lowPassCutoff = 22000f,
            float duration = 0f, float reverbMix = 1f)
        {
            if (clips == null || clips.Length == 0 || volume <= 0.001f) return null;
            var clip = PickClip(clips);
            if (clip == null) return null;

            var voice = AcquireVoice();
            voice.GameObject.transform.position = ListenerPlanePosition(position);
            voice.Source.clip = clip;
            voice.SetMix(volume, reverbMix);
            voice.Source.pitch = duration > 0f ? ReloadPitch(clip.length, duration) : Random.Range(minPitch, maxPitch);
            voice.Source.spatialBlend = 1f;
            voice.Source.maxDistance = maxDistance;
            voice.Source.minDistance = 2f;
            voice.LowPass.enabled = true;
            voice.LowPass.cutoffFrequency = lowPassCutoff;
            voice.Source.Play();
            voice.StartedAt = Time.unscaledTime;
            return voice;
        }

        void PlayLocal(AudioClip[] clips, float volume, float pitch, float reverbMix)
        {
            if (clips == null || clips.Length == 0 || volume <= 0.001f) return;
            var clip = PickClip(clips);
            if (clip == null) return;

            var voice = AcquireVoice();
            voice.Source.clip = clip;
            voice.SetMix(volume, reverbMix);
            voice.Source.pitch = pitch;
            voice.Source.spatialBlend = 0f;
            voice.LowPass.enabled = false;
            voice.Source.Play();
            voice.StartedAt = Time.unscaledTime;
        }

        AudioClip PickClip(AudioClip[] clips)
        {
            if (clips.Length == 1) return clips[0];
            int previous = _lastClipIndices.TryGetValue(clips, out int value) ? value : -1;
            int index = Random.Range(0, previous < 0 ? clips.Length : clips.Length - 1);
            if (previous >= 0 && index >= previous) index++;
            _lastClipIndices[clips] = index;
            return clips[index];
        }

        Voice AcquireVoice()
        {
            Voice victim = null;
            float lowest = float.PositiveInfinity;
            float now = Time.unscaledTime;
            foreach (var voice in _voices)
            {
                // A later reload cancellation must never stop a reassigned sound.
                if (voice == _reloadVoice) continue;
                // A paused source also reports isPlaying == false.
                if (!voice.Source.isPlaying && !voice.Paused) return voice;
                float cost = StealCost(voice.BaseVolume, now - voice.StartedAt,
                    voice.Source.clip != null ? voice.Source.clip.length : 0f);
                if (cost >= lowest) continue;
                lowest = cost;
                victim = voice;
            }
            victim.Source.Stop();
            victim.Paused = false;
            return victim;
        }

        // Quiet interface cues and nearly finished tails give way before a fresh shot.
        public static float StealCost(float volume, float age, float length) =>
            length > 0f ? volume * Mathf.Clamp01(1f - age / length) : 0f;

        void TickVoicePause(bool paused)
        {
            if (paused == _voicesPaused) return;
            _voicesPaused = paused;
            foreach (var voice in _voices)
            {
                if (paused && voice.Source.isPlaying)
                {
                    voice.Source.Pause();
                    voice.Paused = true;
                }
                else if (!paused && voice.Paused)
                {
                    voice.Source.UnPause();
                    voice.Paused = false;
                }
            }
            SetPaused(_chargeSource, paused);
        }

        // Leaving a raid from the pause menu must not release its frozen sounds later.
        void StopPausedVoices()
        {
            if (!_voicesPaused) return;
            _voicesPaused = false;
            foreach (var voice in _voices)
            {
                if (!voice.Paused) continue;
                voice.Source.Stop();
                voice.Paused = false;
            }
        }

        void EnsurePool()
        {
            if (_root != null) return;
            var root = new GameObject("[GameAudio]");
            Object.DontDestroyOnLoad(root);
            _root = root.transform;

            _musicSource = root.AddComponent<AudioSource>();
            _musicSource.playOnAwake = false;
            _musicSource.loop = true;
            _musicSource.spatialBlend = 0f;
            // Lower numbers survive when Unity runs out of real voices.
            _musicSource.priority = 0;
            _musicSource.outputAudioMixerGroup = GameAudioMixer.FindGroup("Music");
            _chargeSource = root.AddComponent<AudioSource>();
            _chargeSource.playOnAwake = false;
            _chargeSource.loop = true;
            _chargeSource.spatialBlend = 0f;
            _chargeSource.priority = CuePriority;
            var sfxGroup = GameAudioMixer.FindGroup("SFX");
            _chargeSource.outputAudioMixerGroup = sfxGroup;
            _searchLoop = root.AddComponent<AudioSource>();
            _searchLoop.playOnAwake = false;
            _searchLoop.loop = true;
            _searchLoop.clip = _clips.SearchLoop;
            _searchLoop.reverbZoneMix = 0f;
            _searchLoop.priority = CuePriority;
            _searchLoop.outputAudioMixerGroup = sfxGroup;
            _medicineSource = root.AddComponent<AudioSource>();
            _medicineSource.playOnAwake = false;
            _medicineSource.spatialBlend = 0f;
            _medicineSource.reverbZoneMix = 0f;
            _medicineSource.priority = CuePriority;
            _medicineSource.outputAudioMixerGroup = sfxGroup;
            _raidSignalSource = root.AddComponent<AudioSource>();
            _raidSignalSource.playOnAwake = false;
            _raidSignalSource.spatialBlend = 0f;
            _raidSignalSource.reverbZoneMix = 0f;
            _raidSignalSource.priority = CuePriority;
            _raidSignalSource.outputAudioMixerGroup = sfxGroup;
            CreateConditionSources(root, sfxGroup);
            for (int i = 0; i < PoolSize; i++)
            {
                var go = new GameObject($"Voice_{i:00}");
                go.transform.SetParent(_root, false);
                var source = go.AddComponent<AudioSource>();
                source.playOnAwake = false;
                source.spatialBlend = 1f;
                source.rolloffMode = AudioRolloffMode.Linear;
                source.dopplerLevel = 0f;
                source.outputAudioMixerGroup = sfxGroup;
                var lowPass = go.AddComponent<AudioLowPassFilter>();
                lowPass.cutoffFrequency = 22000f;
                _voices.Add(new Voice { GameObject = go, Source = source, LowPass = lowPass });
            }
        }

        static bool TryGetEntityPosition(RaidState state, EId id, out Vector3 position)
        {
            if (state.PlayerEntity != null && state.PlayerEntity.Id == id)
            {
                position = state.PlayerEntity.Position;
                return true;
            }
            for (int i = 0; i < state.Bots.Count; i++)
            {
                if (state.Bots[i].Id != id) continue;
                position = state.Bots[i].Position;
                return true;
            }
            position = default;
            return false;
        }

        static float HorizontalDistance(Vector3 a, Vector3 b)
        {
            return Mathf.Sqrt(HorizontalDistanceSq(a, b));
        }

        static float HorizontalDistanceSq(Vector3 a, Vector3 b)
        {
            float dx = a.x - b.x;
            float dz = a.z - b.z;
            return dx * dx + dz * dz;
        }

        static Vector3 ListenerPlanePosition(Vector3 worldPosition)
        {
            var camera = Camera.main;
            if (camera != null) worldPosition.y = camera.transform.position.y;
            return worldPosition;
        }

        static ViewCheatsAudioSection Audio => ViewCheats.Config.Audio;

        static float Volume(float baseVolume, float effectMultiplier) =>
            baseVolume * Audio.MasterSfx * effectMultiplier;

        public void Dispose()
        {
            _shotgunImpacts.Clear();
            _delayed.Clear();
            _voices.Clear();
            _botVoiceMemories.Clear();
            _staleBotVoiceIds.Clear();
            ResetConditions();
            _rollSource = _breathSource = _pulseSource = null;
            _arenaRollPlayed = false;
            _fireLoops.Clear();
            if (_root != null) Object.Destroy(_root.gameObject);
            _root = null;
            _musicSource = null;
            _chargeSource = null;
            _searchLoop = null;
            _medicineSource = null;
            _medicine = default;
            _raidSignalSource = null;
            _raidSignals = default;
            _playingSignal = RaidCue.None;
            _latch = default;
            _searchTarget = EId.None;
            _searchPaused = false;
            _reloadVoice = null;
            _voicesPaused = false;
            _activeTerminals.Clear();
            _wind = _birds = null;
            _windFilter = _birdFilter = null;
            _indoorBlend = _nextEnclosureCheck = 0f;
            _indoors = false;
            _ambienceFade = 0f;
            _lastBird = -1;
            _backpack = default;
            _botVoicePlayingUntil = 0f;
            _nextBotVoiceTime = 0f;
        }
    }
}
