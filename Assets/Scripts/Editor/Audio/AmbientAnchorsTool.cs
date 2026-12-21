using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using View.Audio.Ambience;

namespace Editor.Audio
{
    /// <summary>
    /// Ambient Anchors in the editor: a validation report for the open scenes, Scene-view gizmos for every
    /// collected anchor, and creation of the Random Ambience config. Anchors are collected by the same
    /// read-only code the game uses, so what is drawn here is exactly where sounds can play, and new maps
    /// (and their prefabs) are covered without placing anything by hand.
    /// </summary>
    static class AmbientAnchorsTool
    {
        const string AssetPath = "Assets/Resources/" + RandomAmbienceConfig.ResourcesPath + ".asset";
        const string GizmoPref = "Raid.Audio.AnchorGizmos";

        static readonly Dictionary<string, List<Transform>> Anchors = new();
        static bool _hooked;

        static readonly Color[] Palette =
        {
            new(0.35f, 0.85f, 0.35f), new(0.75f, 0.75f, 0.8f), new(1f, 0.85f, 0.2f),
            new(0.95f, 0.55f, 0.25f), new(0.9f, 0.4f, 0.6f), new(0.3f, 0.7f, 1f), new(0.7f, 0.5f, 1f),
        };

        [MenuItem("Raid/Audio/Ambient Anchors/Create Random Ambience Config")]
        static void CreateConfig()
        {
            var config = AssetDatabase.LoadAssetAtPath<RandomAmbienceConfig>(AssetPath);
            bool isNew = config == null;
            if (isNew)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(AssetPath)!);
                config = ScriptableObject.CreateInstance<RandomAmbienceConfig>();
                AssetDatabase.CreateAsset(config, AssetPath);
            }

            int assigned = 0;
            foreach (var e in config.Events)
            {
                if (e.Clips != null && e.Clips.Length > 0 && e.Clips.All(c => c != null)) continue;
                e.Clips = RandomAmbiencePresenter.LoadClips(e);
                assigned += e.Clips.Length;
            }
            EditorUtility.SetDirty(config);
            AssetDatabase.SaveAssetIfDirty(config);
            Selection.activeObject = config;
            Debug.Log($"[AmbientAnchors] {(isNew ? "Created" : "Updated")} {AssetPath}: {assigned} clips assigned.");
        }

        [MenuItem("Raid/Audio/Ambient Anchors/Report For Open Scenes")]
        static void Report()
        {
            var config = RandomAmbienceConfig.LoadOrDefault();
            var issues = new List<AmbientAnchorCollector.Issue>();
            AmbientAnchorCollector.Collect(config, Anchors, issues);
            AmbientAnchorCollector.Validate(config, Anchors, e => RandomAmbiencePresenter.LoadClips(e).Length, issues);

            var sb = new StringBuilder("[AmbientAnchors] Anchors in open scenes:");
            foreach (var pair in Anchors.OrderBy(p => p.Key))
                sb.Append($"\n  {pair.Key}: {pair.Value.Count}");
            if (Anchors.Count == 0) sb.Append("\n  none");
            Debug.Log(sb.ToString());
            foreach (var issue in issues)
                Debug.LogWarning("[AmbientAnchors] " + issue.Message, issue.Context);
            if (issues.Count == 0) Debug.Log("[AmbientAnchors] No problems found.");
            SceneView.RepaintAll();
        }

        [MenuItem("Raid/Audio/Ambient Anchors/Show Gizmos")]
        static void ToggleGizmos()
        {
            bool on = !EditorPrefs.GetBool(GizmoPref, false);
            EditorPrefs.SetBool(GizmoPref, on);
            if (on) Report();
            Hook();
            SceneView.RepaintAll();
        }

        [MenuItem("Raid/Audio/Ambient Anchors/Show Gizmos", true)]
        static bool ToggleGizmosValidate()
        {
            Menu.SetChecked("Raid/Audio/Ambient Anchors/Show Gizmos", EditorPrefs.GetBool(GizmoPref, false));
            return true;
        }

        [InitializeOnLoadMethod]
        static void Hook()
        {
            if (_hooked) return;
            _hooked = true;
            SceneView.duringSceneGui += Draw;
        }

        static void Draw(SceneView view)
        {
            if (!EditorPrefs.GetBool(GizmoPref, false) || Event.current.type != EventType.Repaint) return;
            var cam = view.camera;
            if (cam == null) return;
            var camPos = cam.transform.position;
            int colorIndex = 0;
            foreach (var pair in Anchors.OrderBy(p => p.Key))
            {
                Handles.color = Palette[colorIndex++ % Palette.Length];
                int drawn = 0;
                foreach (var t in pair.Value)
                {
                    if (t == null) continue;
                    var p = t.position;
                    if ((p - camPos).sqrMagnitude > 250f * 250f) continue;
                    float size = HandleUtility.GetHandleSize(p) * 0.08f;
                    Handles.DrawWireCube(p, Vector3.one * size * 4f);
                    if (++drawn < 40) Handles.Label(p + Vector3.up * size * 4f, pair.Key);
                }
            }
        }
    }
}
