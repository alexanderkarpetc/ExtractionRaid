using System.Collections.Generic;
using Session;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace View.Audio.Ambience
{
    /// <summary>
    /// Positional ambience loops on scene objects. Emitters are found once per scene load from
    /// AmbientEmitterConfig rules and AmbientEmitter markers; a small pool of 3D sources plays only the
    /// nearest ones in range, with fades and random start points so neighbouring copies never phase.
    /// Pure presentation: emits no events.
    /// </summary>
    public sealed class AmbientEmitterPresenter
    {
        sealed class Emitter
        {
            public Transform Transform;
            public AmbientEmitterConfig.Rule Rule;
            public AudioClip[] Clips;
            public float VolumeScale = 1f;
            public float MaxDistance;
        }

        sealed class VoiceSlot
        {
            public AudioSource Source;
            public int Emitter = -1;   // index into _emitters, -1 = free
            public float Fade;         // 0..1
            public bool Releasing;
            public float BaseVolume;
        }

        readonly AmbientEmitterConfig _config;
        readonly List<Emitter> _emitters = new();
        readonly List<AmbientEmitterSelector.Candidate> _candidates = new();
        readonly List<int> _selected = new();
        readonly List<(float, int)> _scratch = new();
        readonly HashSet<int> _playing = new();
        readonly List<VoiceSlot> _voices = new();
        readonly Dictionary<AmbientEmitterConfig.Rule, AudioClip[]> _clipCache = new();
        readonly List<Transform> _walk = new();
        readonly List<GameObject> _roots = new();

        GameObject _root;
        int _sceneSignature;
        float _nextSelectAt;
        float _nextRescanAt;

        public int EmitterCount => _emitters.Count;

        public AmbientEmitterPresenter(AmbientEmitterConfig config) => _config = config;

        public void LateTick(RaidSession session)
        {
            var player = session?.RaidState?.PlayerEntity;
            float dt = Time.unscaledDeltaTime;
            float now = Time.unscaledTime;

            if (player == null)
            {
                if (_root == null) return;
                ReleaseAll();
                TickFades(dt);
                return;
            }

            EnsureRoot();
            int signature = SceneSignature();
            if (signature != _sceneSignature || (_config.RescanSeconds > 0f && now >= _nextRescanAt))
            {
                _sceneSignature = signature;
                _nextRescanAt = now + _config.RescanSeconds;
                Rescan();
            }

            if (now >= _nextSelectAt)
            {
                _nextSelectAt = now + _config.SelectIntervalSeconds;
                Select(player.Position);
            }

            TickFades(dt);
        }

        void Select(Vector3 listener)
        {
            _candidates.Clear();
            for (int i = 0; i < _emitters.Count; i++)
            {
                var e = _emitters[i];
                bool active = e.Transform != null && e.Transform.gameObject.activeInHierarchy && e.Rule.Enabled;
                _candidates.Add(new AmbientEmitterSelector.Candidate(
                    active ? e.Transform.position : Vector3.zero, e.MaxDistance, active));
            }

            _playing.Clear();
            foreach (var v in _voices)
                if (v.Emitter >= 0 && !v.Releasing) _playing.Add(v.Emitter);

            AmbientEmitterSelector.Select(_candidates, listener, _config.MaxVoices,
                _config.KeepDistanceFactor, _playing, _selected, _scratch);

            foreach (var v in _voices)
                if (v.Emitter >= 0 && !v.Releasing && !_selected.Contains(v.Emitter))
                    v.Releasing = true;

            foreach (int index in _selected)
            {
                if (_playing.Contains(index)) continue;
                var voice = FreeVoice();
                if (voice == null) break;
                Start(voice, index);
            }

            // Keep sources on the listener plane like every other positional sound.
            float planeY = ListenerPlaneY();
            foreach (var v in _voices)
            {
                if (v.Emitter < 0) continue;
                var t = _emitters[v.Emitter].Transform;
                if (t == null) { v.Releasing = true; continue; }
                var p = t.position;
                if (!float.IsNaN(planeY)) p.y = planeY;
                v.Source.transform.position = p;
            }
        }

        void Start(VoiceSlot voice, int index)
        {
            var e = _emitters[index];
            var clip = e.Clips[Random.Range(0, e.Clips.Length)];
            var s = voice.Source;
            s.clip = clip;
            s.minDistance = e.Rule.MinDistance;
            s.maxDistance = e.MaxDistance;
            s.rolloffMode = _config.Rolloff;
            float lo = Mathf.Min(e.Rule.PitchMin, e.Rule.PitchMax), hi = Mathf.Max(e.Rule.PitchMin, e.Rule.PitchMax);
            s.pitch = Random.Range(lo, hi);
            s.volume = 0f;
            s.time = clip.length > 1f ? Random.Range(0f, clip.length - 0.5f) : 0f;
            s.Play();
            voice.Emitter = index;
            voice.Fade = 0f;
            voice.Releasing = false;
            voice.BaseVolume = e.Rule.Volume * e.VolumeScale;
        }

        VoiceSlot FreeVoice()
        {
            foreach (var v in _voices)
                if (v.Emitter < 0) return v;
            return null;
        }

        void TickFades(float dt)
        {
            float step = dt / Mathf.Max(0.01f, _config.FadeSeconds);
            float gain = _config.Master * AudioPreferences.AmbienceGain;
            foreach (var v in _voices)
            {
                if (v.Emitter < 0) continue;
                v.Fade = Mathf.MoveTowards(v.Fade, v.Releasing ? 0f : 1f, step);
                v.Source.volume = v.BaseVolume * gain * v.Fade;
                if (v.Releasing && v.Fade <= 0f)
                {
                    v.Source.Stop();
                    v.Source.clip = null;
                    v.Emitter = -1;
                    v.Releasing = false;
                }
            }
        }

        void ReleaseAll()
        {
            foreach (var v in _voices)
                if (v.Emitter >= 0) v.Releasing = true;
        }

        void Rescan()
        {
            // Voices point at emitter indices; stop them before the list changes.
            foreach (var v in _voices)
            {
                v.Source.Stop();
                v.Source.clip = null;
                v.Emitter = -1;
                v.Releasing = false;
                v.Fade = 0f;
            }
            _emitters.Clear();
            _nextSelectAt = 0f;
            if (_config.Rules == null) return;

            for (int s = 0; s < SceneManager.sceneCount; s++)
            {
                var scene = SceneManager.GetSceneAt(s);
                if (!scene.isLoaded) continue;
                _roots.Clear();
                scene.GetRootGameObjects(_roots);
                foreach (var root in _roots)
                {
                    _walk.Clear();
                    root.GetComponentsInChildren(true, _walk);
                    foreach (var t in _walk) TryAdd(t);
                }
            }
        }

        void TryAdd(Transform t)
        {
            if (t.TryGetComponent<AmbientEmitter>(out var marker))
            {
                var rule = _config.Find(marker.EmitterId);
                if (rule == null)
                {
                    Debug.LogWarning($"[AmbientEmitter] '{t.name}' names unknown emitter '{marker.EmitterId}'.", t);
                    return;
                }
                Add(t, rule, marker.VolumeScale, marker.MaxDistanceOverride);
                return;
            }

            string name = t.name;
            foreach (var rule in _config.Rules)
            {
                if (rule == null || !Matches(t, name, rule)) continue;
                if (!InsideEmitter(t, rule)) Add(t, rule, 1f, 0f);
                return;
            }
        }

        // Prefabs often repeat their own name on a child mesh; one object must sound once.
        // Parents are walked before children, so the parent is already in the list.
        bool InsideEmitter(Transform t, AmbientEmitterConfig.Rule rule)
        {
            foreach (var e in _emitters)
                if (e.Rule == rule && t.IsChildOf(e.Transform)) return true;
            return false;
        }

        static bool Matches(Transform t, string name, AmbientEmitterConfig.Rule rule)
        {
            bool hit = false;
            if (rule.NamePrefixes != null)
                foreach (var prefix in rule.NamePrefixes)
                    if (!string.IsNullOrEmpty(prefix) && name.StartsWith(prefix, System.StringComparison.Ordinal))
                    {
                        // "FX_Fire_01" must not match "FX_Fire_010"; allow " (1)" / "(Clone)" suffixes.
                        hit = name.Length == prefix.Length || !char.IsLetterOrDigit(name[prefix.Length]) && name[prefix.Length] != '_';
                        if (hit) break;
                    }
            if (!hit && rule.ComponentTypeNames != null)
                foreach (var typeName in rule.ComponentTypeNames)
                    if (!string.IsNullOrEmpty(typeName) && t.GetComponent(typeName) != null) { hit = true; break; }
            if (!hit) return false;
            if (rule.ExcludeNameContains != null)
                foreach (var bad in rule.ExcludeNameContains)
                    if (!string.IsNullOrEmpty(bad) && name.Contains(bad)) return false;
            return true;
        }

        void Add(Transform t, AmbientEmitterConfig.Rule rule, float volumeScale, float maxOverride)
        {
            var clips = ClipsFor(rule);
            if (clips.Length == 0) return;
            _emitters.Add(new Emitter
            {
                Transform = t, Rule = rule, Clips = clips, VolumeScale = volumeScale,
                MaxDistance = maxOverride > 0f ? maxOverride : rule.MaxDistance,
            });
        }

        AudioClip[] ClipsFor(AmbientEmitterConfig.Rule rule)
        {
            if (_clipCache.TryGetValue(rule, out var cached)) return cached;
            var list = new List<AudioClip>();
            if (rule.Clips != null)
                foreach (var c in rule.Clips)
                    if (c != null) list.Add(c);
            if (list.Count == 0 && rule.ClipPaths != null)
                foreach (var path in rule.ClipPaths)
                {
                    var c = Resources.Load<AudioClip>(path);
                    if (c != null) list.Add(c);
                }
            if (list.Count == 0) Debug.LogWarning($"[AmbientEmitter] Rule '{rule.Id}' has no clips.");
            var result = list.ToArray();
            _clipCache[rule] = result;
            return result;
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

        static float ListenerPlaneY()
        {
            var camera = Camera.main;
            return camera != null ? camera.transform.position.y : float.NaN;
        }

        void EnsureRoot()
        {
            if (_root != null) return;
            _root = new GameObject("[AmbientEmitters]");
            Object.DontDestroyOnLoad(_root);
            var group = GameAudioMixer.FindGroup(_config.MixerGroup);
            _voices.Clear();
            for (int i = 0; i < Mathf.Max(1, _config.MaxVoices); i++)
            {
                var go = new GameObject($"Emitter_{i:00}");
                go.transform.SetParent(_root.transform, false);
                var source = go.AddComponent<AudioSource>();
                source.playOnAwake = false;
                source.loop = true;
                source.spatialBlend = 1f;
                source.dopplerLevel = 0f;
                source.priority = 180;
                source.volume = 0f;
                source.outputAudioMixerGroup = group;
                _voices.Add(new VoiceSlot { Source = source });
            }
        }

        public void Dispose()
        {
            if (_root != null) Object.Destroy(_root);
            _root = null;
            _voices.Clear();
            _emitters.Clear();
            _candidates.Clear();
            _selected.Clear();
            _playing.Clear();
            _clipCache.Clear();
            _sceneSignature = 0;
            _nextSelectAt = 0f;
            _nextRescanAt = 0f;
        }
    }
}
