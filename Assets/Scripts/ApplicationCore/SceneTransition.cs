using System;
using Cysharp.Threading.Tasks;
using UnityEngine;
using UnityEngine.SceneManagement;
using View.UI;

namespace ApplicationCore
{
    internal static class SceneTransition
    {
        public static async UniTask Load(string scene, string destination,
            Action beforeLoad = null, Action afterLoad = null, Action prepareRaid = null)
        {
            if (UnityEngine.Object.FindFirstObjectByType<SceneLoadingScreen>() != null) return;
            if (!Application.CanStreamedLevelBeLoaded(scene))
                throw new ArgumentException($"Scene is unavailable: {scene}", nameof(scene));

            var screen = new GameObject("Scene loading").AddComponent<SceneLoadingScreen>();
            UnityEngine.Object.DontDestroyOnLoad(screen.gameObject);
            var priority = Application.backgroundLoadingPriority;
            AsyncOperation operation = null;
            try
            {
                screen.Show(destination);
                // Give UI Toolkit a layout and render pass before teardown and scene I/O.
                await UniTask.NextFrame(PlayerLoopTiming.LastPostLateUpdate);
                beforeLoad?.Invoke();
                await UniTask.NextFrame();
                Application.backgroundLoadingPriority = ThreadPriority.Low;
                // Retire the previous world before activation, without a global
                // asset sweep on the same frame as the large raid hierarchy.
                var previous = SceneManager.GetActiveScene();
                bool staged = prepareRaid != null && previous.name == App.HideoutSceneName
                    && SceneManager.sceneCount == 1;
                Scene staging = default;
                if (staged)
                {
                    staging = SceneManager.CreateScene("Loading");
                    SceneManager.SetActiveScene(staging);
                    await SceneManager.UnloadSceneAsync(previous);
                    await UniTask.NextFrame();
                }
                operation = SceneManager.LoadSceneAsync(scene, staged ? LoadSceneMode.Additive : LoadSceneMode.Single);
                operation.allowSceneActivation = false;
                while (operation.progress < .9f || screen.Elapsed < 1.25f)
                {
                    screen.Progress = operation.progress;
                    await UniTask.NextFrame();
                }
                screen.Progress = .9f;
                operation.allowSceneActivation = true;
                await operation;
                if (staged)
                {
                    var level = SceneManager.GetSceneByName(scene);
                    SceneManager.SetActiveScene(level);
                    // Preserve roots spawned by Awake while the staging scene was active.
                    SceneManager.MergeScenes(staging, level);
                    await UniTask.NextFrame();
                    prepareRaid();
                }
                if (afterLoad != null) await UniTask.NextFrame();
                afterLoad?.Invoke();
                screen.Progress = 1f;
                await UniTask.NextFrame();
                while (screen && !screen.FadeOut()) await UniTask.NextFrame();
            }
            finally
            {
                Application.backgroundLoadingPriority = priority;
                if (operation != null && !operation.isDone) operation.allowSceneActivation = true;
                if (screen) UnityEngine.Object.Destroy(screen.gameObject);
            }
        }
    }
}
