using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace SceneBuilder.Editor
{
    public sealed class SceneBuilderWindow : EditorWindow
    {
        const float ListWidth = 170f;
        const float ThumbWidth = 240f;

        [SerializeField] int selected;
        Vector2 listScroll, scroll;
        Texture2D[] previews = Array.Empty<Texture2D>();

        SceneRecipe Recipe => SceneRecipe.All[Mathf.Clamp(selected, 0, SceneRecipe.All.Length - 1)];
        static string ProjectPath(string relative) => Path.GetFullPath(Path.Combine(Application.dataPath, "..", relative));
        bool IsOpen => SceneManager.GetActiveScene().path == Recipe.ScenePath;

        [MenuItem("Tools/Level Design/Scene Builder")]
        static void Open() => GetWindow<SceneBuilderWindow>("Scene Builder").minSize = new Vector2(460f, 320f);

        void OnEnable()
        {
            EditorSceneManager.activeSceneChangedInEditMode += SceneChanged;
            LoadPreviews();
        }

        void OnDisable()
        {
            EditorSceneManager.activeSceneChangedInEditMode -= SceneChanged;
            ClearPreviews();
        }

        void SceneChanged(Scene previous, Scene next) => Repaint();

        void OnGUI()
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                DrawList();
                DrawRecipe();
            }
        }

        void DrawList()
        {
            using (var view = new EditorGUILayout.ScrollViewScope(listScroll, EditorStyles.helpBox,
                       GUILayout.Width(ListWidth), GUILayout.ExpandHeight(true)))
            {
                listScroll = view.scrollPosition;
                GUILayout.Label("Levels", EditorStyles.boldLabel);
                for (int i = 0; i < SceneRecipe.All.Length; i++)
                {
                    bool current = SceneRecipe.All[i] == Recipe;
                    if (GUILayout.Toggle(current, SceneRecipe.All[i].Name, "Button", GUILayout.Height(26f)) && !current)
                    {
                        selected = i;
                        LoadPreviews();
                        GUIUtility.ExitGUI();
                    }
                }
            }
        }

        void DrawRecipe()
        {
            var recipe = Recipe;
            bool exists = File.Exists(ProjectPath(recipe.ScenePath));
            using var view = new EditorGUILayout.ScrollViewScope(scroll);
            scroll = view.scrollPosition;

            GUILayout.Label(recipe.Name, EditorStyles.largeLabel);
            GUILayout.Label(recipe.Description, EditorStyles.wordWrappedLabel);
            EditorGUILayout.LabelField("Scene", exists ? recipe.ScenePath : "Not built yet");
            EditorGUILayout.Space();

            using (new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode))
            {
                if (GUILayout.Button(exists ? "Rebuild and Render" : "Build and Render", GUILayout.Height(32f)))
                    Later(() => Build(recipe, true));
                using (new EditorGUILayout.HorizontalScope())
                {
                    if (GUILayout.Button(exists ? "Rebuild Only" : "Build Only")) Later(() => Build(recipe, false));
                    using (new EditorGUI.DisabledScope(!exists || IsOpen))
                        if (GUILayout.Button("Open Scene")) Later(() => OpenScene(recipe));
                    using (new EditorGUI.DisabledScope(!IsOpen))
                        if (GUILayout.Button("Render")) Later(() => Render(recipe));
                    using (new EditorGUI.DisabledScope(!Directory.Exists(ProjectPath(recipe.RenderFolder))))
                        if (GUILayout.Button("Show Files")) EditorUtility.RevealInFinder(ProjectPath(recipe.RenderFolder));
                    using (new EditorGUI.DisabledScope(!Directory.Exists(ProjectPath(recipe.RenderFolder))))
                        if (GUILayout.Button("Delete Renders")) Later(() => DeleteRenders(recipe));
                }
            }
            if (exists)
                EditorGUILayout.HelpBox("Rebuilding replaces the whole scene, including manual edits.", MessageType.Info);
            DrawPreviews(recipe);
        }

        void DrawPreviews(SceneRecipe recipe)
        {
            EditorGUILayout.Space();
            GUILayout.Label(IsOpen ? "Renders (click to look there in the Scene view)" : "Renders", EditorStyles.boldLabel);
            int columns = Mathf.Max(1, Mathf.FloorToInt((position.width - ListWidth - 30f) / (ThumbWidth + 6f)));
            for (int i = 0; i < recipe.Shots.Length; i += columns)
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    for (int j = i; j < Mathf.Min(i + columns, recipe.Shots.Length); j++)
                    {
                        using (new EditorGUILayout.VerticalScope(GUILayout.Width(ThumbWidth)))
                        {
                            var rect = GUILayoutUtility.GetRect(ThumbWidth, ThumbWidth * 0.625f, GUILayout.ExpandWidth(false));
                            var image = j < previews.Length ? previews[j] : null;
                            if (image) GUI.DrawTexture(rect, image, ScaleMode.ScaleToFit);
                            else GUI.Box(rect, "No render");
                            if (IsOpen)
                            {
                                EditorGUIUtility.AddCursorRect(rect, MouseCursor.Link);
                                if (GUI.Button(rect, GUIContent.none, GUIStyle.none)) LookAt(recipe.Shots[j]);
                            }
                            GUILayout.Label(recipe.Shots[j].Name, EditorStyles.miniLabel);
                        }
                    }
                    GUILayout.FlexibleSpace();
                }
            }
        }

        // Scene changes and dialogs must not run in the middle of an IMGUI layout pass.
        static void Later(Action action) => EditorApplication.delayCall += () => action();

        void Build(SceneRecipe recipe, bool render)
        {
            if (!recipe.Build()) return;
            // Let ambient lighting and prefab callbacks settle before capturing.
            if (render) Later(() => Render(recipe));
            if (this) Repaint();
        }

        void Render(SceneRecipe recipe)
        {
            // The scene may have been switched between the click and this call.
            if (SceneManager.GetActiveScene().path != recipe.ScenePath) return;
            recipe.Render();
            if (!this) return;
            LoadPreviews();
            Repaint();
        }

        // Only the numbered shots, including ones a recipe no longer has. Other files stay.
        void DeleteRenders(SceneRecipe recipe)
        {
            string folder = ProjectPath(recipe.RenderFolder);
            if (!Directory.Exists(folder)) return;
            foreach (string file in Directory.GetFiles(folder, "*.png"))
            {
                string name = Path.GetFileName(file);
                if (name.Length > 3 && char.IsDigit(name[0]) && char.IsDigit(name[1]) && name[2] == '_')
                    File.Delete(file);
            }
            if (Directory.GetFileSystemEntries(folder).Length == 0) Directory.Delete(folder);
            if (!this) return;
            LoadPreviews();
            Repaint();
        }

        static void OpenScene(SceneRecipe recipe)
        {
            if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) EditorSceneManager.OpenScene(recipe.ScenePath);
        }

        static void LookAt(SceneShot shot)
        {
            var view = SceneView.lastActiveSceneView;
            if (!view) return;
            // SceneView size is the radius that fits the view at the wanted camera distance.
            float size = shot.Distance * Mathf.Sin(view.cameraSettings.fieldOfView * 0.5f * Mathf.Deg2Rad);
            view.LookAt(shot.Target, SceneShot.Rotation, size, false);
            view.Repaint();
        }

        void LoadPreviews()
        {
            ClearPreviews();
            var recipe = Recipe;
            previews = new Texture2D[recipe.Shots.Length];
            for (int i = 0; i < previews.Length; i++)
            {
                string file = Path.Combine(ProjectPath(recipe.RenderFolder), recipe.Shots[i].Name + ".png");
                if (!File.Exists(file)) continue;
                // Hidden flags keep the texture alive when a new scene is opened.
                var image = new Texture2D(2, 2, TextureFormat.RGB24, true) { hideFlags = HideFlags.HideAndDontSave };
                if (image.LoadImage(File.ReadAllBytes(file), true)) previews[i] = image;
                else DestroyImmediate(image);
            }
        }

        void ClearPreviews()
        {
            foreach (var image in previews)
                if (image) DestroyImmediate(image);
            previews = Array.Empty<Texture2D>();
        }
    }
}
