using UnityEngine;

namespace View.Audio.Ambience
{
    /// <summary>
    /// Occlusion gain applied on the audio thread, so it never fights the presenters that own the
    /// AudioSource volume (fades, slider). Ramps per buffer to avoid zipper noise.
    /// </summary>
    [RequireComponent(typeof(AudioSource))]
    public sealed class AudioOcclusionGain : MonoBehaviour
    {
        volatile float _target = 1f;
        float _current = 1f;

        public float Target
        {
            get => _target;
            set => _target = Mathf.Clamp01(value);
        }

        void OnAudioFilterRead(float[] data, int channels)
        {
            float target = _target;
            float start = _current;
            if (Mathf.Approximately(start, 1f) && Mathf.Approximately(target, 1f)) return;
            int frames = data.Length / Mathf.Max(1, channels);
            float step = frames > 0 ? (target - start) / frames : 0f;
            float g = start;
            for (int f = 0, i = 0; f < frames; f++)
            {
                g += step;
                for (int c = 0; c < channels; c++, i++) data[i] *= g;
            }
            _current = target;
        }
    }
}
