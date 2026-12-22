using System.Collections.Generic;
using Adapters;
using Session;
using State;
using UnityEngine;
using UnityEngine.SceneManagement;
using Random = UnityEngine.Random;

namespace View.Audio.Ambience
{
    /// <summary>
    /// Stage 8 reactive ambience. Plays only in answer to a real cause: the player moving through a bush or tall grass,
    /// the player sprinting on a forest floor, an explosion, a bullet hitting masonry. Bots trigger nothing
    /// here and nothing here is heard by AI. Bushes are found by name (no colliders needed); forest floor
    /// is judged from the Tree anchors of the random-ambience config.
    /// </summary>
    public sealed class ReactiveAmbiencePresenter
    {
        sealed class Voice
        {
            public AudioSource Source;
            public float EndsAt;
        }

        struct Pending
        {
            public float At;
            public Vector3 Position;
        }

        readonly ReactiveAmbienceConfig _config;
        readonly PlanarPointGrid _bushes = new(4f);
        readonly PlanarPointGrid _trees = new(8f);
        readonly TerrainGrassSampler _grass = new();
        readonly List<Voice> _voices = new();
        readonly List<Pending> _pendingDebris = new();
        readonly List<Transform> _walk = new();
        readonly List<GameObject> _roots = new();
        readonly Dictionary<string, List<Transform>> _anchorScratch = new();

        AudioClip[] _rustleClips, _snapClips, _debrisClips, _grassClips;
        int _lastRustle = -1, _lastSnap = -1, _lastDebris = -1, _lastGrass = -1;
        GameObject _root;
        int _sceneSignature;

        bool _wasInBush, _hasLastPosition;
        bool _inGrass, _wasInGrass;
        float _grassAccumulated, _nextGrassProbeAt;
        Vector3 _lastPosition;
        float _rustleAccumulated, _snapAccumulated;
        float _nextSnapAllowedAt, _nextDebrisHitAllowedAt;

        public ReactiveAmbiencePresenter(ReactiveAmbienceConfig config) => _config = config;

        public int BushCount => _bushes.Count;
        public int TreeCount => _trees.Count;

        public void LateTick(RaidSession session)
        {
            var player = session?.RaidState?.PlayerEntity;
            if (player == null) return;
            float now = Time.unscaledTime;
            EnsureRoot();

            int signature = SceneSignature();
            if (signature != _sceneSignature)
            {
                _sceneSignature = signature;
                CollectPoints();
                _hasLastPosition = false;
                _wasInBush = false;
            }

            TickMovement(player, now);
            ReadEvents(session, player.Position, now);
            FlushPendingDebris(now);
        }

        // ---------- player movement: bush and grass rustle, branch snap ----------

        void TickMovement(PlayerEntityState player, float now)
        {
            var position = player.Position;
            float moved = _hasLastPosition ? Planar(position - _lastPosition) : 0f;
            // A teleport (spawn, extraction) is not movement.
            if (moved > 5f) moved = 0f;
            _lastPosition = position;
            _hasLastPosition = true;

            if (player.IsInMenu || player.IsRolling)
            {
                _wasInBush = false;
                _wasInGrass = false;
                return;
            }

            float speed = new Vector2(player.Velocity.x, player.Velocity.z).magnitude;
            bool inBush = _bushes.Nearest(position, _config.BushRadius, out _);
            if (_config.BushRustle.Enabled && ReactiveAmbienceRules.ShouldRustle(inBush, _wasInBush, speed,
                    _config.RustleMinSpeed, moved, _config.RustleEveryMeters, ref _rustleAccumulated))
            {
                float boost = player.IsSprinting ? _config.SprintRustleBoost : 1f;
                Play(_config.BushRustle, _rustleClips, ref _lastRustle, position, now, boost);
            }
            _wasInBush = inBush;

            // Tall grass: only where there is no bush, so the two never stack.
            if (now >= _nextGrassProbeAt)
            {
                _nextGrassProbeAt = now + 0.1f;
                _inGrass = !inBush && _grass.IsGrassAt(position, _config.GrassMinDensity);
            }
            bool inGrass = _inGrass && !inBush;
            if (_config.GrassRustle.Enabled && ReactiveAmbienceRules.ShouldRustle(inGrass, _wasInGrass, speed,
                    _config.RustleMinSpeed, moved, _config.GrassRustleEveryMeters, ref _grassAccumulated))
            {
                float boost = player.IsSprinting ? _config.SprintRustleBoost : 1f;
                Play(_config.GrassRustle, _grassClips, ref _lastGrass, position, now, boost);
            }
            _wasInGrass = inGrass;

            if (!_config.BranchSnap.Enabled || !player.IsSprinting || inBush || speed < _config.RustleMinSpeed)
            {
                _snapAccumulated = 0f;
                return;
            }
            _snapAccumulated += moved;
            if (_snapAccumulated < _config.SnapEveryMeters) return;
            _snapAccumulated -= _config.SnapEveryMeters;
            if (now < _nextSnapAllowedAt || Random.value >= _config.SnapChance) return;
            if (_trees.CountWithin(position, _config.ForestRadius, _config.ForestMinTrees) < _config.ForestMinTrees) return;
            if (Play(_config.BranchSnap, _snapClips, ref _lastSnap, position, now, 1f))
                _nextSnapAllowedAt = now + _config.SnapCooldownSeconds;
        }

        // ---------- events: explosions and hits ----------

        void ReadEvents(RaidSession session, Vector3 playerPosition, float now)
        {
            if (!_config.Debris.Enabled) return;
            var events = session.ConsumeEvents().All;
            for (int i = 0; i < events.Count; i++)
            {
                var e = events[i];
                if (e.Type == RaidEventType.GrenadeExploded)
                {
                    if (Planar(e.Position - playerPosition) > _config.Debris.MaxDistance) continue;
                    float delay = Random.Range(_config.DebrisExplosionDelay.x, _config.DebrisExplosionDelay.y);
                    _pendingDebris.Add(new Pending { At = now + delay, Position = e.Position });
                }
                else if (e.Type == RaidEventType.ProjectileHit)
                {
                    if (now < _nextDebrisHitAllowedAt) continue;
                    var surface = string.IsNullOrEmpty(e.StringPayload2) ? e.StringPayload : e.StringPayload2;
                    if (!ReactiveAmbienceRules.SurfaceIn(surface, _config.DebrisSurfaces)) continue;
                    if (Planar(e.Position - playerPosition) > _config.DebrisHitMaxDistance) continue;
                    if (Random.value >= _config.DebrisHitChance) continue;
                    _nextDebrisHitAllowedAt = now + _config.DebrisHitCooldownSeconds;
                    _pendingDebris.Add(new Pending { At = now + Random.Range(0.05f, 0.2f), Position = e.Position });
                }
            }
        }

        void FlushPendingDebris(float now)
        {
            for (int i = _pendingDebris.Count - 1; i >= 0; i--)
            {
                if (now < _pendingDebris[i].At) continue;
                Play(_config.Debris, _debrisClips, ref _lastDebris, _pendingDebris[i].Position, now, 1f);
                _pendingDebris.RemoveAt(i);
            }
        }

        // ---------- playback ----------

        bool Play(ReactiveAmbienceConfig.Sound sound, AudioClip[] clips, ref int last, Vector3 position, float now, float gain)
        {
            if (clips == null || clips.Length == 0) return false;
            var voice = FreeVoice(now);
            if (voice == null) return false;
            last = RandomAmbiencePicker.NextClip(clips.Length, last, Random.value);
            var clip = clips[last];
            var s = voice.Source;
            s.clip = clip;
            s.maxDistance = sound.MaxDistance;
            s.pitch = Random.Range(Mathf.Min(sound.PitchMin, sound.PitchMax), Mathf.Max(sound.PitchMin, sound.PitchMax));
            s.volume = Mathf.Clamp01(Random.Range(Mathf.Min(sound.VolumeMin, sound.VolumeMax), Mathf.Max(sound.VolumeMin, sound.VolumeMax))
                                     * gain) * _config.Master * AudioPreferences.AmbienceGain;
            var camera = Camera.main;
            if (camera != null) position.y = camera.transform.position.y; // listener plane, like other world sounds
            s.transform.position = position;
            s.Play();
            voice.EndsAt = now + clip.length / Mathf.Max(0.1f, s.pitch) + 0.05f;
            return true;
        }

        Voice FreeVoice(float now)
        {
            Voice oldest = null;
            foreach (var v in _voices)
            {
                if (now >= v.EndsAt && !v.Source.isPlaying) return v;
                if (oldest == null || v.EndsAt < oldest.EndsAt) oldest = v;
            }
            // Reactions answer the player's own actions, so a late one is worse than cutting the oldest.
            return oldest;
        }

        void EnsureRoot()
        {
            if (_root != null) return;
            _root = new GameObject("[ReactiveAmbience]");
            Object.DontDestroyOnLoad(_root);
            var group = GameAudioMixer.FindGroup(_config.MixerGroup);
            for (int i = 0; i < Mathf.Max(1, _config.MaxVoices); i++)
            {
                var go = new GameObject($"Reactive_{i:00}");
                go.transform.SetParent(_root.transform, false);
                var source = go.AddComponent<AudioSource>();
                source.playOnAwake = false;
                source.loop = false;
                source.spatialBlend = 1f;
                source.dopplerLevel = 0f;
                source.minDistance = 2f;
                source.rolloffMode = AudioRolloffMode.Linear;
                source.priority = 150;
                source.outputAudioMixerGroup = group;
                _voices.Add(new Voice { Source = source });
            }
            _rustleClips = LoadClips(_config.BushRustle, "BushRustle");
            _snapClips = LoadClips(_config.BranchSnap, "BranchSnap");
            _debrisClips = LoadClips(_config.Debris, "Debris");
            _grassClips = LoadClips(_config.GrassRustle, "GrassRustle");
        }

        static AudioClip[] LoadClips(ReactiveAmbienceConfig.Sound sound, string label)
        {
            var list = new List<AudioClip>();
            if (sound.Clips != null)
                foreach (var c in sound.Clips)
                    if (c != null) list.Add(c);
            if (list.Count == 0 && !string.IsNullOrEmpty(sound.ClipFolder))
                list.AddRange(Resources.LoadAll<AudioClip>(sound.ClipFolder));
            if (list.Count == 0 && sound.Enabled) Debug.LogWarning($"[ReactiveAmbience] '{label}' has no clips.");
            return list.ToArray();
        }

        // ---------- scene points ----------

        void CollectPoints()
        {
            _bushes.Clear();
            for (int s = 0; s < SceneManager.sceneCount; s++)
            {
                var scene = SceneManager.GetSceneAt(s);
                if (!scene.isLoaded) continue;
                _roots.Clear();
                scene.GetRootGameObjects(_roots);
                foreach (var root in _roots)
                {
                    _walk.Clear();
                    root.GetComponentsInChildren(false, _walk);
                    foreach (var t in _walk)
                    {
                        if (!ReactiveAmbienceRules.NameMatches(t.name, _config.BushNameContains, _config.BushExcludeNameContains)) continue;
                        // One point per bush: skip parts whose parent is already a bush.
                        var parent = t.parent;
                        if (parent != null && ReactiveAmbienceRules.NameMatches(parent.name, _config.BushNameContains,
                                _config.BushExcludeNameContains)) continue;
                        _bushes.Add(t.position);
                    }
                }
            }

            _trees.Clear();
            AmbientAnchorCollector.Collect(RandomAmbienceConfig.LoadOrDefault(), _anchorScratch);
            if (_anchorScratch.TryGetValue("Tree", out var trees))
                foreach (var t in trees)
                    if (t != null && t.gameObject.activeInHierarchy) _trees.Add(t.position);
            _anchorScratch.Clear();

            _grass.Collect(_config.GrassPrototypeNameContains);
            _inGrass = _wasInGrass = false;
        }

        static float Planar(Vector3 v) => new Vector2(v.x, v.z).magnitude;

        static int SceneSignature()
        {
            int hash = SceneManager.sceneCount;
            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                var scene = SceneManager.GetSceneAt(i);
                hash = hash * 31 + scene.handle;
                hash = hash * 31 + (scene.isLoaded ? 1 : 0);
            }
            return hash;
        }

        public void Dispose()
        {
            if (_root != null) Object.Destroy(_root);
            _root = null;
            _voices.Clear();
            _pendingDebris.Clear();
            _bushes.Clear();
            _trees.Clear();
            _grass.Clear();
            _inGrass = _wasInGrass = false;
            _sceneSignature = 0;
            _hasLastPosition = false;
            _wasInBush = false;
        }
    }
}
