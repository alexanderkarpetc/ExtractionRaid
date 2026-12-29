using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace View
{
    public struct GraphicsPreferences
    {
        public Vector2Int Size;
        public bool Fullscreen;
        public int Quality;
        public int Fps;
        public enum StatsMode { Off, FPS, Detailed }
        public StatsMode Performance;
        internal static StatsMode ActivePerformance { get; private set; }

        const string Key = "Graphics.";
        static UniversalRenderPipelineAsset _original, _runtime;
        static bool _raidShadows;

        public static List<Vector2Int> Resolutions()
        {
            var sizes = new List<Vector2Int>();
            foreach (var r in Screen.resolutions)
            {
                var size = new Vector2Int(r.width, r.height);
                if (!sizes.Contains(size)) sizes.Add(size);
            }
            var current = Application.isEditor ? new Vector2Int(Screen.currentResolution.width,
                Screen.currentResolution.height) : new Vector2Int(Screen.width, Screen.height);
            if (!sizes.Contains(current)) sizes.Add(current);
            sizes.Sort((a, b) => a.x == b.x ? a.y.CompareTo(b.y) : a.x.CompareTo(b.x));
            return sizes;
        }

        public static GraphicsPreferences Read()
        {
            var size = new Vector2Int(Screen.width, Screen.height);
            bool fullscreen = Screen.fullScreen;
            // Game View has its own dimensions and cannot switch desktop window modes.
            if (Application.isEditor)
            {
                size = new Vector2Int(PlayerPrefs.GetInt(Key + "Width", Screen.currentResolution.width),
                    PlayerPrefs.GetInt(Key + "Height", Screen.currentResolution.height));
                fullscreen = PlayerPrefs.GetInt(Key + "Fullscreen", 1) != 0;
            }
            return new GraphicsPreferences
            {
                Size = size, Fullscreen = fullscreen,
                Quality = Mathf.Clamp(PlayerPrefs.GetInt(Key + "Quality", 2), 0, 2),
                Fps = PlayerPrefs.GetInt(Key + "Fps", -1),
                Performance = ActivePerformance
            };
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Restore()
        {
            ActivePerformance = (StatsMode)Mathf.Clamp(PlayerPrefs.GetInt(Key + "Performance", 0), 0, 2);
            _original = QualitySettings.renderPipeline as UniversalRenderPipelineAsset;
            _runtime = null;
            _raidShadows = false;
            Application.quitting -= Cleanup;
            Application.quitting += Cleanup;
            if (!PlayerPrefs.HasKey(Key + "Quality")) return;
            var saved = Read();
            var size = new Vector2Int(PlayerPrefs.GetInt(Key + "Width"), PlayerPrefs.GetInt(Key + "Height"));
            if (Resolutions().Contains(size)) saved.Size = size;
            else saved.Size = new Vector2Int(Screen.currentResolution.width, Screen.currentResolution.height);
            saved.Fullscreen = PlayerPrefs.GetInt(Key + "Fullscreen", 1) != 0;
            saved.Apply();
        }

        static void Cleanup()
        {
            if (!_runtime) return;
            if (QualitySettings.renderPipeline == _runtime) QualitySettings.renderPipeline = _original;
            Object.Destroy(_runtime);
            _runtime = null;
        }

        public void SaveAndApply()
        {
            Apply();
            PlayerPrefs.SetInt(Key + "Width", Size.x);
            PlayerPrefs.SetInt(Key + "Height", Size.y);
            PlayerPrefs.SetInt(Key + "Fullscreen", Fullscreen ? 1 : 0);
            PlayerPrefs.SetInt(Key + "Quality", Quality);
            PlayerPrefs.SetInt(Key + "Fps", Fps);
            PlayerPrefs.SetInt(Key + "Performance", (int)Performance);
            PlayerPrefs.Save();
        }

        void Apply()
        {
            ActivePerformance = Performance;
            if (!Application.isEditor && (Screen.width != Size.x || Screen.height != Size.y ||
                Screen.fullScreen != Fullscreen))
                Screen.SetResolution(Size.x, Size.y, Fullscreen ?
                    FullScreenMode.FullScreenWindow : FullScreenMode.Windowed);

            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = Fps;
            ApplyPipeline(Quality);
        }

        internal static void SetRaidShadows(bool enabled)
        {
            _raidShadows = enabled;
            ApplyPipeline(Read().Quality);
        }

        static void ApplyPipeline(int quality)
        {
            if (!_original) return;
            if (quality == 2 && !_raidShadows)
            {
                Cleanup();
                return;
            }

            // Keep the PC renderer features and leave the authored pipeline asset untouched.
            if (!_runtime)
            {
                _runtime = Object.Instantiate(_original);
                _runtime.hideFlags = HideFlags.HideAndDontSave;
            }
            bool low = quality == 0;
            _runtime.renderScale = _original.renderScale * (low ? .7f : quality == 1 ? .85f : 1f);
            var shadows = _raidShadows ? Dev.ViewCheats.Config.RaidShadows : null;
            // URP measures from the camera, about 20 m from the player in Level_01.
            _runtime.shadowDistance = shadows
                ? (shadows.Radius > 0f ? 20f + shadows.Radius : 0f)
                : _original.shadowDistance * (low ? .5f : .75f);
            _runtime.shadowCascadeCount = shadows ? shadows.Cascades : low ? 1 : 2;
            int presetSize = low ? 512 : quality == 1 ? 1024 : _original.mainLightShadowmapResolution;
            _runtime.mainLightShadowmapResolution = shadows && shadows.ShadowMapResolution != 0
                ? (int)shadows.ShadowMapResolution : presetSize;
            QualitySettings.renderPipeline = _runtime;
        }
    }
}
