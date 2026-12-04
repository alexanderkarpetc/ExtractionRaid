using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace LevelDesign.Editor
{
    public sealed class AssetCatalogWindow : EditorWindow
    {
        [Serializable]
        sealed class Sources { public List<string> guids = new List<string>(); }

        Sources sources;
        EditorBatch job;
        Vector2 scroll;
        string status;
        int done, total;
        bool Busy => job != null && job.Running;
        static string Key => "ExtractionRaid.AssetCatalog.Sources." + Application.dataPath;

        [MenuItem("Tools/Level Design/Asset Catalog Exporter")]
        static void Open() => GetWindow<AssetCatalogWindow>("Asset Catalog Exporter");

        void OnEnable()
        {
            sources = JsonUtility.FromJson<Sources>(EditorPrefs.GetString(Key, "{}")) ?? new Sources();
            sources.guids ??= new List<string>();
            EditorApplication.playModeStateChanged += OnPlayState;
        }

        void OnDisable()
        {
            EditorApplication.playModeStateChanged -= OnPlayState;
            job?.Dispose();
        }

        void OnPlayState(PlayModeStateChange state)
        {
            if (state == PlayModeStateChange.ExitingEditMode && Busy) Cancel();
        }

        void Cancel()
        {
            job?.Dispose();
            status = "Оновлення скасовано.";
        }

        void SaveSources() => EditorPrefs.SetString(Key, JsonUtility.ToJson(sources));

        public void AddSources(IEnumerable<UnityEngine.Object> assets)
        {
            if (Busy) return;
            foreach (var asset in assets)
            {
                string path = AssetDatabase.GetAssetPath(asset);
                if (!AssetDatabase.IsValidFolder(path) && !AssetCatalogExporter.IsPrefab(path)) continue;
                string guid = AssetDatabase.AssetPathToGUID(path);
                if (!sources.guids.Contains(guid)) sources.guids.Add(guid);
            }
            SaveSources();
            Repaint();
        }

        void OnGUI()
        {
            EditorGUILayout.LabelField("Джерела каталогу", EditorStyles.boldLabel);
            bool editable = !Busy && !EditorApplication.isPlayingOrWillChangePlaymode;
            using (new EditorGUI.DisabledScope(!editable))
            {
                var drop = GUILayoutUtility.GetRect(0, 50, GUILayout.ExpandWidth(true));
                GUI.Box(drop, "Перетягніть сюди папки або префаби з Project");
                var e = Event.current;
                if (editable && drop.Contains(e.mousePosition) &&
                    (e.type == EventType.DragUpdated || e.type == EventType.DragPerform))
                {
                    DragAndDrop.visualMode = DragAndDropVisualMode.Copy;
                    if (e.type == EventType.DragPerform)
                    {
                        DragAndDrop.AcceptDrag();
                        AddSources(DragAndDrop.objectReferences);
                    }
                    e.Use();
                }
                if (GUILayout.Button("Додати вибране з Project")) AddSources(Selection.objects);
                scroll = EditorGUILayout.BeginScrollView(scroll);
                for (int i = 0; i < sources.guids.Count; i++)
                {
                    using (new EditorGUILayout.HorizontalScope())
                    {
                        string path = AssetDatabase.GUIDToAssetPath(sources.guids[i]);
                        EditorGUILayout.LabelField(string.IsNullOrEmpty(path) ? "Джерело видалене" : path, EditorStyles.wordWrappedMiniLabel);
                        if (GUILayout.Button("×", GUILayout.Width(26)))
                        {
                            sources.guids.RemoveAt(i--);
                            SaveSources();
                        }
                    }
                }
                EditorGUILayout.EndScrollView();
                if (GUILayout.Button("Оновити каталог")) StartExport();
            }
            if (Busy)
            {
                EditorGUI.ProgressBar(EditorGUILayout.GetControlRect(), total == 0 ? 0 : (float)done / total, $"{done} / {total}");
                if (GUILayout.Button("Скасувати")) Cancel();
            }
            if (!string.IsNullOrEmpty(status)) EditorGUILayout.HelpBox(status, MessageType.Info);
            string index = Path.Combine(AssetCatalogExporter.Folder, "index.html");
            if (File.Exists(index) && GUILayout.Button("Відкрити каталог")) Application.OpenURL(new Uri(index).AbsoluteUri);
        }

        public void StartExport()
        {
            if (Busy || EditorApplication.isPlayingOrWillChangePlaymode) return;
            done = total = 0;
            status = null;
            bool failed = false;
            var routine = AssetCatalogExporter.Export(sources.guids.ToArray(), AssetCatalogExporter.Folder,
                (count, length) => { done = count; total = length; });
            job = new EditorBatch(routine, () =>
            {
                if (!Busy && !failed) status = $"Префабів у каталозі: {done}";
                Repaint();
            }, error => { failed = true; status = error.Message; Debug.LogException(error); });
        }
    }
}
