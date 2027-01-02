using System.Collections.Generic;
using Adapters;
using State;
using UnityEngine;

namespace View.Audio
{
    public sealed partial class GameAudioPresenter
    {
        const float BlastMaxDistance = 90f;
        const float FireLoopMaxDistance = 26f;
        const float FireLoopFadeIn = 0.5f;
        const float FireLoopFadeOut = 1.5f;

        sealed class FireLoopVoice
        {
            public AudioSource Source;
            public float Level;
            public bool Burning;
        }

        readonly Dictionary<EId, FireLoopVoice> _fireLoops = new();
        readonly List<EId> _deadFireLoops = new();

        void PlayGrenadeBurst(RaidEvent e, Vector3 listener)
        {
            float distance = HorizontalDistance(e.Position, listener);
            if (distance > BlastMaxDistance) return;

            ResolveShotOcclusion(e.Position + Vector3.up * 0.5f, listener, distance, out float volume, out float cutoff);
            bool blast = e.Grenade is GrenadeType.Frag or GrenadeType.Impact;
            PlaySpatial(_clips.GrenadeBurst(e.Grenade), e.Position, Volume(volume, Audio.Grenades),
                blast ? BlastMaxDistance : BlastMaxDistance * 0.6f, 0.95f, 1.05f, cutoff);
        }

        /// <summary>A thrown grenade knocks on the ground or a wall. Harder hits are louder.</summary>
        public void PlayGrenadeBounce(Vector3 point, float speed)
        {
            if (_root == null) return;
            float force = Mathf.InverseLerp(1f, 14f, speed);
            PlaySpatial(_clips.GrenadeBounce, point, Volume(Mathf.Lerp(0.15f, 0.75f, force), Audio.Grenades),
                28f, 0.92f, 1.08f);
        }

        // Each puddle owns one looping source for as long as it burns.
        void TickFireLoops(RaidState state, bool paused)
        {
            foreach (var loop in _fireLoops.Values) loop.Burning = false;

            if (_clips.FireLoop != null)
                foreach (var zone in state.FireZones)
                {
                    if (!_fireLoops.TryGetValue(zone.Id, out var loop))
                        _fireLoops[zone.Id] = loop = CreateFireLoop(zone.Position);
                    loop.Burning = true;
                    loop.Source.transform.position = ListenerPlanePosition(zone.Position);
                }

            _deadFireLoops.Clear();
            foreach (var pair in _fireLoops)
            {
                var loop = pair.Value;
                if (paused)
                {
                    if (loop.Source.isPlaying) loop.Source.Pause();
                    continue;
                }
                if (!loop.Source.isPlaying) loop.Source.UnPause();

                loop.Level = Mathf.MoveTowards(loop.Level, loop.Burning ? 1f : 0f,
                    Time.deltaTime / (loop.Burning ? FireLoopFadeIn : FireLoopFadeOut));
                loop.Source.volume = Volume(loop.Level, Audio.Grenades) * AudioPreferences.EffectsGain;
                if (!loop.Burning && loop.Level <= 0f) _deadFireLoops.Add(pair.Key);
            }
            foreach (var id in _deadFireLoops)
            {
                Object.Destroy(_fireLoops[id].Source.gameObject);
                _fireLoops.Remove(id);
            }
        }

        FireLoopVoice CreateFireLoop(Vector3 position)
        {
            var host = new GameObject("Fire loop");
            host.transform.SetParent(_root, false);
            host.transform.position = ListenerPlanePosition(position);
            var source = host.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.loop = true;
            source.clip = _clips.FireLoop;
            source.spatialBlend = 1f;
            source.rolloffMode = AudioRolloffMode.Linear;
            source.minDistance = 2f;
            source.maxDistance = FireLoopMaxDistance;
            source.dopplerLevel = 0f;
            source.volume = 0f;
            source.outputAudioMixerGroup = GameAudioMixer.FindGroup("SFX");
            source.time = Random.Range(0f, _clips.FireLoop.length * 0.8f);
            source.Play();
            return new FireLoopVoice { Source = source };
        }

        void StopFireLoops()
        {
            foreach (var loop in _fireLoops.Values)
                if (loop.Source != null) Object.Destroy(loop.Source.gameObject);
            _fireLoops.Clear();
        }
    }
}
