using Adapters;
using State;
using UnityEngine;
using UnityEngine.UIElements;

namespace View.UI
{
    /// <summary>
    /// 3D picture of a weapon for UI windows. Dragging turns it. The model stands on its own stage far
    /// from the map and is drawn only when it, the angle or the size of the element changes.
    /// </summary>
    public sealed class WeaponPreviewElement : VisualElement
    {
        const float DefaultYaw = 115f;       // muzzle to the right and slightly towards the viewer
        const float Pitch = 18f;
        const float DegreesPerPixel = 0.5f;
        const float Padding = 1.08f;
        const int   MaxTextureWidth = 1600;

        static int s_stages;
        bool _iconStage;

        GameObject _stage;
        Transform _turntable;
        Camera _camera;
        RenderTexture _raw;                  // what the camera draws, on magenta
        RenderTexture _texture;              // the same picture with a transparent background
        Material _cutout;

        GameObject _model, _shownBase, _shownBarrel;
        bool _shownPlasma;
        Vector3 _extents;
        float _yaw = DefaultYaw;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => s_stages = 0;

        public WeaponPreviewElement()
        {
            RegisterCallback<GeometryChangedEvent>(_ => Draw());
            RegisterCallback<DetachFromPanelEvent>(_ => Release());
            RegisterCallback<PointerDownEvent>(evt =>
            {
                if (evt.button == 0 && _model != null) this.CapturePointer(evt.pointerId);
            });
            RegisterCallback<PointerMoveEvent>(evt =>
            {
                if (!this.HasPointerCapture(evt.pointerId)) return;
                _yaw -= evt.deltaPosition.x * DegreesPerPixel;
                Draw();
            });
            RegisterCallback<PointerUpEvent>(evt => this.ReleasePointer(evt.pointerId));
        }

        /// <summary>Shows the weapon, or the part of it that is already chosen. Empty when both are null.</summary>
        public void Show(PayloadCoreDefinition payload, DeliveryCoreDefinition delivery,
            AttachmentInstance[] mods = null, ICoreDefinitionRegistry registry = null)
        {
            Prepare(payload, delivery, mods, registry);
            Draw();
        }

        void Prepare(PayloadCoreDefinition payload, DeliveryCoreDefinition delivery,
            AttachmentInstance[] mods, ICoreDefinitionRegistry registry)
        {
            GameObject basePrefab = null;
            GameObject barrelPrefab = delivery != null ? delivery.BarrelPrefab : null;
            if (payload != null) payload.ResolveModels(delivery, out basePrefab, out barrelPrefab);

            if (basePrefab == null && barrelPrefab == null)
            {
                Release();
                return;
            }

            if (_stage == null) CreateStage();
            bool plasma = payload is PlasmaPayloadDefinition;
            if (_model == null || basePrefab != _shownBase || barrelPrefab != _shownBarrel || plasma != _shownPlasma)
            {
                _shownPlasma = plasma;
                BuildModel(basePrefab, barrelPrefab);
            }

            if (_model.TryGetComponent<WeaponView>(out var view)) view.SetAttachments(mods, registry);
            LayerUtils.SetLayerRecursively(_model, LayerUtils.UI);
            Center();
        }

        /// <summary>Removes the model, its stage and the texture. Call when the window closes.</summary>
        public void Release()
        {
            style.backgroundImage = StyleKeyword.None;
            if (_camera != null) _camera.targetTexture = null;
            if (_stage != null)
            {
                _stage.SetActive(false);
                Object.Destroy(_stage);
            }
            if (_raw != null) Object.Destroy(_raw);
            if (_texture != null) Object.Destroy(_texture);
            if (_cutout != null) Object.Destroy(_cutout);
            _stage = _model = _shownBase = _shownBarrel = null;
            _turntable = null;
            _camera = null;
            _raw = _texture = null;
            _cutout = null;
            _yaw = DefaultYaw;
        }

        void CreateStage()
        {
            // Two windows can be open at once, so every stage gets its own place.
            _stage = new GameObject("Weapon Preview");
            _stage.transform.position = new Vector3(_iconStage ? -20f : 20f * (s_stages++ % 8), 600f, 0f);
            _turntable = new GameObject("Turntable").transform;
            _turntable.SetParent(_stage.transform, false);

            _camera = new GameObject("Camera").AddComponent<Camera>();
            _camera.enabled = false;             // rendered by hand in Draw
            _camera.transform.SetParent(_stage.transform, false);
            _camera.transform.localRotation = Quaternion.Euler(Pitch, 0f, 0f);
            _camera.transform.localPosition = _camera.transform.localRotation * Vector3.back * 2f;
            _camera.orthographic = true;
            _camera.nearClipPlane = 0.1f;
            _camera.farClipPlane = 4f;
            _camera.clearFlags = CameraClearFlags.SolidColor;
            _camera.backgroundColor = Color.magenta; // SlotCutout turns it transparent
            _camera.cullingMask = 1 << LayerUtils.UI;
            _camera.useOcclusionCulling = false;

            _cutout = new Material(Resources.Load<Shader>("UI/SlotMachine/SlotCutout"));

            AddLight(new Vector3(-0.8f, 1.2f, -1.3f), new Color(1f, 0.92f, 0.82f), 4f);
            AddLight(new Vector3(1.2f, 0.4f, -0.9f), new Color(0.78f, 0.88f, 1f), 1.6f);
        }

        void AddLight(Vector3 position, Color color, float intensity)
        {
            var light = new GameObject("Light").AddComponent<Light>();
            light.transform.SetParent(_stage.transform, false);
            light.transform.localPosition = position;
            light.type = LightType.Point;
            light.range = 5f;
            light.color = color;
            light.intensity = intensity;
            light.shadows = LightShadows.None;
            light.cullingMask = 1 << LayerUtils.UI;
        }

        void BuildModel(GameObject basePrefab, GameObject barrelPrefab)
        {
            if (_model != null)
            {
                _model.SetActive(false);         // Destroy waits for the end of the frame
                Object.Destroy(_model);
            }

            _shownBase = basePrefab;
            _shownBarrel = barrelPrefab;
            _model = Object.Instantiate(basePrefab != null ? basePrefab : barrelPrefab, _turntable);
            if (basePrefab != null && _model.TryGetComponent<WeaponView>(out var view))
            {
                if (_shownPlasma) view.TintPlasmaReceiver();
                view.AttachDelivery(barrelPrefab);
            }
        }

        void Center()
        {
            _turntable.localRotation = Quaternion.identity;
            _model.transform.localPosition = Vector3.zero;
            _model.transform.localRotation = Quaternion.identity;

            var renderers = _model.GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0) return;
            var bounds = renderers[0].bounds;
            foreach (var renderer in renderers) bounds.Encapsulate(renderer.bounds);

            _extents = bounds.extents;
            _model.transform.position -= bounds.center - _turntable.position;
        }

        // Share the exact model assembly and lights with the interactive builder.
        internal static Color32[] RenderIcon(PayloadCoreDefinition payload, DeliveryCoreDefinition delivery,
            AttachmentInstance[] mods, ICoreDefinitionRegistry registry)
        {
            const int resolution = 512;
            var preview = new WeaponPreviewElement { _iconStage = true };
            var previous = RenderTexture.active;
            Texture2D image = null;
            try
            {
                preview.Prepare(payload, delivery, mods, registry);
                if (!preview._model || preview._extents == Vector3.zero) return null;
                preview._yaw = -108f;
                preview._camera.transform.localRotation *= Quaternion.Euler(0, 0, -36);
                preview.Render(resolution, resolution);
                RenderTexture.active = preview._texture;
                image = new Texture2D(resolution, resolution, TextureFormat.RGBA32, false);
                image.ReadPixels(new Rect(0, 0, resolution, resolution), 0, 0, false);
                return image.GetPixels32();
            }
            finally
            {
                RenderTexture.active = previous;
                if (image) Object.Destroy(image);
                preview.Release();
            }
        }

        void Draw()
        {
            var rect = contentRect;
            if (_model == null || !(rect.width > 1f) || !(rect.height > 1f)) return;

            // Drawn at up to twice the layout size, which also smooths the edges.
            int width = Mathf.Min(MaxTextureWidth, Mathf.RoundToInt(rect.width * 2f));
            int height = Mathf.Max(1, Mathf.RoundToInt(width * rect.height / rect.width));
            Render(width, height);
            MarkDirtyRepaint();
        }

        void Render(int width, int height)
        {
            if (_texture == null || _texture.width != width || _texture.height != height)
            {
                _camera.targetTexture = null;
                if (_raw != null) Object.Destroy(_raw);
                if (_texture != null) Object.Destroy(_texture);
                _raw = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32);
                _texture = new RenderTexture(width, height, 0, RenderTextureFormat.ARGB32);
                if (!_iconStage) style.backgroundImage = Background.FromRenderTexture(_texture);
            }
            _camera.targetTexture = _raw;

            // One size for every angle, so the weapon does not grow and shrink while it turns.
            float aspect = (float)width / height;
            float radius = new Vector2(_extents.x, _extents.z).magnitude;
            _camera.aspect = aspect;
            _camera.orthographicSize = _iconStage ? _extents.magnitude * 1.03f : Padding * Mathf.Max(radius / aspect, _extents.y + radius * 0.25f);
            _turntable.localRotation = Quaternion.Euler(0f, _yaw, 0f);

            var previous = RenderTexture.active;
            _camera.Render();
            Graphics.Blit(_raw, _texture, _cutout);
            RenderTexture.active = previous;
        }
    }
}
