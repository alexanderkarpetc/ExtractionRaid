using UnityEngine;
using UnityEngine.UIElements;
#if UNITY_EDITOR
using UnityEditor;
#endif

namespace View.UI.MainMenu
{
    public partial class MainMenuController
    {
        [SerializeField, Min(.1f), Tooltip("Distance from Main Camera to the background. Place scene effects closer than this.")]
        float backgroundDistance = 12f;

        SpriteRenderer _backplate;
        Sprite _frameSprite;
        float _frameAspect;
        PanelSettings _clearOverride;

        // The panel is composited after the camera. Clearing it would erase the
        // entire station, including its particles, even with a transparent UI root.
        void UseCameraBackground(PanelSettings panel)
        {
            if (_clearOverride != panel) RestorePanelClear();
            if (!panel || !panel.clearColor) return;
            _clearOverride = panel;
            panel.clearColor = false;
        }

        void RestorePanelClear()
        {
            if (_clearOverride) _clearOverride.clearColor = true;
            _clearOverride = null;
        }

        // The camera draws the picture and particles. UI Toolkit stays above both.
        // Keep the original USS image as a fallback if the camera is unavailable.
        void SyncBackdrop(VisualElement tree)
        {
            if (!isActiveAndEnabled || tree.panel == null) return;
            var surface = tree.Q("root");
            var image = tree.Q("backdrop");
            var cam = Camera.main;
            var camp = PrepareCamp();
            var texture = camp ? _camp : background ? background : image.resolvedStyle.backgroundImage.texture;
            if (!texture || !cam || cam.gameObject.scene != gameObject.scene || cam.aspect <= 0 ||
                (cam.cullingMask & 1) == 0)
            {
                ReleaseBackdrop();
                surface.style.backgroundColor = StyleKeyword.Null;
                image.style.opacity = 1;
                image.style.backgroundImage = background ? new StyleBackground(background) : StyleKeyword.Null;
                return;
            }

            if (!_backplate)
            {
                var host = new GameObject("Main menu backdrop") { hideFlags = HideFlags.HideAndDontSave };
                _backplate = host.AddComponent<SpriteRenderer>();
                _stationMaterial = _backplate.sharedMaterial;
                _backplate.sortingOrder = short.MinValue;
                _backplate.allowOcclusionWhenDynamic = false;
            }

            _appliedBackdrop = backdrop;
            _backplate.sharedMaterial = camp ? _campMaterial : _stationMaterial;
            if (stationFX && Application.IsPlaying(gameObject) && stationFX.gameObject.activeSelf == camp)
                stationFX.gameObject.SetActive(!camp);

            // Keep the campsite visible on narrower screens. Station FX are anchored left.
            if (!_frameSprite || _frameSprite.texture != texture || !Mathf.Approximately(_frameAspect, cam.aspect))
            {
                if (_frameSprite) ReleaseTransient(_frameSprite);
                _frameAspect = cam.aspect;
                var rect = BackdropCrop(texture.width, texture.height, _frameAspect, camp);
                _frameSprite = Sprite.Create(texture, rect, Vector2.one * .5f, 100f, 0, SpriteMeshType.FullRect);
                _frameSprite.hideFlags = HideFlags.HideAndDontSave;
                _backplate.sprite = _frameSprite;
            }

            float distance = FrameDistance(cam);
            Vector3 min = cam.ViewportToWorldPoint(new Vector3(0, 0, distance));
            Vector3 max = cam.ViewportToWorldPoint(new Vector3(1, 1, distance));
            Vector3 size = cam.transform.InverseTransformDirection(max - min);
            var bounds = _frameSprite.bounds.size;
            var t = _backplate.transform;
            var center = (min + max) * .5f;
            var scale = new Vector3(size.x / bounds.x, size.y / bounds.y, 1f);
            if (t.position != center || t.rotation != cam.transform.rotation)
                t.SetPositionAndRotation(center, cam.transform.rotation);
            if (t.localScale != scale) t.localScale = scale;
            SyncNewYear(camp);
            if (!camp) FitStationFX(cam);
            surface.style.backgroundColor = Color.clear;
            image.style.opacity = 0;
        }

        public static Rect BackdropCrop(float sourceWidth, float sourceHeight, float aspect, bool camp)
        {
            float height = Mathf.Min(sourceHeight, sourceWidth / aspect);
            float width = Mathf.Min(sourceWidth, height * aspect);
            float left = camp ? (sourceWidth - width) * .79f : 0;
            float bottom = (sourceHeight - height) * .5f;
            // The fire pit is 13% above the bottom. Keep it on ultrawide displays.
            if (camp) bottom = Mathf.Min(bottom, sourceHeight * .09f);
            return new Rect(left, bottom, width, height);
        }

        float FrameDistance(Camera cam) =>
            Mathf.Clamp(backgroundDistance, cam.nearClipPlane + .01f, cam.farClipPlane - .01f);

        void ReleaseBackdrop()
        {
            ReleaseNewYear();
            if (_campMaterial) ReleaseTransient(_campMaterial);
            _campMaterial = null;
            _camp = null;
            if (_backplate) ReleaseTransient(_backplate.gameObject);
            if (_frameSprite) ReleaseTransient(_frameSprite);
            _backplate = null;
            _frameSprite = null;
        }

        static void ReleaseTransient(Object obj)
        {
            if (Application.isPlaying) Destroy(obj);
            else DestroyImmediate(obj);
        }

#if UNITY_EDITOR
        TemplateContainer _preview;
        VisualTreeAsset _previewAsset;
        double _nextPreview;

        // UIDocument can rebuild its root after scene load or a domain reload.
        // ExecuteAlways.Update alone won't retry while the editor is idle.
        void TickPreview()
        {
            double now = EditorApplication.timeSinceStartup;
            if (now < _nextPreview || EditorApplication.isPlayingOrWillChangePlaymode ||
                !this || !isActiveAndEnabled || gameObject.scene != UnityEngine.SceneManagement.SceneManager.GetActiveScene()) return;
            _nextPreview = now + .1;
            if (!_doc || _preview == null || _preview.parent != _doc.rootVisualElement ||
                !_backplate || backdrop != _appliedBackdrop || NewYearChanged ||
                !Mathf.Approximately(_frameAspect, Camera.main ? Camera.main.aspect : 0))
            {
                RefreshPreview();
                EditorApplication.QueuePlayerLoopUpdate();
            }
        }

        void RefreshPreview()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || !gameObject.scene.isLoaded ||
                gameObject.scene != UnityEngine.SceneManagement.SceneManager.GetActiveScene()) return;
            if (!_doc) _doc = GetComponent<UIDocument>();
            var host = _doc.rootVisualElement;
            if (!_doc.isActiveAndEnabled || host == null) return;
            UseCameraBackground(_doc.panelSettings);
            if (!_previewAsset) _previewAsset = Resources.Load<VisualTreeAsset>("UI/MainMenu/MainMenu");
            if (!_previewAsset) return;

            // Clone into the live panel only. Do not change the scene's sourceAsset,
            // register game actions, load preferences or start any audio in edit mode.
            if (_preview == null || _preview.parent != host)
            {
                _preview?.RemoveFromHierarchy();
                _preview = _previewAsset.Instantiate();
                _preview.style.flexGrow = 1;
                host.style.flexGrow = 1;
                host.Add(_preview);
                ConfigureLayout(_preview);
                var resume = _preview.Q<Button>("continueBtn");
                bool hasSave = Save.SaveManager.HasSave();
                resume.SetEnabled(hasSave);
                (hasSave ? resume : _preview.Q<Button>("newGameBtn")).AddToClassList("selected");
            }
            else SyncBackdrop(_preview);
        }

        [ContextMenu("Frame Main Menu in Scene View")]
        void FramePreview()
        {
            var view = SceneView.lastActiveSceneView;
            var cam = Camera.main;
            if (!view || !cam) return;
            var center = cam.ViewportToWorldPoint(new Vector3(.5f, .5f, FrameDistance(cam)));
            var edge = cam.ViewportToWorldPoint(new Vector3(1, 1, FrameDistance(cam)));
            view.LookAt(center, cam.transform.rotation, Vector3.Distance(center, edge) * 1.05f, true);
        }

        void OnDrawGizmos()
        {
            if (Camera.current == null || Camera.current.cameraType != CameraType.SceneView) return;
            VisualElement tree = Application.IsPlaying(gameObject) ? _root : _preview;
            var cam = Camera.main;
            if (tree?.panel == null || !cam || !_backplate) return;
            var surface = tree.Q("root");
            if (surface == null) return;
            var area = surface.worldBound;
            if (!(area.width > 0 && area.height > 0)) return;
            float depth = FrameDistance(cam);
            Vector3 World(float x, float y) => cam.ViewportToWorldPoint(new Vector3(
                (x - area.x) / area.width, 1f - (y - area.y) / area.height, depth));
            void Guide(Rect rect, Color color, string label)
            {
                var corners = new[] { World(rect.xMin, rect.yMin), World(rect.xMax, rect.yMin),
                    World(rect.xMax, rect.yMax), World(rect.xMin, rect.yMax) };
                var fill = color;
                fill.a = label == null ? 0f : .16f;
                Handles.DrawSolidRectangleWithOutline(corners, fill, color);
                if (label != null) Handles.Label(World(rect.xMin + 8, rect.center.y), label);
            }

            Guide(area, Color.white, null);
            foreach (var element in tree.Q("buttons").Children())
                if (element is Button button)
                    Guide(button.worldBound, new Color(1f, .79f, .35f), button.Q<Label>().text);
        }
#endif
    }
}
