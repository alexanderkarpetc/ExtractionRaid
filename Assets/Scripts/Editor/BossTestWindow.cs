using System.IO;
using System.Linq;
using ApplicationCore;
using Constants;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Editor
{
    /// <summary>Pick a map and a boss, press Play. See docs/ai/boss-test.md.</summary>
    public sealed class BossTestWindow : EditorWindow
    {
        internal const string MapKey = "Raid.BossTest.Map";
        internal const string BossKey = "Raid.BossTest.Boss";

        string[] _maps, _bosses;

        [MenuItem("Raid/Boss Test")]
        static void Open()
        {
            BossContent.EnsureAll();
            GetWindow<BossTestWindow>("Boss Test").minSize = new Vector2(300, 110);
        }

        void OnEnable()
        {
            Refresh();
            // Also covers a window that stayed open while new bosses were added.
            EditorApplication.delayCall += CreateMissingBosses;
        }

        void OnDisable() => EditorApplication.delayCall -= CreateMissingBosses;

        static void CreateMissingBosses()
        {
            if (!EditorApplication.isPlayingOrWillChangePlaymode) BossContent.EnsureAll();
        }

        void OnProjectChange() { Refresh(); Repaint(); }

        void Refresh()
        {
            _maps = Find("t:Scene", BossTestSetup.MapFolder).OrderBy(path => path).ToArray();
            _bosses = Find("t:" + nameof(BotTypeConfigAsset), BossTestSetup.BossFolder)
                .OrderBy(path => !Path.GetFileName(path).StartsWith("Boss")).ThenBy(path => path).ToArray();
        }

        static string[] Find(string filter, string folder) =>
            AssetDatabase.FindAssets(filter, new[] { folder }).Select(AssetDatabase.GUIDToAssetPath).ToArray();

        void OnGUI()
        {
            GUILayout.Space(6);
            string map, boss;
            using (new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode))
            {
                map = Pick("Map", MapKey, _maps, "_Environment");
                boss = Pick("Boss", BossKey, _bosses, "");
            }

            GUILayout.Space(6);
            if (EditorApplication.isPlaying)
            {
                bool running = App.IsInitialized && App.Instance.IsTestFight;
                using (new EditorGUI.DisabledScope(!running))
                    if (GUILayout.Button("Restart Fight", GUILayout.Height(28))) App.Instance.RestartTestFight();
                if (GUILayout.Button("Stop")) EditorApplication.ExitPlaymode();
                return;
            }

            using (new EditorGUI.DisabledScope(map == null || boss == null
                                               || EditorApplication.isPlayingOrWillChangePlaymode))
                if (GUILayout.Button("Play", GUILayout.Height(28)))
                {
                    BossTestLauncher.Launch();
                    GUIUtility.ExitGUI();
                }
        }

        static string Pick(string label, string key, string[] paths, string hiddenSuffix)
        {
            if (paths.Length == 0)
            {
                EditorGUILayout.LabelField(label, "none found");
                return null;
            }

            int index = Mathf.Max(0, System.Array.IndexOf(paths, EditorPrefs.GetString(key)));
            var names = paths.Select(path => Path.GetFileNameWithoutExtension(path))
                .Select(name => hiddenSuffix.Length > 0 ? name.Replace(hiddenSuffix, "") : name).ToArray();
            index = EditorGUILayout.Popup(label, index, names);
            if (EditorPrefs.GetString(key) != paths[index]) EditorPrefs.SetString(key, paths[index]);
            return paths[index];
        }
    }

    // Apart from the window: Unity restores open windows through their constructor, where a static
    // constructor may not touch the editor API.
    [InitializeOnLoad]
    static class BossTestLauncher
    {
        const string PendingKey = "Raid.BossTest.Pending";

        static BossTestLauncher()
        {
            EditorApplication.playModeStateChanged += OnPlayModeChanged;
            if (!EditorApplication.isPlayingOrWillChangePlaymode) EditorApplication.delayCall += ClearIfIdle;
        }

        public static void Launch()
        {
            BossContent.EnsureAll();
            if (!BossTestSetup.EnsureScene()) return;

            // Unity plays this scene instead of the open ones and brings them back on stop.
            EditorSceneManager.playModeStartScene = AssetDatabase.LoadAssetAtPath<SceneAsset>(BossTestSetup.ScenePath);
            SessionState.SetBool(PendingKey, true);
            EditorApplication.EnterPlaymode();
        }

        static void OnPlayModeChanged(PlayModeStateChange change)
        {
            if (change == PlayModeStateChange.EnteredEditMode) Clear();
            if (change != PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool(PendingKey, false)) return;

            string mapPath = EditorPrefs.GetString(BossTestWindow.MapKey);
            var boss = AssetDatabase.LoadAssetAtPath<BotTypeConfigAsset>(EditorPrefs.GetString(BossTestWindow.BossKey));
            var load = EditorSceneManager.LoadSceneAsyncInPlayMode(mapPath,
                new LoadSceneParameters(LoadSceneMode.Additive));
            if (load == null || boss == null)
            {
                Debug.LogError($"[BossTest] Could not load '{mapPath}' or its boss.");
                EditorApplication.ExitPlaymode();
                return;
            }
            load.completed += _ =>
            {
                if (!BossTestSetup.PrepareMap(SceneManager.GetSceneByPath(mapPath), boss))
                    EditorApplication.ExitPlaymode();
            };
        }

        static void ClearIfIdle()
        {
            if (!EditorApplication.isPlayingOrWillChangePlaymode) Clear();
        }

        // Otherwise the normal Play button would keep opening the boss test.
        static void Clear()
        {
            if (!SessionState.GetBool(PendingKey, false)) return;
            SessionState.EraseBool(PendingKey);
            EditorSceneManager.playModeStartScene = null;
        }
    }
}
