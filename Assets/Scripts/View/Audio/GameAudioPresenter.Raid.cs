using Dev;
using State;
using Systems;
using UnityEngine;

namespace View.Audio
{
    public enum RaidCue { None, Enter, Interrupted, Warning, Critical, Extracted, Killed, Timeout }

    public struct RaidSignalTracker
    {
        public RaidState Owner { get; private set; }
        public bool Paused { get; private set; }
        RaidClockBand? _highest;
        bool _inZone;
        RaidCue _pending;

        // Only App confirms a result. Neither a full ring nor an empty clock is a result.
        public void QueueResult(RaidOutcome outcome, bool timedOut)
        {
            if (outcome == RaidOutcome.Extracted) _pending = RaidCue.Extracted;
            else if (outcome == RaidOutcome.KIA) _pending = timedOut ? RaidCue.Timeout : RaidCue.Killed;
        }

        public RaidCue Update(RaidState state, float warnAt, float criticalAt)
        {
            if (_pending != RaidCue.None)
            {
                var result = _pending;
                this = default;
                return result;
            }
            if (state != Owner)
            {
                this = default;
                Owner = state;
            }
            var player = state?.PlayerEntity;
            if (player == null || !state.IsRunning) return RaidCue.None;
            Paused = player.IsPaused;
            if (Paused || player.ExtractionProgress01 >= 1f) return RaidCue.None;

            RaidCue clock = RaidCue.None;
            if (RaidTimerSystem.HasClock(state))
            {
                float remaining = RaidTimerSystem.TimeRemaining(state);
                if (remaining <= 0f) return RaidCue.None;
                var band = RaidTimerSystem.Band(remaining, warnAt, criticalAt);
                if (!_highest.HasValue) _highest = band;
                else if (band > _highest.Value)
                {
                    _highest = band;
                    clock = band == RaidClockBand.Critical ? RaidCue.Critical : RaidCue.Warning;
                }
            }

            // Continuous progress can span overlapping extraction points. Consume a
            // simultaneous clock transition even when the zone cue takes precedence.
            bool active = player.ActiveExtractionPointId.IsValid && player.ExtractionProgress01 > 0f;
            if (active == _inZone) return clock;
            _inZone = active;
            return active ? RaidCue.Enter : RaidCue.Interrupted;
        }
    }

    public sealed partial class GameAudioPresenter
    {
        AudioSource _raidSignalSource;
        RaidSignalTracker _raidSignals;
        RaidCue _playingSignal;

        public void QueueRaidResult(RaidOutcome outcome, bool timedOut) =>
            _raidSignals.QueueResult(outcome, timedOut);

        void TickRaidSignals(RaidState state)
        {
            var source = _raidSignalSource;
            bool wasPaused = _raidSignals.Paused;
            if (state != _raidSignals.Owner)
            {
                source.Stop();
                _playingSignal = RaidCue.None;
            }
            bool timed = RaidTimerSystem.HasClock(state);
            var cue = _raidSignals.Update(state, timed ? DevCheats.RaidWarnAtSeconds : 0f,
                timed ? DevCheats.RaidCriticalAtSeconds : 0f);
            if (_raidSignals.Paused != wasPaused) SetPaused(source, _raidSignals.Paused);
            if (_raidSignals.Paused) return;
            if (cue != RaidCue.None)
            {
                source.Stop();
                _playingSignal = cue;
                source.clip = cue switch
                {
                    RaidCue.Enter => _clips.ExtractionEnter,
                    RaidCue.Interrupted => _clips.ExtractionInterrupted,
                    RaidCue.Warning => _clips.RaidWarning,
                    RaidCue.Critical => _clips.RaidCritical,
                    RaidCue.Extracted => _clips.RaidExtracted,
                    RaidCue.Killed => _clips.RaidKilled,
                    RaidCue.Timeout => _clips.RaidTimeout,
                    _ => null
                };
            }
            else if (!source.isPlaying) return;

            float gain = _playingSignal switch
            {
                RaidCue.Enter or RaidCue.Interrupted => Volume(.55f, Audio.Extraction),
                RaidCue.Warning or RaidCue.Critical => Volume(.5f, Audio.RaidTimer),
                _ => Volume(.68f, Audio.RaidResult)
            };
            source.volume = gain * AudioPreferences.EffectsGain;
            if (cue != RaidCue.None && source.clip != null) source.Play();
        }
    }
}
