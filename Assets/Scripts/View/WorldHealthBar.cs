using Dev;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace View
{
    /// <summary>
    /// World health meter with damage trail, flash and an optional Atomic HUD skin.
    /// Flash expands beyond bar bounds (up/down/left/right).
    /// Uses a custom shader (UI/HealthBarFill) for per-pixel effects.
    /// All animation params tweakable via DevCheats → Health Bar section.
    /// </summary>
    public class WorldHealthBar : MonoBehaviour
    {
        // Padding ratio — how much extra space around the bar for flash expansion.
        // Image rect is larger than visual bar; shader handles the mapping.
        const float PaddingX = 0.02f;  // UV fraction
        const float PaddingY = 0.25f;  // UV fraction (generous for vertical flash)

        // 3-stop gradient: red (<30%) → yellow (30–70%) → green (>70%)
        static readonly Color ColorLow = new(0.8f, 0.2f, 0.15f, 1f);
        static readonly Color ColorMid = new(1f, 0.8f, 0f, 1f);
        static readonly Color ColorHigh = new(0.2f, 0.85f, 0.2f, 1f);
        const float StopLow = 0.3f;  // below this: red
        const float StopHigh = 0.7f; // above this: green

        // Shader property IDs (cached)
        static readonly int PropFill = Shader.PropertyToID("_Fill");
        static readonly int PropTrailFill = Shader.PropertyToID("_TrailFill");
        static readonly int PropFlashT = Shader.PropertyToID("_FlashT");
        static readonly int PropSegmentCount = Shader.PropertyToID("_SegmentCount");
        static readonly int PropBarColor = Shader.PropertyToID("_BarColor");
        static readonly int PropTrailColor = Shader.PropertyToID("_TrailColor");
        static readonly int PropFlashColor = Shader.PropertyToID("_FlashColor");
        static readonly int PropBgColor = Shader.PropertyToID("_BgColor");
        static readonly int PropFlashExpandX = Shader.PropertyToID("_FlashExpandX");
        static readonly int PropFlashExpandY = Shader.PropertyToID("_FlashExpandY");
        static readonly int PropFlashPower = Shader.PropertyToID("_FlashPower");
        static readonly int PropBorderSize = Shader.PropertyToID("_BorderSize");
        static readonly int PropSegmentLineColor = Shader.PropertyToID("_SegmentLineColor");
        static readonly int PropSegmentLineWidth = Shader.PropertyToID("_SegmentLineWidth");
        static readonly int PropPaddingX = Shader.PropertyToID("_PaddingX");
        static readonly int PropPaddingY = Shader.PropertyToID("_PaddingY");

        Image _image;
        Material _material;
        bool _playerStyle;
        CanvasGroup _canvasGroup;
        bool _visible = true;
        RectTransform _canvasRect;
        RectTransform _fillRect;
        TMP_Text _hpText;

        float _fill = 1f;
        float _trailFill = 1f;
        float _flashTimer = 1f; // 1 = flash finished
        float _trailDelayClock;
        float _currentHp;
        float _maxHp;

        // Shake state
        float _shakeTimer;      // counts up from 0; shake active while < duration
        float _shakeMagnitude;  // base magnitude for current shake (proportional to damage)

        // ── Per-frame write gate ─────────────────────────────
        // LateUpdate runs on ~100 bars at once. Writing RectTransform sizes and the TMP
        // font size every frame marked 100 world-space canvases dirty (PlayerUpdateCanvases
        // ~0.9ms), and the ~15 material setters per bar meant ~1500 native calls a frame —
        // nearly all of them re-pushing DevCheats constants that hadn't moved. Every write
        // below is now compared against the last value actually written.
        Vector3 _lastLocalPos  = new(float.NaN, float.NaN, float.NaN);
        Vector2 _lastCanvasSize = new(float.NaN, float.NaN);
        Vector2 _lastFillOffset = new(float.NaN, float.NaN);
        float _lastFontSize = float.NaN;

        bool _uniformsWritten;
        float _uFill, _uTrailFill, _uFlashT, _uFlashExpandX, _uFlashExpandY;
        float _uFlashPower, _uBorderSize, _uSegmentCount, _uSegmentLineWidth;
        Color _uSegmentLineColor, _uTrailColor, _uFlashColor, _uBgColor;

        // Armor bar (thin stripe above health bar)
        GameObject _armorBarGo;
        RectTransform _helmetFillRect;
        RectTransform _vestFillRect;
        Image _helmetFillImage;
        Image _vestFillImage;
        Image _armorBgImage;

        public static WorldHealthBar Create(Transform parent, float maxHp, bool playerStyle = false)
            => Create(parent, maxHp, playerStyle, Shader.Find("UI/HealthBarFill"));

        public static WorldHealthBar Create(Transform parent, float maxHp, bool playerStyle, Shader shader)
        {
            float w = DevCheats.HBarWidth;
            float h = DevCheats.HBarHeight;
            float offsetY = DevCheats.HBarOffsetY;

            var go = new GameObject("HealthBar");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(0f, offsetY, 0f);

            // Canvas (world-space)
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.sortingOrder = 100;

            // Canvas size = visual bar size
            var rt = go.GetComponent<RectTransform>();
            rt.sizeDelta = new Vector2(w, h);
            rt.localScale = Vector3.one;

            var canvasGroup = go.AddComponent<CanvasGroup>();
            canvasGroup.alpha = 1f;

            // Fill Image — larger than canvas to allow flash expansion
            var fillGo = new GameObject("Fill");
            fillGo.transform.SetParent(go.transform, false);
            var fillRect = fillGo.AddComponent<RectTransform>();

            // Expand rect beyond parent bounds by padding
            float extraX = w * PaddingX / (1f - 2f * PaddingX);
            float extraY = h * PaddingY / (1f - 2f * PaddingY);
            fillRect.anchorMin = Vector2.zero;
            fillRect.anchorMax = Vector2.one;
            fillRect.offsetMin = new Vector2(-extraX, -extraY);
            fillRect.offsetMax = new Vector2(extraX, extraY);

            var image = fillGo.AddComponent<Image>();

            // A stripped or unsupported effect must never interrupt player spawn.
            var color = playerStyle ? new Color(0.60f, 1f, 0.41f) : ColorHigh;
            Material mat = null;
            if (shader != null && shader.isSupported)
            {
                mat = new Material(shader);
                mat.SetFloat(PropPaddingX, PaddingX);
                mat.SetFloat(PropPaddingY, PaddingY);
                if (playerStyle)
                {
                    mat.EnableKeyword("ATOMIC_PLAYER_BAR");
                    mat.SetTexture("_MeterTex", Resources.Load<Texture2D>("UI/Atomic/Surfaces/Meter"));
                    mat.SetTexture("_SegmentsTex", Resources.Load<Texture2D>("UI/Atomic/Surfaces/Segments"));
                }
                mat.SetColor(PropBarColor, color);
                mat.SetFloat(PropFill, 1f);
                mat.SetFloat(PropTrailFill, 1f);
                mat.SetFloat(PropFlashT, 1f);
                image.material = mat;
            }
            else
            {
                fillRect.offsetMin = fillRect.offsetMax = Vector2.zero;
                image.color = color;
            }

            var bar = go.AddComponent<WorldHealthBar>();
            bar._playerStyle = playerStyle;
            bar._image = image;
            bar._material = mat;
            bar._canvasGroup = canvasGroup;
            bar._canvasRect = rt;
            bar._fillRect = fillRect;
            bar._currentHp = maxHp;
            bar._maxHp = maxHp;

            // The player's overhead bar shows health only.
            if (!playerStyle) bar.CreateArmorBar(go.transform, w, h);
            bar.CreateHpText(go.transform, maxHp, h);

            return bar;
        }

        void CreateHpText(Transform parent, float maxHp, float barHeight)
        {
            var textGo = new GameObject("HpText");
            textGo.transform.SetParent(parent, false);

            var textRect = textGo.AddComponent<RectTransform>();
            textRect.anchorMin = Vector2.zero;
            textRect.anchorMax = Vector2.one;
            textRect.offsetMin = Vector2.zero;
            textRect.offsetMax = Vector2.zero;

            var hpText = textGo.AddComponent<TextMeshProUGUI>();
            hpText.alignment = TextAlignmentOptions.Center;
            hpText.color = Color.black;
            hpText.fontStyle = FontStyles.Bold;
            hpText.fontSize = Mathf.Max(0.05f, barHeight * 0.85f);
            hpText.overflowMode = TextOverflowModes.Overflow;
            hpText.raycastTarget = false;
            hpText.outlineColor = new Color(1f, 1f, 1f, 0.75f);
            hpText.outlineWidth = 0.12f;
            hpText.text = FormatHpText(maxHp, maxHp);

            _hpText = hpText;
            textGo.SetActive(DevCheats.HBarShowNumericHp);
        }

        public static string FormatHpText(float current, float max)
        {
            int maxHp = Mathf.Max(0, Mathf.CeilToInt(max));
            int currentHp = Mathf.Clamp(Mathf.CeilToInt(current), 0, maxHp);
            return $"{currentHp} / {maxHp}";
        }

        void CreateArmorBar(Transform parent, float barWidth, float barHeight)
        {
            float armorH = barHeight * 0.35f;
            float gap = barHeight * 0.12f;

            _armorBarGo = new GameObject("ArmorBar");
            _armorBarGo.transform.SetParent(parent, false);
            var armorRect = _armorBarGo.AddComponent<RectTransform>();
            armorRect.anchorMin = new Vector2(0f, 1f);
            armorRect.anchorMax = new Vector2(1f, 1f);
            armorRect.pivot = new Vector2(0.5f, 0f);
            armorRect.anchoredPosition = new Vector2(0f, gap);
            armorRect.sizeDelta = new Vector2(0f, armorH);

            // Background
            var bgGo = new GameObject("ArmorBg");
            bgGo.transform.SetParent(_armorBarGo.transform, false);
            var bgRect = bgGo.AddComponent<RectTransform>();
            bgRect.anchorMin = Vector2.zero;
            bgRect.anchorMax = Vector2.one;
            bgRect.offsetMin = Vector2.zero;
            bgRect.offsetMax = Vector2.zero;
            _armorBgImage = bgGo.AddComponent<Image>();
            _armorBgImage.color = new Color(0.12f, 0.12f, 0.15f, 0.7f);

            // Helmet fill (left half) — uses anchor stretching for fill
            var helmetGo = new GameObject("HelmetFill");
            helmetGo.transform.SetParent(_armorBarGo.transform, false);
            _helmetFillRect = helmetGo.AddComponent<RectTransform>();
            _helmetFillRect.anchorMin = new Vector2(0f, 0f);
            _helmetFillRect.anchorMax = new Vector2(0f, 1f); // width = 0 initially
            _helmetFillRect.offsetMin = Vector2.zero;
            _helmetFillRect.offsetMax = Vector2.zero;
            _helmetFillImage = helmetGo.AddComponent<Image>();
            _helmetFillImage.color = new Color(0.3f, 0.7f, 1f, 0.9f);

            // 1px gap divider
            var divGo = new GameObject("Divider");
            divGo.transform.SetParent(_armorBarGo.transform, false);
            var divRect = divGo.AddComponent<RectTransform>();
            divRect.anchorMin = new Vector2(0.498f, 0f);
            divRect.anchorMax = new Vector2(0.502f, 1f);
            divRect.offsetMin = Vector2.zero;
            divRect.offsetMax = Vector2.zero;
            var divImg = divGo.AddComponent<Image>();
            divImg.color = new Color(0.2f, 0.2f, 0.25f, 0.8f);

            // Vest fill (right half)
            var vestGo = new GameObject("VestFill");
            vestGo.transform.SetParent(_armorBarGo.transform, false);
            _vestFillRect = vestGo.AddComponent<RectTransform>();
            _vestFillRect.anchorMin = new Vector2(0.5f, 0f);
            _vestFillRect.anchorMax = new Vector2(0.5f, 1f); // width = 0 initially
            _vestFillRect.offsetMin = Vector2.zero;
            _vestFillRect.offsetMax = Vector2.zero;
            _vestFillImage = vestGo.AddComponent<Image>();
            _vestFillImage.color = new Color(0.3f, 0.7f, 1f, 0.9f);

            _armorBarGo.SetActive(false);
        }

        public void UpdateArmor(float helmetDurPercent, float vestDurPercent)
        {
            if (_armorBarGo == null) return;

            bool hasArmor = helmetDurPercent > 0f || vestDurPercent > 0f;
            _armorBarGo.SetActive(hasArmor);

            if (!hasArmor) return;

            // Helmet: stretch from left (anchor 0) to fill% of left half (0.5)
            if (_helmetFillRect != null)
            {
                _helmetFillRect.anchorMin = new Vector2(0f, 0f);
                _helmetFillRect.anchorMax = new Vector2(0.5f * helmetDurPercent, 1f);
            }

            // Vest: stretch from center (0.5) to fill% of right half
            if (_vestFillRect != null)
            {
                _vestFillRect.anchorMin = new Vector2(0.5f, 0f);
                _vestFillRect.anchorMax = new Vector2(0.5f + 0.5f * vestDurPercent, 1f);
            }
        }

        /// <summary>
        /// Toggle world-space visibility — drives the entire bar (fill, armor stripe,
        /// flash). Used by BotView для FOV-occlusion: when the 3D character is hidden
        /// because outside the player's FOV, its bar follows. Cheap idempotent setter
        /// (CanvasGroup.alpha + interactable) — avoids GO SetActive churn each tick.
        /// </summary>
        public void SetVisible(bool visible)
        {
            if (_canvasGroup == null) return;
            float target = visible ? 1f : 0f;
            if (!Mathf.Approximately(_canvasGroup.alpha, target))
                _canvasGroup.alpha = target;

            if (_visible == visible) return;
            _visible = visible;
            if (!visible) return;

            // Hidden bars do not animate. Drop effects of damage taken while hidden and
            // bring the pose up to date before the first visible frame.
            _trailFill = _fill;
            _flashTimer = 1f;
            _shakeTimer = float.MaxValue;
            LateUpdate();
        }

        public void UpdateHealth(float current, float max)
        {
            float newFill = max > 0f ? Mathf.Clamp01(current / max) : 0f;
            bool hpTextChanged = !Mathf.Approximately(current, _currentHp)
                                 || !Mathf.Approximately(max, _maxHp);
            _currentHp = current;
            _maxHp = max;
            if (hpTextChanged && _hpText != null && _hpText.gameObject.activeSelf)
                _hpText.text = FormatHpText(current, max);

            // Detect damage: current fill decreased
            if (newFill < _fill - 0.001f)
            {
                _trailFill = Mathf.Max(_trailFill, _fill);
                _flashTimer = 0f;
                _trailDelayClock = 0f;

                // Shake proportional to damage ratio
                float damageRatio = _fill - newFill; // 0..1
                _shakeMagnitude = Mathf.Clamp01(damageRatio * 4f); // 25% HP hit = full shake
                _shakeTimer = 0f;
            }

            // Detect heal: snap trail forward
            if (newFill > _fill + 0.001f)
            {
                _trailFill = newFill;
                _flashTimer = 1f;
            }

            if (_material == null && _fill != newFill)
                _fillRect.anchorMax = new Vector2(newFill, 1f);
            _fill = newFill;

            if (_playerStyle) return; // Keep the same green at all fill levels as AtomicVitals.

            // 3-stop color gradient: green >70%, yellow 70–30%, red <30%
            // Pure green stays until StopHigh, then transitions
            Color barColor;
            if (_fill >= StopHigh)
                barColor = ColorHigh;
            else if (_fill > StopLow)
                barColor = Color.Lerp(ColorLow, ColorMid, (_fill - StopLow) / (StopHigh - StopLow));
            else
                barColor = ColorLow;

            if (_material != null) _material.SetColor(PropBarColor, barColor);
            else _image.color = barColor;
        }

        void LateUpdate()
        {
            if (!_visible) return;

            // Billboard. Compare against our own *world* rotation rather than a cached
            // camera rotation: the bar is parented to the character, so a bot turning in
            // place changes this transform's world rotation even when the camera hasn't
            // moved. Skipping the write only when the two already match avoids dirtying
            // the transform hierarchy on the (common) frame where neither has moved.
            var cam = Camera.main;
            if (cam != null)
            {
                var camRot = cam.transform.rotation;
                if (transform.rotation != camRot)
                    transform.rotation = camRot;
            }

            // Dynamic layout from DevCheats (real-time tweaking in editor)
            float w = DevCheats.HBarWidth;
            float h = DevCheats.HBarHeight;
            float baseY = DevCheats.HBarOffsetY;

            // Shake offset
            float shakeX = 0f, shakeY = 0f;
            float shakeDur = DevCheats.HBarShakeDuration;
            if (_shakeTimer < shakeDur)
            {
                _shakeTimer += Time.deltaTime;
                float decay = 1f - Mathf.Clamp01(_shakeTimer / shakeDur);
                float amplitude = _shakeMagnitude * DevCheats.HBarShakeIntensity * decay;
                float freq = DevCheats.HBarShakeFrequency;
                float t = _shakeTimer * freq;
                shakeX = Mathf.Sin(t * 6.2831853f) * amplitude;
                shakeY = Mathf.Cos(t * 4.1887902f) * amplitude; // different freq for Y
            }

            var localPos = new Vector3(shakeX, baseY + shakeY, 0f);
            if (localPos != _lastLocalPos)
            {
                transform.localPosition = localPos;
                _lastLocalPos = localPos;
            }

            // sizeDelta / offsets / fontSize all mark the world-space canvas dirty, so they
            // stay gated — they only move when someone drags a DevCheats slider.
            var canvasSize = new Vector2(w, h);
            if (canvasSize != _lastCanvasSize)
            {
                _canvasRect.sizeDelta = canvasSize;
                _lastCanvasSize = canvasSize;
            }

            if (_hpText != null)
            {
                bool showNumericHp = DevCheats.HBarShowNumericHp;
                if (_hpText.gameObject.activeSelf != showNumericHp)
                {
                    _hpText.gameObject.SetActive(showNumericHp);
                    if (showNumericHp)
                        _hpText.text = FormatHpText(_currentHp, _maxHp);
                }
                float fontSize = Mathf.Max(0.05f, h * 0.85f);
                if (!fontSize.Equals(_lastFontSize))
                {
                    _hpText.fontSize = fontSize;
                    _lastFontSize = fontSize;
                }
            }

            if (_material == null) return;

            var fillOffset = new Vector2(
                w * PaddingX / (1f - 2f * PaddingX),
                h * PaddingY / (1f - 2f * PaddingY));
            if (fillOffset != _lastFillOffset)
            {
                _fillRect.offsetMin = -fillOffset;
                _fillRect.offsetMax = fillOffset;
                _lastFillOffset = fillOffset;
            }

            float dt = Time.deltaTime;

            // Flash phase advance
            float flashDur = Mathf.Max(DevCheats.HBarFlashDuration, 0.01f);
            if (_flashTimer < 1f)
                _flashTimer = Mathf.Clamp01(_flashTimer + dt / flashDur);

            // Trail delay → then lerp to fill
            _trailDelayClock += dt;
            if (_trailDelayClock > DevCheats.HBarTrailDelay && _trailFill > _fill)
                _trailFill = Mathf.MoveTowards(_trailFill, _fill, DevCheats.HBarTrailSpeed * dt);

            // Push uniforms — animation
            SetFloatIfChanged(PropFill, _fill, ref _uFill);
            SetFloatIfChanged(PropTrailFill, _trailFill, ref _uTrailFill);
            SetFloatIfChanged(PropFlashT, _flashTimer, ref _uFlashT);
            SetFloatIfChanged(PropFlashExpandX, DevCheats.HBarFlashExpandX, ref _uFlashExpandX);
            SetFloatIfChanged(PropFlashExpandY, DevCheats.HBarFlashExpandY, ref _uFlashExpandY);
            SetFloatIfChanged(PropFlashPower, Mathf.Max(DevCheats.HBarFlashPower, 0.1f), ref _uFlashPower);
            SetFloatIfChanged(PropBorderSize, DevCheats.HBarBorderSize, ref _uBorderSize);

            // Push uniforms — segments (always up-to-date, even before first damage)
            float hpPerSeg = DevCheats.HBarHpPerSegment;
            float segments = hpPerSeg > 0f ? _maxHp / hpPerSeg : 1f;
            SetFloatIfChanged(PropSegmentCount, segments, ref _uSegmentCount);
            SetFloatIfChanged(PropSegmentLineWidth, DevCheats.HBarSegmentLineWidth, ref _uSegmentLineWidth);
            SetColorIfChanged(PropSegmentLineColor, DevCheats.HBarSegmentLineColor, ref _uSegmentLineColor);

            // Push uniforms — colors
            SetColorIfChanged(PropTrailColor, DevCheats.HBarTrailColor, ref _uTrailColor);
            SetColorIfChanged(PropFlashColor, DevCheats.HBarFlashColor, ref _uFlashColor);
            SetColorIfChanged(PropBgColor, DevCheats.HBarBgColor, ref _uBgColor);

            _uniformsWritten = true;
        }

        // Material setters are native calls; at ~15 per bar × ~100 bars they dominated
        // this component's cost even though almost every value is a DevCheats constant.
        void SetFloatIfChanged(int propertyId, float value, ref float cached)
        {
            if (_uniformsWritten && cached.Equals(value)) return;
            cached = value;
            _material.SetFloat(propertyId, value);
        }

        void SetColorIfChanged(int propertyId, Color value, ref Color cached)
        {
            if (_uniformsWritten && cached == value) return;
            cached = value;
            _material.SetColor(propertyId, value);
        }

        void OnDestroy()
        {
            if (_material == null) return;
            if (Application.isPlaying) Destroy(_material);
            else DestroyImmediate(_material);
        }
    }
}
