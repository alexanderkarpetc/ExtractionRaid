using System.Collections.Generic;
using Adapters;
using Session;
using UnityEngine;
using UnityEngine.SceneManagement;
using Random = UnityEngine.Random;

namespace View.Audio.Ambience
{
    /// <summary>
    /// Stage 9: local bird reaction. Gunfire (anyone's) and explosions disturb nearby bird zones: a calm
    /// zone's flock takes off from its nearest tree and the zone goes silent, so random songbirds and crows
    /// stop there (see <see cref="Suppresses"/>), then return. Reads events only; changes no gameplay and
    /// feeds nothing to AI.
    /// </summary>
    public sealed class BirdReactionPresenter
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

        readonly BirdReactionConfig _config;
        readonly BirdZoneMap _zones;
        readonly PlanarPointGrid _trees = new(8f);
        readonly List<Vector2Int> _disturbed = new();
        readonly List<(float Distance, Vector3 Position)> _candidates = new();
        readonly List<Pending> _pending = new();
        readonly List<Voice> _voices = new();
        readonly Dictionary<string, List<Transform>> _anchorScratch = new();
        readonly HashSet<string> _silenced = new();

        AudioClip[] _clips;
        int _lastClip = -1;
        GameObject _root;
        int _sceneSignature;

        public BirdReactionPresenter(BirdReactionConfig config)
        {
            _config = config;
            _zones = new BirdZoneMap(config.ZoneSize);
            foreach (var id in config.SilencedEventIds ?? System.Array.Empty<string>())
                if (!string.IsNullOrEmpty(id)) _silenced.Add(id);
        }

        /// <summary>True when a random-ambience event with this id must not play at this position now.</summary>
        public bool Suppresses(string eventId, Vector3 position) =>
            _config.Enabled && eventId != null && _silenced.Contains(eventId) &&
            _zones.StateAt(position, Time.unscaledTime) == BirdZoneState.Silent;

        public BirdZoneState StateAt(Vector3 position) => _zones.StateAt(position, Time.unscaledTime);

        public void LateTick(RaidSession session)
        {
            var player = session?.RaidState?.PlayerEntity;
            if (player == null || !_config.Enabled) return;
            float now = Time.unscaledTime;
            EnsureRoot();

            int signature = SceneSignature();
            if (signature != _sceneSignature)
            {
                _sceneSignature = signature;
                CollectTrees();
                _zones.Clear();
                _pending.Clear();
            }

            var events = session.ConsumeEvents().All;
            for (int i = 0; i < events.Count; i++)
            {
                var e = events[i];
                if (e.Type == RaidEventType.WeaponFired) Disturb(e.Position, _config.GunshotRadius, player.Position, now);
                else if (e.Type == RaidEventType.GrenadeExploded) Disturb(e.Position, _config.ExplosionRadius, player.Position, now);
            }

            for (int i = _pending.Count - 1; i >= 0; i--)
            {
                if (now < _pending[i].At) continue;
                PlayTakeoff(_pending[i].Position, now);
                _pending.RemoveAt(i);
            }
        }

        void Disturb(Vector3 at, float radius, Vector3 player, float now)
        {
            float silence = Random.Range(Mathf.Min(_config.SilenceSeconds.x, _config.SilenceSeconds.y),
                Mathf.Max(_config.SilenceSeconds.x, _config.SilenceSeconds.y));
            _zones.Disturb(at, radius, now, silence, _config.ExtendSeconds, _config.MaxSilenceSeconds, _disturbed);
            if (_disturbed.Count == 0) return;

            // Each newly disturbed zone with a flock takes off from its tree nearest the zone centre;
            // only the few closest to the player are played, so one shot never sounds like a stampede.
            _candidates.Clear();
            foreach (var zone in _disturbed)
            {
                if (!_trees.Nearest(_zones.Center(zone), _config.FlockSearchRadius, out var tree)) continue;
                float d = new Vector2(tree.x - player.x, tree.z - player.z).magnitude;
                if (d <= _config.TakeoffMaxDistance) _candidates.Add((d, tree));
            }
            _candidates.Sort((a, b) => a.Distance.CompareTo(b.Distance));
            for (int i = 0; i < _candidates.Count && i < _config.MaxTakeoffsPerEvent; i++)
            {
                float delay = Random.Range(Mathf.Min(_config.TakeoffDelay.x, _config.TakeoffDelay.y),
                    Mathf.Max(_config.TakeoffDelay.x, _config.TakeoffDelay.y));
                _pending.Add(new Pending { At = now + delay, Position = _candidates[i].Position });
            }
        }

        void PlayTakeoff(Vector3 position, float now)
        {
            if (_clips == null || _clips.Length == 0) return;
            Voice voice = null;
            foreach (var v in _voices)
                if (now >= v.EndsAt && !v.Source.isPlaying) { voice = v; break; }
            if (voice == null) return; // two flocks at once is plenty
            _lastClip = RandomAmbiencePicker.NextClip(_clips.Length, _lastClip, Random.value);
            var clip = _clips[_lastClip];
            var s = voice.Source;
            s.clip = clip;
            s.maxDistance = _config.AudibleMaxDistance;
            s.pitch = Random.Range(Mathf.Min(_config.PitchMin, _config.PitchMax), Mathf.Max(_config.PitchMin, _config.PitchMax));
            s.volume = Random.Range(Mathf.Min(_config.VolumeMin, _config.VolumeMax), Mathf.Max(_config.VolumeMin, _config.VolumeMax))
                       * AudioPreferences.AmbienceGain;
            var camera = Camera.main;
            if (camera != null) position.y = camera.transform.position.y;
            s.transform.position = position;
            s.Play();
            voice.EndsAt = now + clip.length / Mathf.Max(0.1f, s.pitch) + 0.05f;
        }

        void EnsureRoot()
        {
            if (_root != null) return;
            _root = new GameObject("[BirdReaction]");
            Object.DontDestroyOnLoad(_root);
            var group = GameAudioMixer.FindGroup(_config.MixerGroup);
            for (int i = 0; i < Mathf.Max(1, _config.MaxVoices); i++)
            {
                var go = new GameObject($"Flock_{i:00}");
                go.transform.SetParent(_root.transform, false);
                var source = go.AddComponent<AudioSource>();
                source.playOnAwake = false;
                source.loop = false;
                source.spatialBlend = 1f;
                source.dopplerLevel = 0f;
                source.minDistance = 6f;
                source.rolloffMode = AudioRolloffMode.Linear;
                source.priority = 160;
                source.outputAudioMixerGroup = group;
                _voices.Add(new Voice { Source = source });
            }

            var list = new List<AudioClip>();
            foreach (var c in _config.TakeoffClips ?? System.Array.Empty<AudioClip>())
                if (c != null) list.Add(c);
            if (list.Count == 0 && !string.IsNullOrEmpty(_config.TakeoffFolder))
                list.AddRange(Resources.LoadAll<AudioClip>(_config.TakeoffFolder));
            if (list.Count == 0) Debug.LogWarning("[BirdReaction] No flock takeoff clips.");
            _clips = list.ToArray();
        }

        void CollectTrees()
        {
            _trees.Clear();
            AmbientAnchorCollector.Collect(RandomAmbienceConfig.LoadOrDefault(), _anchorScratch);
            if (_anchorScratch.TryGetValue("Tree", out var trees))
                foreach (var t in trees)
                    if (t != null && t.gameObject.activeInHierarchy) _trees.Add(t.position);
            _anchorScratch.Clear();
        }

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
            _pending.Clear();
            _zones.Clear();
            _trees.Clear();
            _sceneSignature = 0;
        }
    }
}
