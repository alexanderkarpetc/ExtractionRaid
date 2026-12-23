using Dev;
using State;
using UnityEngine;
using UnityEngine.Audio;

namespace View.Audio
{
    // Presentation only. Sprint recovery is already latched by StaminaSystem.
    public struct PlayerConditionMix
    {
        bool _rolling;
        public bool RollStarted { get; private set; }
        public bool ExhaleStarted { get; private set; }
        public bool Paused { get; private set; }
        public float BreathGain { get; private set; }
        public float PulseGain { get; private set; }

        public void Update(PlayerEntityState player, HealthState health, float threshold, bool treating, float dt)
        {
            if (player == null || health?.IsAlive != true)
            {
                this = default;
                return;
            }
            RollStarted = ExhaleStarted = false;
            Paused = player.IsPaused;
            if (Paused) return;

            RollStarted = player.IsRolling && !_rolling;
            _rolling = player.IsRolling;
            ExhaleStarted = player.IsExhausted && BreathGain == 0f;
            float breath = player.IsExhausted ? (treating ? .42f : 1f) : 0f;
            BreathGain = ExhaleStarted ? breath : Mathf.MoveTowards(BreathGain, breath, dt * 3f);

            float target = 0f;
            if (health.MaxHp > 0f && threshold > 0f)
            {
                float ratio = health.CurrentHp / health.MaxHp;
                if (ratio <= threshold)
                {
                    target = Mathf.Lerp(1f, .8f, ratio / threshold);
                    if (player.IsExhausted) target *= .72f;
                    if (treating) target *= .42f;
                }
            }
            // Keep the beat running through small fluctuations around the HUD threshold.
            // Decay to silence before releasing the loop, even after a very short dip.
            if (target == 0f && PulseGain == 0f) return;
            // The first beat is at the head of the clip. Only a fresh loop needs this attack.
            if (PulseGain == 0f) PulseGain = .7f * target;
            float rate = target > PulseGain ? 7f : 5f;
            PulseGain = Mathf.Lerp(PulseGain, target, 1f - Mathf.Exp(-rate * dt));
            if (target == 0f && PulseGain < .005f) PulseGain = 0f;
        }
    }

    public sealed partial class GameAudioPresenter
    {
        RaidState _conditionOwner;
        PlayerConditionMix _conditions;
        AudioSource _rollSource, _breathSource, _pulseSource;

        void CreateConditionSources(GameObject root, AudioMixerGroup group)
        {
            AudioSource Create(GameObject owner)
            {
                var source = owner.AddComponent<AudioSource>();
                source.playOnAwake = false;
                source.outputAudioMixerGroup = group;
                source.reverbZoneMix = 0f;
                source.priority = CuePriority;
                return source;
            }

            var roll = new GameObject("Player roll");
            roll.transform.SetParent(root.transform, false);
            _rollSource = Create(roll);
            _rollSource.spatialBlend = 1f;
            _rollSource.rolloffMode = AudioRolloffMode.Linear;
            _rollSource.dopplerLevel = 0f;
            _rollSource.minDistance = 2f;
            _rollSource.maxDistance = 22f;
            _breathSource = Create(root);
            _pulseSource = Create(root);
            _pulseSource.clip = _clips.Heartbeat;
            _pulseSource.loop = true;
        }

        void TickConditions(RaidState state, PlayerEntityState player, HealthState health)
        {
            if (_conditionOwner != state)
            {
                ResetConditions();
                _conditionOwner = state;
            }
            var previous = _conditions;
            _conditions.Update(player, health, ViewCheats.Config.HudDamage.LowHpThresholdRatio,
                _medicine.Cue != MedicineCue.None, Time.unscaledDeltaTime);
            if (_conditions.Paused != previous.Paused)
            {
                SetPaused(_rollSource, _conditions.Paused);
                SetPaused(_breathSource, _conditions.Paused);
                SetPaused(_pulseSource, _conditions.Paused);
            }
            if (_conditions.Paused) return;

            float effects = AudioPreferences.EffectsGain * Audio.MasterSfx;
            if (_conditions.RollStarted || _rollSource.isPlaying)
                _rollSource.volume = .42f * Audio.Roll * effects;
            if (_conditions.RollStarted && _clips.Rolls.Length > 0)
            {
                _rollSource.transform.position = ListenerPlanePosition(player.Position);
                _rollSource.clip = PickClip(_clips.Rolls);
                _rollSource.Play();
            }

            if (_conditions.BreathGain > 0f)
            {
                bool introEnded = !previous.Paused && !_breathSource.loop && !_breathSource.isPlaying;
                bool startBreath = _conditions.ExhaleStarted || (introEnded && player.IsExhausted);
                if (startBreath)
                {
                    bool intro = _conditions.ExhaleStarted && _clips.Exhales.Length > 0;
                    _breathSource.clip = intro ? PickClip(_clips.Exhales) : _clips.Breathing;
                    _breathSource.loop = !intro;
                }
                float gain = _breathSource.loop ? .27f : .35f;
                _breathSource.volume = gain * _conditions.BreathGain * Audio.Breathing * effects;
                if (startBreath && _breathSource.clip != null) _breathSource.Play();
            }
            else if (previous.BreathGain > 0f) _breathSource.Stop();

            if (_conditions.PulseGain > 0f)
            {
                _pulseSource.volume = .36f * _conditions.PulseGain * Audio.Heartbeat * effects;
                if (previous.PulseGain == 0f && _pulseSource.clip != null) _pulseSource.Play();
            }
            else if (previous.PulseGain > 0f) _pulseSource.Stop();
        }

        static void SetPaused(AudioSource source, bool paused)
        {
            if (paused) source.Pause();
            else source.UnPause();
        }

        void ResetConditions()
        {
            if (_conditionOwner == null) return;
            _conditionOwner = null;
            _conditions = default;
            if (_rollSource != null) _rollSource.Stop();
            if (_breathSource != null) _breathSource.Stop();
            if (_pulseSource != null) _pulseSource.Stop();
        }
    }
}
