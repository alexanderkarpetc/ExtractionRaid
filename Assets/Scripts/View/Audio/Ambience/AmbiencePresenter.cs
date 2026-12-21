using System.Collections.Generic;
using Constants;
using Session;
using UnityEngine;

namespace View.Audio.Ambience
{
    /// <summary>
    /// Stage-1 environment ambience: continuous 2D loop layers whose volume and muffling follow
    /// the acoustic type around the player. Layers with two or more takes alternate between them
    /// with a long crossfade and a random start so the 30 s loops do not read as repeating.
    /// Pure presentation: never emits events and never feeds bot hearing.
    /// </summary>
    public sealed class AmbiencePresenter
    {
        sealed class LayerRuntime
        {
            public AmbienceConfig.Layer Config;
            public AudioClip[] Clips;
            public AudioSource[] Sources;     // two sources for take crossfades
            public AudioLowPassFilter[] Filters;
            public int Active;                 // index into Sources
            public int ClipIndex;
            public float Volume;               // smoothed layer volume (before take mix)
            public float TakeMix = 1f;         // 0..1 weight of the active source during a crossfade
            public float NextSwitchAt;
            public bool Playing;
        }

        readonly AmbienceConfig _config;
        readonly List<LayerRuntime> _layers = new();
        readonly List<AmbienceZone> _zones = new();
        readonly List<AmbienceZoneHit> _hits = new();
        readonly AcousticTypeTracker _tracker = new();

        GameObject _root;
        string _levelId;
        int _roofMask = -1;
        float _nextProbeAt;
        float _nextRescanAt;
        bool _roofAbove;
        float _sceneGain;
        float _cutoff = 22000f;
        AcousticZoneType _appliedSnapshotType = (AcousticZoneType)(-1);

        public AcousticZoneType CurrentType => _tracker.Current;

        public AmbiencePresenter(AmbienceConfig config) => _config = config;

        public void LateTick(RaidSession session)
        {
            var player = session?.RaidState?.PlayerEntity;
            float dt = Time.unscaledDeltaTime;
            float now = Time.unscaledTime;

            if (player == null)
            {
                if (_root == null) return;
                _sceneGain = Mathf.MoveTowards(_sceneGain, 0f, dt / _config.SceneFadeSeconds);
                ApplyVolumes(dt, now, _tracker.Current);
                if (_sceneGain <= 0f) StopAll();
                return;
            }

            EnsureRoot();
            string levelId = session.LevelState?.LevelId;
            bool hideout = levelId == MapIds.HideoutLevelId;
            if (levelId != _levelId)
            {
                _levelId = levelId;
                _tracker.Reset();
                _nextRescanAt = 0f;
                _nextProbeAt = 0f;
            }

            if (now >= _nextRescanAt) RescanZones(now);
            if (now >= _nextProbeAt) ProbeRoof(player.Position, now);

            _hits.Clear();
            foreach (var zone in _zones)
                if (zone != null && zone.isActiveAndEnabled && zone.Contains(player.Position))
                    _hits.Add(zone.Hit);

            var sceneDefault = hideout ? _config.HideoutDefault : _config.RaidDefault;
            // Roof fallback only turns outdoor scenes indoor; the hideout is already enclosed.
            bool roof = _roofAbove && sceneDefault == AcousticZoneType.Outdoor;
            var candidate = AmbienceZoneResolver.Resolve(_hits, roof, _config.RoofType, sceneDefault);
            var type = _tracker.Update(candidate, now, _config.SwitchHoldSeconds);

            _sceneGain = Mathf.MoveTowards(_sceneGain, 1f, dt / _config.SceneFadeSeconds);
            ApplySnapshot(type);
            ApplyVolumes(dt, now, type);
        }

        void ApplyVolumes(float dt, float now, AcousticZoneType type)
        {
            float targetCutoff = _config.SettingsFor(type).MuffleCutoffHz;
            // Move the cutoff in log space so the sweep sounds even.
            float logNow = Mathf.Log(_cutoff), logTarget = Mathf.Log(targetCutoff);
            _cutoff = Mathf.Exp(Mathf.MoveTowards(logNow, logTarget,
                Mathf.Abs(Mathf.Log(22000f) - Mathf.Log(200f)) * dt / _config.ZoneCrossfadeSeconds));

            float gain = _config.Master * AudioPreferences.AmbienceGain * _sceneGain;
            foreach (var layer in _layers)
            {
                float target = layer.Config.VolumeFor(type);
                layer.Volume = Mathf.MoveTowards(layer.Volume, target, dt / _config.ZoneCrossfadeSeconds);

                bool audible = layer.Volume > 0.0005f && gain > 0.0005f;
                if (audible && !layer.Playing) StartLayer(layer, now);
                else if (!audible && layer.Playing && target <= 0f) StopLayer(layer);
                if (!layer.Playing) continue;

                TickTakes(layer, dt, now);
                float v = layer.Volume * gain;
                int other = 1 - layer.Active;
                layer.Sources[layer.Active].volume = v * Mathf.Sin(layer.TakeMix * Mathf.PI * 0.5f);
                layer.Sources[other].volume = v * Mathf.Cos(layer.TakeMix * Mathf.PI * 0.5f);
                float cutoff = layer.Config.Muffled ? _cutoff : 22000f;
                layer.Filters[0].cutoffFrequency = cutoff;
                layer.Filters[1].cutoffFrequency = cutoff;
            }
        }

        void TickTakes(LayerRuntime layer, float dt, float now)
        {
            if (layer.TakeMix < 1f)
            {
                layer.TakeMix = Mathf.MoveTowards(layer.TakeMix, 1f, dt / _config.TakeCrossfadeSeconds);
                if (layer.TakeMix >= 1f) layer.Sources[1 - layer.Active].Stop();
                return;
            }
            if (layer.Clips.Length < 2 || now < layer.NextSwitchAt) return;

            layer.ClipIndex = (layer.ClipIndex + 1) % layer.Clips.Length;
            layer.Active = 1 - layer.Active;
            PlayFromRandomTime(layer.Sources[layer.Active], layer.Clips[layer.ClipIndex]);
            layer.TakeMix = 0f;
            layer.NextSwitchAt = now + NextSwitchDelay();
        }

        void StartLayer(LayerRuntime layer, float now)
        {
            if (layer.Clips.Length == 0) return;
            layer.ClipIndex = Random.Range(0, layer.Clips.Length);
            layer.Active = 0;
            layer.TakeMix = 1f;
            PlayFromRandomTime(layer.Sources[0], layer.Clips[layer.ClipIndex]);
            layer.Sources[1].Stop();
            layer.NextSwitchAt = now + NextSwitchDelay();
            layer.Playing = true;
        }

        static void StopLayer(LayerRuntime layer)
        {
            layer.Sources[0].Stop();
            layer.Sources[1].Stop();
            layer.Playing = false;
        }

        static void PlayFromRandomTime(AudioSource source, AudioClip clip)
        {
            source.clip = clip;
            source.volume = 0f;
            source.time = clip.length > 1f ? Random.Range(0f, clip.length - 0.5f) : 0f;
            source.Play();
        }

        float NextSwitchDelay()
        {
            float min = Mathf.Min(_config.TakeSwitchMinSeconds, _config.TakeSwitchMaxSeconds);
            float max = Mathf.Max(_config.TakeSwitchMinSeconds, _config.TakeSwitchMaxSeconds);
            return Random.Range(min, max);
        }

        void ApplySnapshot(AcousticZoneType type)
        {
            if (type == _appliedSnapshotType) return;
            _appliedSnapshotType = type;
            GameAudioMixer.TransitionTo(_config.SettingsFor(type).Snapshot, _config.ZoneCrossfadeSeconds);
        }

        void RescanZones(float now)
        {
            _nextRescanAt = now + _config.ZoneRescanSeconds;
            _zones.Clear();
            _zones.AddRange(Object.FindObjectsByType<AmbienceZone>(FindObjectsSortMode.None));
        }

        void ProbeRoof(Vector3 position, float now)
        {
            _nextProbeAt = now + _config.ProbeIntervalSeconds;
            if (_roofMask < 0) _roofMask = LayerMask.GetMask(_config.RoofLayers ?? System.Array.Empty<string>());
            _roofAbove = _roofMask != 0 && Physics.Raycast(position + Vector3.up * 0.5f, Vector3.up,
                _config.RoofRayLength, _roofMask, QueryTriggerInteraction.Ignore);
        }

        void EnsureRoot()
        {
            if (_root != null) return;
            _root = new GameObject("[Ambience]");
            Object.DontDestroyOnLoad(_root);
            _layers.Clear();
            foreach (var cfg in _config.Layers ?? System.Array.Empty<AmbienceConfig.Layer>())
            {
                if (cfg == null) continue;
                var clips = ResolveClips(cfg);
                if (clips.Length == 0)
                {
                    Debug.LogWarning($"[Ambience] Layer '{cfg.Id}' has no clips; skipped.");
                    continue;
                }
                var group = GameAudioMixer.FindGroup(cfg.MixerGroup);
                var runtime = new LayerRuntime
                {
                    Config = cfg, Clips = clips,
                    Sources = new AudioSource[2], Filters = new AudioLowPassFilter[2],
                };
                for (int i = 0; i < 2; i++)
                {
                    var go = new GameObject($"{cfg.Id}_{i}");
                    go.transform.SetParent(_root.transform, false);
                    var source = go.AddComponent<AudioSource>();
                    source.playOnAwake = false;
                    source.loop = true;
                    source.spatialBlend = 0f;
                    source.priority = 200; // below gameplay sounds when voices run out
                    source.dopplerLevel = 0f;
                    source.volume = 0f;
                    source.outputAudioMixerGroup = group;
                    var filter = go.AddComponent<AudioLowPassFilter>();
                    filter.cutoffFrequency = 22000f;
                    runtime.Sources[i] = source;
                    runtime.Filters[i] = filter;
                }
                _layers.Add(runtime);
            }
        }

        static AudioClip[] ResolveClips(AmbienceConfig.Layer cfg)
        {
            var list = new List<AudioClip>();
            if (cfg.Clips != null)
                foreach (var c in cfg.Clips)
                    if (c != null) list.Add(c);
            if (list.Count == 0 && cfg.ClipPaths != null)
                foreach (var path in cfg.ClipPaths)
                {
                    var c = Resources.Load<AudioClip>(path);
                    if (c != null) list.Add(c);
                }
            return list.ToArray();
        }

        void StopAll()
        {
            foreach (var layer in _layers)
                if (layer.Playing) StopLayer(layer);
        }

        public void Dispose()
        {
            if (_root != null) Object.Destroy(_root);
            _root = null;
            _layers.Clear();
            _zones.Clear();
            _hits.Clear();
            _tracker.Reset();
            _levelId = null;
            _sceneGain = 0f;
            _cutoff = 22000f;
            _roofAbove = false;
            _appliedSnapshotType = (AcousticZoneType)(-1);
        }
    }
}
