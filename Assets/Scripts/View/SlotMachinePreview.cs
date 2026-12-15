using Systems;
using UnityEngine;
using UnityEngine.Rendering;

namespace View
{
    // An isolated copy of the authored prop. Render only when the pose or button lighting changes.
    public sealed class SlotMachinePreview : System.IDisposable
    {
        const float FirstStop = 1.25f;
        const float StopInterval = .42f;
        const float LastStop = FirstStop + 2 * StopInterval;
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
        readonly Transform[] _reels = new Transform[3];
        readonly Quaternion[] _rest = new Quaternion[3];
        readonly float[] _start = new float[3], _travel = new float[3];
        float _elapsed;
        bool _disposed;
        readonly RenderTexture _raw;
        readonly Material _cutout;
        public RenderTexture Texture { get; }
        public bool Moving { get; private set; }

        public SlotMachinePreview(GameObject prefab)
        {
            _stage = new GameObject("Jackpot preview");
            _stage.transform.position = Vector3.up * 500;
            var model = Object.Instantiate(prefab, _stage.transform, false);
            model.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
            if (model.TryGetComponent<InteractableOutlineTarget>(out var outline))
                outline.enabled = false;
            foreach (var r in model.GetComponentsInChildren<Renderer>())
            {
                r.gameObject.layer = 5;
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.receiveShadows = false;
            }
            _button = model.transform.Find("SM_SlotButton");
            _lever = model.transform.Find("SM_R");
            if (_button)
            {
                _buttonRenderer = _button.GetComponent<Renderer>();
                if (_buttonRenderer)
                {
                    _buttonGlow = new MaterialPropertyBlock();
                    var buttonMaterial = Resources.Load<Material>(
                        "Environment/3D/Props/Household/SlotMachine_A/M_SlotMachine_Button_A");
                    if (buttonMaterial) _buttonRenderer.sharedMaterial = buttonMaterial;
                }
                _buttonRest = _button.localPosition;
                _buttonTravel = _button.localRotation * Vector3.down * .012f;
            }
            if (_lever) _leverRest = _lever.localRotation;
            _reels[0] = model.transform.Find("ER_Slot_Drum");
            _reels[1] = model.transform.Find("ER_Slot_Drum02");
            _reels[2] = model.transform.Find("ER_Slot_Drum03");
            for (int i = 0; i < 3; i++)
            {
                _rest[i] = _reels[i].localRotation;
                _start[i] = Angle(i + 1);
                Pose(i, _start[i]);
            }

            _raw = new RenderTexture(1152, 1152, 24, RenderTextureFormat.ARGB32);
            Texture = new RenderTexture(_raw.width, _raw.height, 0, RenderTextureFormat.ARGB32);
            _cutout = new Material(Resources.Load<Shader>("UI/SlotMachine/SlotCutout"));
            _camera = Child<Camera>("Reel camera", new Vector3(-.93f, 1.76f, 3.8f));
            _camera.transform.LookAt(_stage.transform.position + new Vector3(-.002f, 1.323f, .17f));
            _camera.orthographic = false;
            _camera.fieldOfView = 20.3f;
            _camera.farClipPlane = 5;
            _camera.cullingMask = 1 << 5;
            _camera.clearFlags = CameraClearFlags.SolidColor;
            _camera.backgroundColor = Color.magenta;
            _camera.allowHDR = false;
            _camera.targetTexture = _raw;
            var key = Child<Light>("Cabinet light", new Vector3(-.45f, 1.82f, 1.48f));
            key.type = LightType.Point;
            key.range = 4;
            key.intensity = 2.65f;
            key.color = new Color(1f, .88f, .74f);
            var rim = Child<Light>("Cabinet rim", new Vector3(-1.6f, 1.68f, -.32f));
            rim.type = LightType.Point;
            rim.range = 3;
            rim.intensity = .84f;
            rim.cullingMask = _camera.cullingMask;
            key.cullingMask = _camera.cullingMask;
            _camera.enabled = false;
            DrawCabinet();
        }

        void DrawCabinet()
        {
            var previous = RenderTexture.active;
            _camera.Render();
            Graphics.Blit(_raw, Texture, _cutout);
            RenderTexture.active = previous;
        }

        T Child<T>(string label, Vector3 position) where T : Component
        {
            var go = new GameObject(label);
            go.transform.SetParent(_stage.transform, false);
            go.transform.localPosition = position;
            return go.AddComponent<T>();
        }

        // Imported reel UVs span 0.003..0.997. Local -Z faces the player at U=0.2018.
        static float Angle(int stop) =>
            ((stop + .5f) / SlotMachineSystem.Stops - .2018f) * (360f / .994f);

        void Pose(int i, float angle) =>
            _reels[i].localRotation = _rest[i] * Quaternion.AngleAxis(angle, Vector3.right);

        public void Spin(SlotSpin spin)
        {
            for (int i = 0; i < 3; i++)
            {
                float end = Angle(i == 0 ? spin.Left : i == 1 ? spin.Middle : spin.Right);
                _travel[i] = Mathf.Repeat(end - _start[i], 360) + 360 * (3 + i);
            }
            _elapsed = 0;
            Moving = true;
        }

        void AnimateControls(float time)
        {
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
            _elapsed += dt;
            AnimateControls(_elapsed);
            for (int i = 0; i < 3; i++)
            {
                float t = Mathf.Clamp01(_elapsed / (FirstStop + i * StopInterval));
                float angle = _start[i] + _travel[i] * (1 - (1 - t) * (1 - t));
                Pose(i, angle);
                if (i != 2 || t < 1) continue;
                for (int j = 0; j < 3; j++)
                    _start[j] = Mathf.Repeat(_start[j] + _travel[j], 360);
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
