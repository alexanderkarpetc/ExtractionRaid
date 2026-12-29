using Unity.Profiling;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;
using Mode = View.GraphicsPreferences.StatsMode;

namespace View.UI.PauseMenu
{
    internal sealed class PerformanceOverlay : MonoBehaviour
    {
        VisualElement _box;
        Label _fps, _details, _snapshot;
        Mode _mode;
        bool _log;
        int _frames;
        double _start, _nextDetails, _nextLog;
        float _worst;
        ProfilerRecorder _tris, _batches, _textures, _meshes, _targets, _gc, _alloc;
        ProfilerRecorder _ram;
#if UNITY_EDITOR_WIN || UNITY_STANDALONE_WIN
        WindowsGpuMemory _gpu;
#endif

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Create()
        {
            var host = new GameObject("Performance stats");
            DontDestroyOnLoad(host);
            host.AddComponent<PerformanceOverlay>()._log =
                System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-performanceStats") >= 0;
        }

        void CreatePanel()
        {
            var panel = Resources.Load<PanelSettings>("UI/PauseMenu/PauseMenuPanelSettings");
            panel.scaleMode = PanelScaleMode.ScaleWithScreenSize;
            panel.referenceResolution = new Vector2Int(1920, 1080);
            panel.screenMatchMode = PanelScreenMatchMode.MatchWidthOrHeight;
            panel.match = 0.5f;
            var doc = gameObject.AddComponent<UIDocument>();
            doc.panelSettings = panel;
            doc.sortingOrder = 1;
            var root = doc.rootVisualElement;
            root.pickingMode = PickingMode.Ignore;
            root.styleSheets.Add(Resources.Load<StyleSheet>("UI/PauseMenu/PauseMenu"));
            _box = new VisualElement { pickingMode = PickingMode.Ignore };
            _box.AddToClassList("perf-stats");
            _fps = new Label { pickingMode = PickingMode.Ignore };
            _fps.AddToClassList("perf-fps");
            _details = new Label { pickingMode = PickingMode.Ignore };
            _snapshot = new Label { pickingMode = PickingMode.Ignore, enableRichText = false };
            _box.Add(_fps);
            _box.Add(_details);
            _box.Add(_snapshot);
            root.Add(_box);
        }

        void ChangeMode(Mode mode)
        {
            if (_mode == Mode.Detailed) StopRecording();
            _mode = mode;
            if (mode == Mode.Off)
            {
                _box.style.display = DisplayStyle.None;
                return;
            }
            if (_box == null) CreatePanel();
            _box.style.display = DisplayStyle.Flex;
            _details.style.display = mode == Mode.Detailed ? DisplayStyle.Flex : DisplayStyle.None;
            _snapshot.style.display = DisplayStyle.None;
            _snapshot.text = "";
            _fps.text = _details.text = "";
            _start = Time.realtimeSinceStartupAsDouble;
            _frames = 0;
            _worst = 0;
            _nextDetails = 0;
            if (mode != Mode.Detailed) return;
            _ram = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "System Used Memory");
#if UNITY_EDITOR_WIN || UNITY_STANDALONE_WIN
            using (var process = System.Diagnostics.Process.GetCurrentProcess())
                _gpu = new WindowsGpuMemory(process.Id);
#endif
            _tris = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Triangles Count");
            _batches = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Batches Count");
            _targets = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Render Textures Bytes");
            _textures = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "Texture Memory");
            _meshes = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "Mesh Memory");
            _gc = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC Used Memory");
            _alloc = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC Allocated In Frame");
        }

        void Update()
        {
            var mode = _log ? Mode.Detailed : GraphicsPreferences.ActivePerformance;
            if (mode != _mode) { ChangeMode(mode); return; }
            if (mode == Mode.Off) return;
            if (mode == Mode.Detailed && Keyboard.current?.f8Key.wasPressedThisFrame == true)
            {
                bool open = _snapshot.text.Length == 0;
                _snapshot.text = open ? TextureSnapshot() : "";
                _snapshot.style.display = open ? DisplayStyle.Flex : DisplayStyle.None;
            }
            double now = Time.realtimeSinceStartupAsDouble;
            double elapsed = now - _start;
            _frames++;
            _worst = Mathf.Max(_worst, Time.unscaledDeltaTime * 1000f);
            if (elapsed < .5) return;
            _fps.text = $"{_frames / elapsed:F0} FPS";
            if (mode == Mode.Detailed)
            {
                _fps.text += $"    {elapsed * 1000 / _frames:F1} ms    max {_worst:F1} ms";
                if (now >= _nextDetails)
                {
                    _nextDetails = now + 1;
                    _details.text = Details();
                    if (_log && now >= _nextLog)
                    {
                        Debug.Log($"[Performance] {_fps.text}\n{_details.text}");
                        if (_nextLog == 0) Debug.Log(TextureSnapshot());
                        _nextLog = now + 5;
                    }
                }
            }
            _worst = 0;
            _frames = 0;
            _start = now;
        }

        static long Value(ProfilerRecorder r) => r.Valid && r.Count > 0 ? r.LastValue : -1;
        static string Number(long n) => n < 0 ? "N/A" : n.ToString("N0");
        static string Memory(long bytes) => bytes < 0 ? "N/A" : $"{bytes / 1048576d:N1} MiB";

        // Scan only on request. Full mip-chain sizes are estimates, not resident VRAM.
        static string TextureSnapshot()
        {
            var top = new (long bytes, Texture2D texture)[5];
            foreach (var texture in Resources.FindObjectsOfTypeAll<Texture2D>())
            {
                if (!texture || texture.graphicsFormat == GraphicsFormat.None) continue;
                long bytes = 0;
                for (int mip = 0; mip < texture.mipmapCount; mip++)
                    bytes += GraphicsFormatUtility.ComputeMipmapSize(Mathf.Max(1, texture.width >> mip),
                        Mathf.Max(1, texture.height >> mip), texture.graphicsFormat);
                int index = top.Length - 1;
                if (bytes <= top[index].bytes) continue;
                while (index > 0 && top[index - 1].bytes < bytes)
                {
                    top[index] = top[index - 1];
                    index--;
                }
                top[index] = (bytes, texture);
            }
            var text = new System.Text.StringBuilder("Texture2D snapshot • full mip estimates");
            foreach (var (bytes, texture) in top)
            {
                if (!texture) break;
                string name = string.IsNullOrEmpty(texture.name) ? "(unnamed)" : texture.name;
                if (name.Length > 38) name = name.Substring(0, 35) + "...";
                text.Append($"\n{Memory(bytes)}   {texture.width}×{texture.height}   {name}");
            }
            return text.ToString();
        }

        string Details()
        {
            string gpu = "";
#if UNITY_EDITOR_WIN || UNITY_STANDALONE_WIN
            var (dedicated, shared) = _gpu.Sample();
            gpu = $"GPU dedicated  {Memory(dedicated)}\nGPU shared  {Memory(shared)}\n";
#endif
            long textures = Value(_textures);
            if (textures <= 0 && Texture.currentTextureMemory > 0)
                textures = (long)Texture.currentTextureMemory;
            return $"{Screen.width} × {Screen.height}    {SystemInfo.graphicsDeviceType}\n" +
                $"Tris  {Number(Value(_tris))}    Batches  {Number(Value(_batches))}\n" +
                $"{(Application.isEditor ? "Editor" : "Game")} RAM  {Memory(Value(_ram))}\n" + gpu +
                $"Textures  {Memory(textures)}\nRender targets  {Memory(Value(_targets))}\n" +
                (Value(_meshes) >= 0 ? $"Meshes  {Memory(Value(_meshes))}\n" : "") +
                $"Managed  {Memory(Value(_gc))}\n" +
                (Value(_alloc) >= 0 ? $"GC alloc/frame  {Number(Value(_alloc))} B\n" : "") +
                "F8   Texture snapshot";
        }

        void StopRecording()
        {
            _tris.Dispose();
            _batches.Dispose();
            _targets.Dispose();
            _textures.Dispose();
            _meshes.Dispose();
            _gc.Dispose();
            _alloc.Dispose();
            _ram.Dispose();
#if UNITY_EDITOR_WIN || UNITY_STANDALONE_WIN
            _gpu?.Dispose();
#endif
        }

        void OnDestroy()
        {
            if (_mode == Mode.Detailed) StopRecording();
        }
    }
}
