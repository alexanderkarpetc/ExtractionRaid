using Dev;
using Systems;
using UnityEngine;
using UnityEngine.UIElements;

namespace View
{
    // An isolated copy of the authored prop. Render only when the pose or button lighting changes.
    public sealed class SlotMachinePreview : System.IDisposable
    {
        internal const float FramePadding = 1.25f;
        const float FirstStop = 1.25f;
        const float StopInterval = .42f;
        const float LastStop = FirstStop + 2 * StopInterval;
        const float SettleTime = .22f;
        readonly Transform _cabinet;
        readonly Quaternion _cabinetRest;
        const float LeverPull = .18f;
        const float LeverRelease = .25f;
        readonly Transform _button, _lever;
        readonly Renderer _buttonRenderer;
        readonly MaterialPropertyBlock _buttonGlow;
        float _glow;
        readonly Vector3 _buttonRest, _buttonTravel;
        readonly Quaternion _leverRest;
        readonly GameObject _stage;
        readonly Camera _camera;
        readonly AudioSource _mechanism, _roll;
        readonly AudioClip _pull = Resources.Load<AudioClip>("Audio/UI/SlotPull");
        readonly AudioClip _stop = Resources.Load<AudioClip>("Audio/UI/SlotStop");
        readonly AudioClip _refund = Resources.Load<AudioClip>("Audio/UI/SlotReturn");
        readonly AudioClip _win = Resources.Load<AudioClip>("Audio/UI/SlotWin");
        readonly AudioClip _jackpot = Resources.Load<AudioClip>("Audio/UI/SlotJackpot");
        readonly Transform[] _reels = new Transform[3];
        readonly Quaternion[] _rest = new Quaternion[3];
        readonly float[] _start = new float[3], _travel = new float[3];
        float _elapsed;
        bool _disposed;
        readonly RenderTexture _raw;
        readonly Material _cutout;
        public RenderTexture Texture { get; }
        public bool Moving { get; private set; }

        public SlotMachinePreview(GameObject prefab, VisualElement payouts, VisualElement stage)
        {
            _stage = Object.Instantiate(prefab, Vector3.up * 500, Quaternion.identity);
            if (_stage.TryGetComponent<SlotPayoutLayout>(out var layout))
                layout.Bind(payouts, stage, prefab);
            else
                SlotPayoutLayout.ApplyMachine(stage, new Vector3(35f, 0f, 1f));
            _mechanism = CreateAudioSource();
            _roll = CreateAudioSource();
            _roll.loop = true;
            _roll.clip = Resources.Load<AudioClip>("Audio/UI/SlotRoll");
            foreach (var clip in new[] { _pull, _stop, _refund, _win, _jackpot, _roll.clip })
                if (clip != null) clip.LoadAudioData();
            _camera = _stage.GetComponentInChildren<Camera>(true);
            var model = _stage.transform.Find("ER_SlotMachine_A");
            _cabinet = model;
            _cabinetRest = model.localRotation;
            _button = model.Find("SM_SlotButton");
            _lever = model.Find("SM_R");
            if (_button)
            {
                _buttonRenderer = _button.GetComponent<Renderer>();
                if (_buttonRenderer) _buttonGlow = new MaterialPropertyBlock();
                _buttonRest = _button.localPosition;
                _buttonTravel = _button.localRotation * Vector3.down * .012f;
            }
            if (_lever) _leverRest = _lever.localRotation;
            _reels[0] = model.Find("ER_Slot_Drum");
            _reels[1] = model.Find("ER_Slot_Drum02");
            _reels[2] = model.Find("ER_Slot_Drum03");
            for (int i = 0; i < 3; i++)
            {
                _rest[i] = _reels[i].localRotation;
                _start[i] = Angle(i + 1);
                Pose(i, _start[i]);
            }

            _raw = new RenderTexture(1440, 1440, 24, RenderTextureFormat.ARGB32);
            Texture = new RenderTexture(_raw.width, _raw.height, 0, RenderTextureFormat.ARGB32);
            _cutout = new Material(Resources.Load<Shader>("UI/SlotMachine/SlotCutout"));
            _camera.enabled = false;
            _camera.targetTexture = _raw;
            _camera.aspect = 1;
            // Widen the frustum and compensate in UI to keep the same apparent size.
            if (_camera.orthographic)
                _camera.orthographicSize *= FramePadding;
            else
                _camera.fieldOfView = 2f * Mathf.Rad2Deg * Mathf.Atan(
                    Mathf.Tan(_camera.fieldOfView * .5f * Mathf.Deg2Rad) * FramePadding);
            DrawCabinet();
        }

        void DrawCabinet()
        {
            var previous = RenderTexture.active;
            _camera.Render();
            Graphics.Blit(_raw, Texture, _cutout);
            RenderTexture.active = previous;
        }

        // Project the circular cap in its resting pose into the square UI image.
        public Rect ButtonRect()
        {
            if (!_buttonRenderer)
                return new Rect(.5f + (.39f - .5f) / FramePadding,
                    .5f + (.765f - .5f) / FramePadding, .10f / FramePadding, .08f / FramePadding);
            var bounds = _buttonRenderer.localBounds;
            var center = bounds.center + Vector3.up * (bounds.extents.y * .5f);
            var min = Vector2.positiveInfinity;
            var max = Vector2.negativeInfinity;
            for (int i = 0; i < 16; i++)
            {
                float angle = i * Mathf.PI / 8;
                var point = center + new Vector3(Mathf.Cos(angle) * bounds.extents.x, 0,
                    Mathf.Sin(angle) * bounds.extents.z);
                var viewport = _camera.WorldToViewportPoint(_button.TransformPoint(point));
                var ui = new Vector2(viewport.x, 1 - viewport.y);
                min = Vector2.Min(min, ui);
                max = Vector2.Max(max, ui);
            }
            return Rect.MinMaxRect(min.x, min.y, max.x, max.y);
        }

        // Imported reel UVs span 0.003..0.997. Local -Z faces the player at U=0.2018.
        static float Angle(int stop) =>
            ((stop + .5f) / SlotMachineSystem.Stops - .2018f) * (360f / .994f);

        void Pose(int i, float angle) =>
            _reels[i].localRotation = _rest[i] * Quaternion.AngleAxis(angle, Vector3.right);

        AudioSource CreateAudioSource()
        {
            var source = _stage.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 0;
            return source;
        }

        void Play(AudioClip clip, float gain)
        {
            if (clip) _mechanism.PlayOneShot(clip, gain * ViewCheats.Config.Audio.MasterSfx * Audio.AudioPreferences.EffectsGain);
        }

        public void PlayRefund() => Play(_refund, .28f);
        public void PlayWin() => Play(_win, .24f);
        public void PlayJackpot() => Play(_jackpot, .28f);

        public void Spin(SlotSpin spin)
        {
            for (int i = 0; i < 3; i++)
            {
                float end = Angle(i == 0 ? spin.Left : i == 1 ? spin.Middle : spin.Right);
                _travel[i] = Mathf.Repeat(end - _start[i], 360) + 360 * (3 + i);
            }
            _elapsed = 0;
            Moving = true;
            Play(_pull, .52f);
            _roll.volume = 0;
            if (_roll.clip) _roll.Play();
        }

        static float Rebound(float elapsed, float duration)
        {
            float t = Mathf.Clamp01(elapsed / duration);
            return Mathf.Sin(t * 3 * Mathf.PI) * (1 - t) * (1 - t);
        }

        void AnimateControls(float time)
        {
            float kick = Rebound(time - LeverPull * .6f, .34f);
            _cabinet.localRotation = _cabinetRest * Quaternion.Euler(1.1f * kick, 0, -.65f * kick);
            if (_button)
            {
                float press = Mathf.SmoothStep(0, 1, time / .07f)
                            - Mathf.SmoothStep(0, 1, (time - .11f) / .16f);
                _button.localPosition = _buttonRest + _buttonTravel * press;
            }
            if (_lever)
            {
                // Snap down, hold briefly, then ease back as the last reel stops.
                float angle = time < LeverPull
                    ? Mathf.SmoothStep(0, 60, time / LeverPull)
                    : Mathf.SmoothStep(60, 0, (time - LeverRelease) / (LastStop - LeverRelease));
                _lever.localRotation = _leverRest * Quaternion.AngleAxis(angle, Vector3.right);
            }
        }

        public void Tick(float dt, bool highlightButton = false)
        {
            float target = highlightButton && !Moving ? 1f : 0f;
            bool fading = _buttonRenderer && _glow != target;
            if (fading)
            {
                _glow = Mathf.MoveTowards(_glow, target, dt / .12f);
                _buttonGlow.SetFloat("_Emission", .65f * _glow);
                _buttonRenderer.SetPropertyBlock(_glow > 0 ? _buttonGlow : null);
            }
            if (!Moving)
            {
                if (fading) DrawCabinet();
                return;
            }
            float previous = _elapsed;
            _elapsed += dt;
            float speed = Mathf.Clamp01(1 - _elapsed / LastStop);
            _roll.pitch = .64f + .56f * speed;
            _roll.volume = .24f * ViewCheats.Config.Audio.MasterSfx * Audio.AudioPreferences.EffectsGain
                         * Mathf.Clamp01(_elapsed / .16f) * Mathf.Sqrt(speed);
            AnimateControls(_elapsed);
            for (int i = 0; i < 3; i++)
            {
                float stopTime = FirstStop + i * StopInterval;
                if (previous < stopTime && _elapsed >= stopTime) Play(_stop, .44f);
                float t = Mathf.Clamp01(_elapsed / stopTime);
                float angle = _start[i] + _travel[i] * (1 - (1 - t) * (1 - t));
                Pose(i, angle + 7f * Rebound(_elapsed - stopTime, SettleTime));
            }
            if (_elapsed >= LastStop + SettleTime)
            {
                for (int j = 0; j < 3; j++)
                    _start[j] = Mathf.Repeat(_start[j] + _travel[j], 360);
                _roll.Stop();
                Moving = false;
            }
            DrawCabinet();
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            if (_camera) _camera.targetTexture = null;
            if (_stage)
            {
                _stage.SetActive(false);
                Object.Destroy(_stage);
            }
            if (_raw) Object.Destroy(_raw);
            if (_cutout) Object.Destroy(_cutout);
            if (Texture) Object.Destroy(Texture);
        }
    }
}
