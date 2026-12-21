using UnityEngine;
using UnityEngine.UIElements;
using View.Audio;

namespace View.UI
{
    internal sealed class MenuSounds
    {
        public const float DefaultVolume = .68f;
        readonly AudioSource _source;
        readonly AudioClip _select, _press;
        readonly float _volume;
        readonly IVisualElementScheduledItem _preview;
        Button _lastButton;
        float _quietUntil, _nextPreview;

        public MenuSounds(VisualElement root, AudioSource source, AudioClip select = null,
            AudioClip press = null, float volume = DefaultVolume)
        {
            _source = source;
            _source.playOnAwake = false;
            _source.spatialBlend = 0;
            _source.ignoreListenerPause = true;
            _select = select ? select : Resources.Load<AudioClip>("Audio/UI/MenuSelect");
            _press = press ? press : Resources.Load<AudioClip>("Audio/UI/MenuPress");
            _volume = volume;
            _preview = root.schedule.Execute(PlayPreview);
            _preview.Pause();
            foreach (var button in root.Query<Button>().ToList()) Bind(button);
        }

        public void Open()
        {
            _lastButton = null;
            _quietUntil = Time.unscaledTime + .15f;
            _source.volume = _volume * AudioPreferences.EffectsGain;
        }

        public void Bind(Button button)
        {
            button.RegisterCallback<PointerEnterEvent>(_ => Select(button));
            button.RegisterCallback<FocusEvent>(_ => Select(button));
            button.clicked += Press;
        }

        void Select(Button button)
        {
            if (!button.enabledInHierarchy || button == _lastButton) return;
            _lastButton = button;
            if (Time.unscaledTime >= _quietUntil && _select && _source.volume > 0)
                _source.PlayOneShot(_select, .55f);
        }

        void Press()
        {
            _preview.Pause();
            // A dialog may move focus in this same click.
            _quietUntil = Time.unscaledTime + .1f;
            if (_press && _source.volume > 0) _source.PlayOneShot(_press);
        }

        public void PreviewEffects()
        {
            _preview.Pause();
            _source.volume = _volume * AudioPreferences.EffectsGain;
            if (_source.volume <= 0)
            {
                _source.Stop();
                _nextPreview = 0;
                return;
            }

            // Throttle continuous drags, but always sample the final value.
            float wait = _nextPreview - Time.unscaledTime;
            if (wait > 0) _preview.ExecuteLater(Mathf.CeilToInt(wait * 1000));
            else PlayPreview();
        }

        void PlayPreview()
        {
            _nextPreview = Time.unscaledTime + .18f;
            if (_press && _source.volume > 0) _source.PlayOneShot(_press);
        }
    }
}
