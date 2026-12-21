using UnityEngine;

namespace View
{
    public sealed class GameObjectActiveTweener : InteractableTweener
    {
        [Tooltip("Use a separate object or child so the tweener stays active.")]
        [SerializeField] GameObject _target;
        [Tooltip("Checked: enable on entry. Unchecked: disable on entry.")]
        [SerializeField] bool _activeOnForward = true;

        [Header("Timing")]
        [SerializeField, Min(0f)] float _duration = 0.2f;
        [Tooltip("Fraction of the duration at which the target changes state.")]
        [SerializeField, Range(0f, 1f)] float _switchAt = 0.5f;
        [SerializeField] bool _playOnEnable;
        [SerializeField] bool _useUnscaledTime;

        bool _forward;
        public bool IsPlaying { get; private set; }
        public float NormalizedTime { get; private set; }

        void OnEnable()
        {
            if (_playOnEnable) RestartForward();
            else Apply();
        }

        void Update()
        {
            if (!IsPlaying) return;
            float delta = _useUnscaledTime ? Time.unscaledDeltaTime : Time.deltaTime;
            float end = _forward ? 1f : 0f;
            NormalizedTime = _duration <= 0f ? end :
                Mathf.MoveTowards(NormalizedTime, end, delta / _duration);
            IsPlaying = NormalizedTime != end;
            Apply();
        }

        public void PlayForward() => SetActive(true);
        public void PlayReverse() => SetActive(false);

        public override void RestartForward()
        {
            NormalizedTime = 0f;
            PlayForward();
        }

        public void RestartReverse()
        {
            NormalizedTime = 1f;
            PlayReverse();
        }

        public override void SetActive(bool active)
        {
            _forward = active;
            float end = active ? 1f : 0f;
            if (_duration <= 0f) NormalizedTime = end;
            IsPlaying = NormalizedTime != end;
            Apply();
        }

        public override void Stop() => IsPlaying = false;

        public void SetNormalized(float normalized)
        {
            NormalizedTime = Mathf.Clamp01(normalized);
            Apply();
        }

        void Apply()
        {
            if (_target == null) return;
            bool forwardState = NormalizedTime > 0f && NormalizedTime >= _switchAt;
            bool active = forwardState == _activeOnForward;
            if (_target.activeSelf == active) return;
            if (!active && transform.IsChildOf(_target.transform)) return;
            _target.SetActive(active);
        }
    }
}
