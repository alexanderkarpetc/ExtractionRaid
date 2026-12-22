using ApplicationCore;
using Constants;
using Dev;
using UnityEngine;
using UnityEngine.Rendering;

namespace View.FogOfWar
{
    /// <summary>
    /// Orchestrates the Fog of War rendering pipeline:
    /// 1. Drives ray sweep + mesh rebuild each frame
    /// 2. Draws the mesh into the visibility RenderTexture from the main camera's viewpoint
    /// 3. Exposes visibility RT as global shader texture
    ///
    /// Created by PlayerPresenter.SpawnView(), destroyed in Dispose().
    /// No singleton (architecture rule 12).
    ///
    /// Runs after AppBootstrap (1000) and the camera, so the mask matches this frame's view.
    /// </summary>
    [DefaultExecutionOrder(1100)]
    public class FogOfWarController : MonoBehaviour
    {
        const string GlobalTextureName = "_FoWVisibility";

        static readonly int FoWPrevBlurredId = Shader.PropertyToID("_FoWPrevBlurred");
        // Sniper-scope screen-space circle (drawn crisply in the composite, NOT the blurred mask).
        static readonly int ScopeBlackoutId  = Shader.PropertyToID("_FoWScopeBlackout"); // 0..1 scoped amount
        static readonly int ScopeCenterId    = Shader.PropertyToID("_ScopeCenter");      // screen UV (xy)
        static readonly int ScopeRadiusId    = Shader.PropertyToID("_ScopeRadius");      // UV height-fraction
        static readonly int ScopeRingId      = Shader.PropertyToID("_ScopeRing");        // ring thickness (UV)
        static readonly int ScopeDarkId      = Shader.PropertyToID("_ScopeDark");        // outside darkening 0..1
        static readonly int ScopeRingBrightId = Shader.PropertyToID("_ScopeRingBright"); // ring highlight
        static readonly int ScreenAspectId   = Shader.PropertyToID("_ScreenAspect");     // width/height

        // Scope reticle visuals live in DevCheats.Scope (friendly grouped editor).

        CommandBuffer _maskCmd;
        RenderTexture _rawRT;         // visibility mask; no depth, RenderGraph import rejects color + depth
        RenderTexture _blurredRT;     // persistent for temporal blend
        FOVMeshBuilder _meshBuilder;
        Material _fovMeshMaterial;
        Collider[] _playerColliders;
        Transform _playerTransform;
        bool _initialized;
        int _currentRTScale;

        public void Initialize(Transform playerTransform)
        {
            _playerTransform = playerTransform;
            _playerColliders = playerTransform.GetComponentsInChildren<Collider>();

            CreateRenderTexture(DevCheats.FoWRTScale);
            _maskCmd = new CommandBuffer { name = "FogOfWar Visibility Mask" };
            CreateMeshBuilder();
            ExcludeFOVLayerFromMainCamera();

            _initialized = true;
        }

        void CreateRenderTexture(int scale)
        {
            if (_rawRT != null) _rawRT.Release();

            // Match screen aspect ratio so UV mapping aligns 1:1 with main camera
            var mainCam = Camera.main;
            float aspect = mainCam != null ? mainCam.aspect : 16f / 9f;
            int w = Mathf.Max(scale, 64);
            int h = Mathf.Max(Mathf.RoundToInt(w / aspect), 64);
            // Force Linear (not sRGB!) — visibility mask must stay in linear space.
            // R8 may not be supported on all GPUs; Unity auto-falls back to ARGB32,
            // but without Linear flag the fallback would be sRGB → broken visibility values.
            _rawRT = new RenderTexture(w, h, 0, RenderTextureFormat.R8, RenderTextureReadWrite.Linear)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                name = "FOW_RawVisibility"
            };

            if (_blurredRT != null) _blurredRT.Release();
            _blurredRT = new RenderTexture(w, h, 0, RenderTextureFormat.R8, RenderTextureReadWrite.Linear)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                name = "FOW_BlurredPersistent"
            };

            _currentRTScale = scale;
        }

        void CreateMeshBuilder()
        {
            var meshGo = new GameObject("FOVMesh");
            meshGo.transform.SetParent(_playerTransform, false);
            meshGo.layer = LayerMask.NameToLayer("FOV");

            meshGo.AddComponent<MeshFilter>();
            var renderer = meshGo.AddComponent<MeshRenderer>();
            // Custom minimal shader — outputs pure white, no keywords/variants to worry about
            var shader = Shader.Find("FogOfWar/Visibility");
            if (shader == null)
            {
                Debug.LogError("[FoW] Cannot find 'FogOfWar/Visibility' shader! Falling back to URP/Unlit.");
                shader = Shader.Find("Universal Render Pipeline/Unlit");
            }

            _fovMeshMaterial = new Material(shader);
            renderer.material = _fovMeshMaterial;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;

            _meshBuilder = meshGo.AddComponent<FOVMeshBuilder>();
        }

        // Pushes the sniper-scope screen-space circle uniforms to the composite shader. The
        // circle is drawn crisply in the composite (screen space, procedural SDF) rather than
        // baked into the blurred visibility mask — that kept it a sharp scope ring instead of a
        // soft "floodlight" blob. Centered on the cursor; darkens everything outside.
        void UpdateScopeUniforms(State.PlayerEntityState player)
        {
            float scopeReveal = player != null ? Mathf.Clamp01(player.ScopeReveal) : 0f;

            // Anchor the scope circle to the crosshair dot — AimVisualPoint projected to screen
            // (CrosshairPresenter uses this too, so circle and dot never split). The scope "lag" now lives in the aim
            // itself (AimingSystem slows WeaponAimPoint under scope by ergo), so the circle, dot
            // and bullet all lag together as one — no separate view-side smoothing needed here.
            Vector2 centerUV = new Vector2(0.5f, 0.5f);
            var cam = Camera.main;
            if (cam != null && player != null && Screen.width > 0 && Screen.height > 0)
            {
                var sp = cam.WorldToScreenPoint(player.AimVisualPoint);
                centerUV = new Vector2(sp.x / Screen.width, sp.y / Screen.height);
            }
            float aspect = Screen.height > 0 ? (float)Screen.width / Screen.height : 16f / 9f;

            Shader.SetGlobalFloat(ScopeBlackoutId, scopeReveal);
            Shader.SetGlobalVector(ScopeCenterId, new Vector4(centerUV.x, centerUV.y, 0f, 0f));
            Shader.SetGlobalFloat(ScopeRadiusId, DevCheats.ScopeCircleRadius);
            Shader.SetGlobalFloat(ScopeRingId, DevCheats.ScopeRingThickness);
            Shader.SetGlobalFloat(ScopeDarkId, DevCheats.ScopeCircleDark);
            Shader.SetGlobalFloat(ScopeRingBrightId, DevCheats.ScopeRingBright);
            Shader.SetGlobalFloat(ScreenAspectId, aspect);
        }

        void ExcludeFOVLayerFromMainCamera()
        {
            var mainCam = Camera.main;
            if (mainCam != null)
            {
                int fovLayer = LayerMask.NameToLayer("FOV");
                if (fovLayer >= 0)
                    mainCam.cullingMask &= ~(1 << fovLayer);
            }
        }

        void LateUpdate()
        {
            if (!_initialized) return;
            // Fog of war is a combat-map mechanic. In the safe hub it only darkens the
            // scene, so disable it there — reuse the same "off" path (white mask =
            // no fog pass recorded) as the DevCheats gate, letting bunker lighting
            // read at full brightness.
            bool inHideout = App.IsInitialized && App.Instance.IsInHideout;
            if (inHideout || !DevCheats.FOVEnabled || !DevCheats.FogOfWarEnabled)
            {
                Shader.SetGlobalFloat(ScopeBlackoutId, 0f);
                // Not a RenderTexture, so FogOfWarFeature records no pass
                Shader.SetGlobalTexture(GlobalTextureName, Texture2D.whiteTexture);
                return;
            }

            // Recreate RT if resolution changed in DevCheats
            if (_currentRTScale != DevCheats.FoWRTScale)
                CreateRenderTexture(DevCheats.FoWRTScale);

            var player = App.Instance?.RaidSession?.RaidState?.PlayerEntity;

            RebuildVisibilityMesh();
            DrawVisibilityMask();
            UpdateScopeUniforms(player);
            Shader.SetGlobalTexture(GlobalTextureName, _rawRT);
            Shader.SetGlobalTexture(FoWPrevBlurredId, _blurredRT);
        }

        void RebuildVisibilityMesh()
        {
            if (_meshBuilder == null || _playerTransform == null) return;

            var endpoints = FOVRaySweep.Sweep(
                _playerTransform.position,
                _playerTransform.forward,
                DevCheats.FOVNearRadius,
                DevCheats.FOVFarRadius,
                DevCheats.FOVAngle,
                DevCheats.FOVRayStep,
                BotConstants.VisionBlockingMask,
                _playerColliders);

            _meshBuilder.RebuildMesh(endpoints);
        }

        // One mesh draw. A second URP camera for this mask cost a full pipeline pass per frame.
        void DrawVisibilityMask()
        {
            var mainCam = Camera.main;
            if (mainCam == null || _meshBuilder == null) return;

            _maskCmd.Clear();
            _maskCmd.SetRenderTarget(_rawRT);
            _maskCmd.ClearRenderTarget(false, true, Color.black);
            _maskCmd.SetViewProjectionMatrices(mainCam.worldToCameraMatrix, mainCam.projectionMatrix);
            _maskCmd.DrawMesh(_meshBuilder.Mesh, _meshBuilder.transform.localToWorldMatrix,
                _fovMeshMaterial, 0, 0);
            Graphics.ExecuteCommandBuffer(_maskCmd);
        }

        void OnDestroy()
        {
            _maskCmd?.Release();
            _maskCmd = null;

            if (_rawRT != null)
            {
                _rawRT.Release();
                _rawRT = null;
            }

            if (_blurredRT != null)
            {
                _blurredRT.Release();
                _blurredRT = null;
            }

            if (_fovMeshMaterial != null)
                Destroy(_fovMeshMaterial);

            Shader.SetGlobalFloat(ScopeBlackoutId, 0f);
            Shader.SetGlobalTexture(GlobalTextureName, Texture2D.whiteTexture);
        }
    }
}
