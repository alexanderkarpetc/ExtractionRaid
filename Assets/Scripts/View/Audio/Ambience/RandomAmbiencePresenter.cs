using System;
using System.Collections.Generic;
using Session;
using UnityEngine;
using UnityEngine.SceneManagement;
using Random = UnityEngine.Random;

namespace View.Audio.Ambience
{
    /// <summary>
    /// Random one-shot ambience (stage 6). Each event runs its own timer; when it fires, a positional event
    /// plays at a random Ambient Anchor of its categories inside its distance ring, a 2D event (wind gust)
    /// plays unplaced. Gusts pull wind-driven events (tarp, sheet metal, window, tree) a moment later.
    /// Events never imitate people. Presentation only.
    /// </summary>
    public sealed class RandomAmbiencePresenter
    {
        sealed class EventState
        {
            public RandomAmbienceConfig.EventRule Rule;
            public AudioClip[] Clips;
            public float NextAt;
            public int LastClip = -1;
            public float ForcedAt = float.MaxValue;   // set by a gust
        }

        sealed class Voice
        {
            public AudioSource Source;
            public float EndsAt;
        }

        readonly RandomAmbienceConfig _config;
        readonly Func<AcousticZoneType> _currentType;
        readonly Dictionary<string, List<Transform>> _anchorTransforms = new();
        readonly Dictionary<string, List<Vector3>> _anchors = new();
        readonly List<EventState> _events = new();
        readonly List<Voice> _voices = new();
        readonly List<int> _scratch = new();
        readonly List<Vector3> _ring = new();

        GameObject _root;
        int _sceneSignature;
        float _nextRecollectAt;
        bool _resetTimers;

        public RandomAmbiencePresenter(RandomAmbienceConfig config, Func<AcousticZoneType> currentType)
        {
            _config = config;
            _currentType = currentType;
        }

        /// <summary>Optional veto by event id and position, e.g. birds that fell silent after a gunshot.</summary>
        public Func<string, Vector3, bool> Suppress { get; set; }

        // Bird and movement sounds use the same active tree positions on scene entry.
        public IReadOnlyList<Vector3> PrepareAnchors()
        {
            int signature = SceneSignature();
            float now = Time.unscaledTime;
            if (signature != _sceneSignature || (_config.RecollectSeconds > 0f && now >= _nextRecollectAt))
            {
                _resetTimers |= signature != _sceneSignature;
                _sceneSignature = signature;
                _nextRecollectAt = now + _config.RecollectSeconds;
                CollectAnchors();
            }
            return _anchors.TryGetValue("Tree", out var trees) ? trees : Array.Empty<Vector3>();
        }

        public int AnchorCount(string category) => _anchors.TryGetValue(category, out var list) ? list.Count : 0;

        public void LateTick(RaidSession session)
        {
            var player = session?.RaidState?.PlayerEntity;
            if (player == null) return;

            float now = Time.unscaledTime;
            EnsureRoot();
            if (_resetTimers)
            {
                ResetTimers(now);
                _resetTimers = false;
            }

            var type = _currentType != null ? _currentType() : AcousticZoneType.Outdoor;
            foreach (var e in _events)
            {
                bool forced = now >= e.ForcedAt;
                if (!forced && now < e.NextAt) continue;
                if (forced) e.ForcedAt = float.MaxValue;
                else e.NextAt = now + Interval(e.Rule);
                if (!e.Rule.Enabled || e.Clips.Length == 0) continue;
                if (!RandomAmbiencePicker.TypeAllowed(e.Rule.AllowedTypes, type)) continue;
                if (Fire(e, player.Position, now) && e.Rule.IsGust) PullGustFollowers(now);
            }
        }

        bool Fire(EventState e, Vector3 listener, float now)
        {
            bool positional = e.Rule.AnchorCategories is { Length: > 0 };
            Vector3 position = default;
            if (positional && !PickPosition(e.Rule, listener, out position)) return false;
            if (positional && Suppress != null && Suppress(e.Rule.Id, position)) return false;

            var voice = FreeVoice(now);
            if (voice == null) return false;

            e.LastClip = RandomAmbiencePicker.NextClip(e.Clips.Length, e.LastClip, Random.value);
            var clip = e.Clips[e.LastClip];
            var s = voice.Source;
            s.clip = clip;
            s.spatialBlend = positional ? 1f : 0f;
            s.minDistance = e.Rule.AudibleMinDistance;
            s.maxDistance = Mathf.Max(e.Rule.AudibleMinDistance + 0.1f, e.Rule.AudibleMaxDistance);
            s.pitch = Random.Range(Mathf.Min(e.Rule.PitchMin, e.Rule.PitchMax), Mathf.Max(e.Rule.PitchMin, e.Rule.PitchMax));
            s.volume = Random.Range(Mathf.Min(e.Rule.VolumeMin, e.Rule.VolumeMax), Mathf.Max(e.Rule.VolumeMin, e.Rule.VolumeMax))
                       * _config.Master * AudioPreferences.AmbienceGain;
            s.panStereo = positional ? 0f : Random.Range(-0.35f, 0.35f);
            if (positional)
            {
                var camera = Camera.main;
                if (camera != null) position.y = camera.transform.position.y;
                s.transform.position = position;
            }
            s.Play();
            voice.EndsAt = now + clip.length / Mathf.Max(0.1f, s.pitch) + 0.1f;
            return true;
        }

        bool PickPosition(RandomAmbienceConfig.EventRule rule, Vector3 listener, out Vector3 position)
        {
            position = default;
            _ring.Clear();
            foreach (var category in rule.AnchorCategories)
                if (_anchors.TryGetValue(category, out var list)) _ring.AddRange(list);
            int index = RandomAmbiencePicker.PickAnchor(_ring, listener, rule.MinDistance, rule.MaxDistance, Random.value, _scratch);
            if (index < 0) return false;
            position = _ring[index];
            return true;
        }

        void PullGustFollowers(float now)
        {
            foreach (var e in _events)
                if (!e.Rule.IsGust && e.Rule.GustChance > 0f && Random.value < e.Rule.GustChance)
                    e.ForcedAt = now + Random.Range(_config.GustFollowDelay.x, _config.GustFollowDelay.y);
        }

        Voice FreeVoice(float now)
        {
            foreach (var v in _voices)
                if (now >= v.EndsAt && !v.Source.isPlaying) return v;
            return null; // never cut a running event: skipping one is inaudible, a cut is not
        }

        static float Interval(RandomAmbienceConfig.EventRule rule) =>
            Random.Range(Mathf.Min(rule.IntervalMin, rule.IntervalMax), Mathf.Max(rule.IntervalMin, rule.IntervalMax));

        void ResetTimers(float now)
        {
            foreach (var e in _events)
            {
                // Spread first events out so a scene does not open with everything at once.
                e.NextAt = now + _config.StartDelaySeconds + Random.Range(0f, Interval(e.Rule));
                e.ForcedAt = float.MaxValue;
            }
        }

        void CollectAnchors()
        {
            AmbientAnchorCollector.Collect(_config, _anchorTransforms);
            _anchors.Clear();
            foreach (var pair in _anchorTransforms)
            {
                var positions = new List<Vector3>(pair.Value.Count);
                foreach (var t in pair.Value)
                    if (t != null && t.gameObject.activeInHierarchy) positions.Add(t.position);
                _anchors[pair.Key] = positions;
            }
            _anchorTransforms.Clear();
        }

        void EnsureRoot()
        {
            if (_root != null) return;
            _root = new GameObject("[RandomAmbience]");
            UnityEngine.Object.DontDestroyOnLoad(_root);
            var group = GameAudioMixer.FindGroup(_config.MixerGroup);
            for (int i = 0; i < Mathf.Max(1, _config.MaxVoices); i++)
            {
                var go = new GameObject($"Random_{i:00}");
                go.transform.SetParent(_root.transform, false);
                var source = go.AddComponent<AudioSource>();
                source.playOnAwake = false;
                source.loop = false;
                source.dopplerLevel = 0f;
                source.priority = 190;
                source.rolloffMode = AudioRolloffMode.Linear;
                source.outputAudioMixerGroup = group;
                _voices.Add(new Voice { Source = source });
            }

            _events.Clear();
            foreach (var rule in _config.Events ?? Array.Empty<RandomAmbienceConfig.EventRule>())
                if (rule != null)
                    _events.Add(new EventState { Rule = rule, Clips = LoadClips(rule) });
        }

        public static AudioClip[] LoadClips(RandomAmbienceConfig.EventRule rule)
        {
            var list = new List<AudioClip>();
            if (rule.Clips != null)
                foreach (var c in rule.Clips)
                    if (c != null) list.Add(c);
            if (list.Count == 0 && rule.ClipPaths != null)
                foreach (var path in rule.ClipPaths)
                {
                    if (string.IsNullOrEmpty(path)) continue;
                    var single = Resources.Load<AudioClip>(path);
                    if (single != null) list.Add(single);
                    else list.AddRange(Resources.LoadAll<AudioClip>(path));
                }
            if (list.Count == 0) Debug.LogWarning($"[RandomAmbience] Event '{rule.Id}' has no clips.");
            return list.ToArray();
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
            if (_root != null) UnityEngine.Object.Destroy(_root);
            _root = null;
            _voices.Clear();
            _events.Clear();
            _anchors.Clear();
            _anchorTransforms.Clear();
            _sceneSignature = 0;
            _resetTimers = false;
            _nextRecollectAt = 0f;
        }
    }
}
