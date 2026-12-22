using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace GameEditor
{
    [InitializeOnLoad]
    public sealed class RaidSceneWindow : EditorWindow
    {
        const string Root = "Raid/Scene/";
        static string Key => "Raid.SceneFavorites." + Application.dataPath;
        static readonly List<string> Favorites = new();
        static readonly List<(string path, string id)> Installed = new();
        Vector2 _scroll;

        static RaidSceneWindow()
        {
            EditorApplication.delayCall += Load;
            EditorApplication.projectChanged += RefreshMenu;
            AssemblyReloadEvents.beforeAssemblyReload += RemoveMenu;
        }

        static void Load()
        {
            Favorites.Clear();
            if (EditorPrefs.HasKey(Key))
                Favorites.AddRange(EditorPrefs.GetString(Key).Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries));
            else
                Favorites.AddRange(EditorBuildSettings.scenes.Select(s => AssetDatabase.AssetPathToGUID(s.path))
                    .Where(id => !string.IsNullOrEmpty(id)).Distinct());
            Save();
        }

        static void Save()
        {
            EditorPrefs.SetString(Key, string.Join(";", Favorites));
            RefreshMenu();
        }

        // Unity 6 exposes dynamic main-menu entries only internally. The attributed
        // management window always provides Open buttons if those hooks change.
        const BindingFlags Flags = BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public;
        static readonly MethodInfo Add = typeof(Menu).GetMethod("AddMenuItem", Flags);
        static readonly MethodInfo Remove = typeof(Menu).GetMethod("RemoveMenuItem", Flags);

        static void RemoveMenu()
        {
            foreach (var entry in Installed)
                Remove.Invoke(null, new object[] { entry.path });
            Installed.Clear();
        }

        static void RefreshMenu()
        {
            if (Add == null || Remove == null) return;
            var entries = new List<(string path, string id)>();
            foreach (var id in Favorites)
            {
                string path = AssetDatabase.GUIDToAssetPath(id);
                if (!path.EndsWith(".unity", StringComparison.OrdinalIgnoreCase)) continue;
                string name = Path.GetFileNameWithoutExtension(path);
                entries.Add(($"{Root}{entries.Count + 1:00}  {name}", id));
            }
            if (Installed.SequenceEqual(entries)) return;
            RemoveMenu();
            foreach (var entry in entries)
            {
                Action open = () => OpenScene(entry.id);
                Func<bool> enabled = () => !EditorApplication.isPlayingOrWillChangePlaymode;
                Add.Invoke(null, new object[] { entry.path, "", false, 30 + Installed.Count, open, enabled });
                Installed.Add(entry);
            }
        }

        static void OpenScene(string id)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            string path = AssetDatabase.GUIDToAssetPath(id);
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(path) == null) return;
            if (SceneManager.sceneCount == 1 && SceneManager.GetActiveScene().path == path) return;
            if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
        }

        [MenuItem(Root + "Manage Scenes...", false, 1)]
        static void ShowWindow()
        {
            var window = GetWindow<RaidSceneWindow>("Raid Scenes");
            window.minSize = new Vector2(360, 190);
        }

        static void AddScenes(IEnumerable<SceneAsset> scenes)
        {
            foreach (var scene in scenes)
            {
                var id = AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(scene));
                if (!string.IsNullOrEmpty(id) && !Favorites.Contains(id)) Favorites.Add(id);
            }
            Save();
        }

        void OnProjectChange() => Repaint();

        void OnGUI()
        {
            GUILayout.Space(6);
            var zone = GUILayoutUtility.GetRect(0, 54, GUILayout.ExpandWidth(true));
            GUI.Box(zone, "Drag scenes here from Project", EditorStyles.helpBox);
            var evt = Event.current;
            if (zone.Contains(evt.mousePosition) &&
                (evt.type == EventType.DragUpdated || evt.type == EventType.DragPerform))
            {
                var scenes = DragAndDrop.objectReferences.OfType<SceneAsset>().ToArray();
                DragAndDrop.visualMode = scenes.Length > 0 ? DragAndDropVisualMode.Copy : DragAndDropVisualMode.Rejected;
                if (evt.type == EventType.DragPerform && scenes.Length > 0)
                {
                    DragAndDrop.AcceptDrag();
                    AddScenes(scenes);
                }
                evt.Use();
            }

            _scroll = EditorGUILayout.BeginScrollView(_scroll);
            for (int i = 0; i < Favorites.Count; i++)
            {
                string id = Favorites[i];
                string path = AssetDatabase.GUIDToAssetPath(id);
                var scene = AssetDatabase.LoadAssetAtPath<SceneAsset>(path);
                using var row = new EditorGUILayout.HorizontalScope();
                using (new EditorGUI.DisabledScope(!scene || EditorApplication.isPlayingOrWillChangePlaymode))
                {
                    if (GUILayout.Button(new GUIContent(scene ? scene.name : "Missing scene", path), GUILayout.Height(24)))
                        EditorApplication.delayCall += () => OpenScene(id);
                }
                int move = 0;
                using (new EditorGUI.DisabledScope(i == 0))
                    if (GUILayout.Button("▲", GUILayout.Width(30))) move = -1;
                using (new EditorGUI.DisabledScope(i == Favorites.Count - 1))
                    if (GUILayout.Button("▼", GUILayout.Width(30))) move = 1;
                if (GUILayout.Button(new GUIContent("×", "Remove from favorites"), GUILayout.Width(30)) || move != 0)
                {
                    Favorites.RemoveAt(i);
                    if (move != 0) Favorites.Insert(i + move, id);
                    Save();
                    break;
                }
            }
            EditorGUILayout.EndScrollView();
            EditorGUILayout.HelpBox("Click a scene to open it. × removes only the shortcut.", MessageType.None);
        }
    }
}
