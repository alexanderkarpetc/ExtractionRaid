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

        const string Key = "Graphics.";
        static UniversalRenderPipelineAsset _original, _runtime;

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
                Fps = PlayerPrefs.GetInt(Key + "Fps", -1)
            };
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Restore()
        {
            _original = QualitySettings.renderPipeline as UniversalRenderPipelineAsset;
            _runtime = null;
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
            PlayerPrefs.Save();
        }

        void Apply()
        {
            if (!Application.isEditor && (Screen.width != Size.x || Screen.height != Size.y ||
                Screen.fullScreen != Fullscreen))
                Screen.SetResolution(Size.x, Size.y, Fullscreen ?
                    FullScreenMode.FullScreenWindow : FullScreenMode.Windowed);

            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = Fps;
            if (!_original) return;
            if (Quality == 2)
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
            bool low = Quality == 0;
            _runtime.renderScale = _original.renderScale * (low ? .7f : .85f);
            _runtime.shadowDistance = _original.shadowDistance * (low ? .5f : .75f);
            _runtime.shadowCascadeCount = low ? 1 : 2;
            _runtime.mainLightShadowmapResolution = low ? 512 : 1024;
            QualitySettings.renderPipeline = _runtime;
        }
    }
}
