using System.Collections.Generic;
using Constants;
using Session;
using UnityEngine;

namespace View.Audio.Ambience
{
    /// <summary>
    /// Stage 7 acoustics. Occlusion: every <see cref="AcousticsConfig.UpdateIntervalSeconds"/> one ray from each
    /// playing 3D source under the configured roots to the player; obstacle hits set a smoothed low-pass and an
    /// audio-thread gain. Reverb: one AudioReverbZone that follows the listener and crossfades to the preset
    /// of the current acoustic type. Gunshots and voices keep their own occlusion in GameAudioPresenter.
    /// </summary>
    public sealed class AcousticsPresenter
    {
        sealed class Tracked
        {
            public AudioSource Source;
            public AudioLowPassFilter LowPass;
            public AudioOcclusionGain Gain;
            public float TargetGain = 1f, TargetCutoff = AudioOcclusionMath.OpenCutoffHz;
            public float Cutoff = AudioOcclusionMath.OpenCutoffHz;
            public bool WasActive;
        }

        const float RootRefreshSeconds = 2f;
        const string GameAudioRootName = "[GameAudio]";
        const string MusicGroupName = "Music";

        readonly AcousticsConfig _config;
        readonly System.Func<AcousticZoneType> _currentType;
        readonly List<Tracked> _tracked = new();
        readonly HashSet<AudioSource> _known = new();
        readonly List<AudioSource> _scratchSources = new();
        readonly RaycastHit[] _hits = new RaycastHit[8];
        readonly int[] _hitTypes = new int[8];

        int _obstacleMask = -1;
        int[] _typeLayerMasks;
        float _nextRootRefreshAt, _nextOcclusionAt;

        GameObject _reverbRoot;
        AudioReverbZone _zone;
        Transform _listener;
        AcousticZoneType _reverbType = (AcousticZoneType)(-1);
        float _wet;               // 0..1 crossfade of the current preset
        bool _swapPending;
        AcousticZoneType _pendingType;
        int _presetRoom = -10000;

        public AcousticsPresenter(AcousticsConfig config, System.Func<AcousticZoneType> currentType)
        {
            _config = config;
            _currentType = currentType;
        }

        public void LateTick(RaidSession session)
        {
            var player = session?.RaidState?.PlayerEntity;
            if (player == null) return;
            float now = Time.unscaledTime, dt = Time.unscaledDeltaTime;

            if (now >= _nextRootRefreshAt) RefreshRoots(now);
            if (_config.OcclusionEnabled) TickOcclusion(player.Position, now, dt);
            else ClearOcclusion();
            TickReverb(dt);
        }

        // ---------- occlusion ----------

        void RefreshRoots(float now)
        {
            _nextRootRefreshAt = now + RootRefreshSeconds;
            _tracked.RemoveAll(t => t.Source == null);
            _known.RemoveWhere(s => s == null);
            foreach (var rootName in _config.SourceRoots ?? System.Array.Empty<string>())
            {
                if (string.IsNullOrEmpty(rootName)) continue;
                var root = GameObject.Find(rootName);
                if (root == null) continue;
                _scratchSources.Clear();
                root.GetComponentsInChildren(true, _scratchSources);
                foreach (var source in _scratchSources)
                    if (_known.Add(source)) _tracked.Add(Track(source));
            }

            if (_listener == null)
            {
                var listener = Object.FindAnyObjectByType<AudioListener>();
                if (listener != null) _listener = listener.transform;
            }
            ExcludeFromReverb();
        }

        static Tracked Track(AudioSource source)
        {
            var go = source.gameObject;
            if (!go.TryGetComponent<AudioLowPassFilter>(out var lowPass)) lowPass = go.AddComponent<AudioLowPassFilter>();
            lowPass.cutoffFrequency = AudioOcclusionMath.OpenCutoffHz;
            if (!go.TryGetComponent<AudioOcclusionGain>(out var gain)) gain = go.AddComponent<AudioOcclusionGain>();
            return new Tracked { Source = source, LowPass = lowPass, Gain = gain };
        }

        void TickOcclusion(Vector3 playerPosition, float now, float dt)
        {
            bool probe = now >= _nextOcclusionAt;
            if (probe)
            {
                _nextOcclusionAt = now + _config.UpdateIntervalSeconds;
                EnsureMasks();
            }

            var listenerPoint = playerPosition + Vector3.up * _config.RayHeight;
            foreach (var t in _tracked)
            {
                if (t.Source == null) continue;
                bool active = t.Source.isPlaying && t.Source.spatialBlend > 0.5f;
                if (!active)
                {
                    // Reset silently while idle so the next sound starts open, then re-probes.
                    t.TargetGain = 1f; t.TargetCutoff = AudioOcclusionMath.OpenCutoffHz;
                    t.Cutoff = AudioOcclusionMath.OpenCutoffHz;
                    t.LowPass.cutoffFrequency = t.Cutoff;
                    t.Gain.Target = 1f;
                    t.WasActive = false;
                    continue;
                }

                if (!t.WasActive)
                {
                    // A sound just started: judge it at once and start at that value, no audible sweep.
                    EnsureMasks();
                    Probe(t, listenerPoint, playerPosition.y);
                    t.Cutoff = t.TargetCutoff;
                    t.LowPass.cutoffFrequency = t.Cutoff;
                    t.Gain.Target = t.TargetGain;
                    t.WasActive = true;
                    continue;
                }

                if (probe) Probe(t, listenerPoint, playerPosition.y);
                t.Cutoff = AudioOcclusionMath.ApproachCutoff(t.Cutoff, t.TargetCutoff, _config.SmoothSeconds, dt);
                t.LowPass.cutoffFrequency = t.Cutoff;
                t.Gain.Target = AudioOcclusionMath.Approach(t.Gain.Target, t.TargetGain, _config.SmoothSeconds, dt);
            }
        }

        void Probe(Tracked t, Vector3 listenerPoint, float groundY)
        {
            // Sources sit on the listener plane (camera height); occlusion is judged at the player's height.
            var p = t.Source.transform.position;
            var from = new Vector3(p.x, groundY + _config.RayHeight, p.z);
            var dir = listenerPoint - from;
            float distance = dir.magnitude;
            if (distance < 0.5f || _obstacleMask == 0)
            {
                t.TargetGain = 1f; t.TargetCutoff = AudioOcclusionMath.OpenCutoffHz;
                return;
            }

            int count = Physics.RaycastNonAlloc(from, dir / distance, _hits, distance - 0.3f, _obstacleMask,
                QueryTriggerInteraction.Ignore);
            int typed = 0;
            for (int i = 0; i < count && typed < _hitTypes.Length; i++)
            {
                var col = _hits[i].collider;
                if (col == null) continue;
                _hitTypes[typed++] = AudioOcclusionMath.Classify(_config.Obstacles, col.name, col.gameObject.layer, _typeLayerMasks);
            }
            AudioOcclusionMath.Combine(_config.Obstacles, _hitTypes, typed, _config.MaxObstacles,
                _config.MinGain, _config.MinCutoffHz, out t.TargetGain, out t.TargetCutoff);
        }

        void EnsureMasks()
        {
            if (_obstacleMask >= 0) return;
            _obstacleMask = _config.ObstacleLayers is { Length: > 0 }
                ? LayerMask.GetMask(_config.ObstacleLayers)
                : DefaultObstacleMask();
            var types = _config.Obstacles ?? System.Array.Empty<AcousticsConfig.ObstacleType>();
            _typeLayerMasks = new int[types.Length];
            for (int i = 0; i < types.Length; i++)
                _typeLayerMasks[i] = types[i]?.LayerNames is { Length: > 0 } names ? LayerMask.GetMask(names) : 0;
        }

        // Same walls that already occlude gunshots in GameAudioPresenter.
        static int DefaultObstacleMask() => BotConstants.VisionBlockingMask;

        void ClearOcclusion()
        {
            foreach (var t in _tracked)
            {
                if (t.Source == null) continue;
                t.Cutoff = t.TargetCutoff = AudioOcclusionMath.OpenCutoffHz;
                t.TargetGain = 1f;
                t.LowPass.cutoffFrequency = t.Cutoff;
                t.Gain.Target = 1f;
            }
        }

        // ---------- reverb ----------

        void TickReverb(float dt)
        {
            if (!_config.ReverbEnabled)
            {
                if (_zone != null) _zone.enabled = false;
                return;
            }
            EnsureReverbZone();
            if (_listener != null) _reverbRoot.transform.position = _listener.position;

            var type = _currentType != null ? _currentType() : AcousticZoneType.Outdoor;
            if (type != _reverbType && !(_swapPending && _pendingType == type))
            {
                _swapPending = true;
                _pendingType = type;
            }

            float half = Mathf.Max(0.01f, _config.ReverbCrossfadeSeconds * 0.5f);
            if (_swapPending)
            {
                _wet = Mathf.MoveTowards(_wet, 0f, dt / half);
                if (_wet <= 0f)
                {
                    _swapPending = false;
                    _reverbType = _pendingType;
                    ApplyPreset(_config.ReverbFor(_reverbType));
                }
            }
            else
            {
                var settings = _config.ReverbFor(_reverbType);
                float target = settings != null && settings.Enabled ? 1f : 0f;
                _wet = Mathf.MoveTowards(_wet, target, dt / half);
            }

            _zone.enabled = _wet > 0.001f;
            if (_zone.enabled)
                _zone.room = Mathf.RoundToInt(Mathf.Lerp(-10000f, _presetRoom, Mathf.Sqrt(_wet)));
        }

        void ApplyPreset(AcousticsConfig.ReverbSettings settings)
        {
            if (settings == null || !settings.Enabled || settings.Preset == AudioReverbPreset.Off)
            {
                _presetRoom = -10000;
                return;
            }
            _zone.reverbPreset = settings.Preset;
            _presetRoom = Mathf.Clamp(_zone.room + settings.RoomOffsetMb, -10000, 0);
            _zone.reverbPreset = AudioReverbPreset.User; // keep the preset's values, let room be driven
        }

        void EnsureReverbZone()
        {
            if (_reverbRoot != null) return;
            _reverbRoot = new GameObject("[AcousticReverb]");
            Object.DontDestroyOnLoad(_reverbRoot);
            _zone = _reverbRoot.AddComponent<AudioReverbZone>();
            _zone.minDistance = 500f;   // the listener is always fully inside
            _zone.maxDistance = 600f;
            _zone.reverbPreset = AudioReverbPreset.Off;
            _zone.enabled = false;
        }

        void ExcludeFromReverb()
        {
            foreach (var rootName in _config.ReverbExcludedRoots ?? System.Array.Empty<string>())
            {
                if (string.IsNullOrEmpty(rootName)) continue;
                var root = GameObject.Find(rootName);
                if (root == null) continue;
                _scratchSources.Clear();
                root.GetComponentsInChildren(true, _scratchSources);
                foreach (var s in _scratchSources) s.bypassReverbZones = true;
            }

            // Music shares the [GameAudio] object with world sounds, so it is told apart by mixer group.
            var gameAudio = GameObject.Find(GameAudioRootName);
            if (gameAudio == null) return;
            _scratchSources.Clear();
            gameAudio.GetComponentsInChildren(true, _scratchSources);
            foreach (var s in _scratchSources)
                if (s.outputAudioMixerGroup != null && s.outputAudioMixerGroup.name == MusicGroupName)
                    s.bypassReverbZones = true;
        }

        public void Dispose()
        {
            foreach (var t in _tracked)
            {
                if (t.Source == null) continue;
                t.LowPass.cutoffFrequency = AudioOcclusionMath.OpenCutoffHz;
                t.Gain.Target = 1f;
            }
            _tracked.Clear();
            _known.Clear();
            if (_reverbRoot != null) Object.Destroy(_reverbRoot);
            _reverbRoot = null;
            _zone = null;
            _listener = null;
            _reverbType = (AcousticZoneType)(-1);
            _wet = 0f;
            _swapPending = false;
            _obstacleMask = -1;
        }
    }
}
