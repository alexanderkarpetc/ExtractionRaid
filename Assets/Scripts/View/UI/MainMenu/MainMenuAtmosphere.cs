using UnityEngine;

namespace View.UI.MainMenu
{
    public partial class MainMenuController
    {
        public enum Backdrop { Camp, Station }
        [Header("Main menu background")]
        [SerializeField, Tooltip("Camp = animated mountain campsite. Station = original railway station.")]
        Backdrop backdrop = Backdrop.Camp;
        public Backdrop CurrentBackdrop { get => backdrop; set => backdrop = value; }

        Backdrop _appliedBackdrop;
        Material _stationMaterial, _campMaterial;
        Texture2D _camp;

        bool PrepareCamp()
        {
            if (backdrop != Backdrop.Camp) return false;
            if (_campMaterial && _camp) return true;
            const string path = "UI/MainMenu/";
            _camp = Resources.Load<Texture2D>(path + "Camp");
            var shader = Resources.Load<Shader>(path + "CampAtmosphere");
            var moon = Resources.Load<Texture2D>(path + "Moon");
            var layers = Resources.Load<Texture2D>(path + "CampLayers");
            if (!_camp || !shader || !shader.isSupported || !moon || !layers) return false;
            _campMaterial = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
            _campMaterial.SetTexture("_Moon", moon);
            _campMaterial.SetTexture("_Layers", layers);
            return true;
        }

        [Header("Camp particles")]
        [SerializeField, Tooltip("Camera child following the fire pit. Author effects under Campfire.")]
        Transform campFX;

        // Fire pit in CampAtmosphere's design coordinates, converted to bottom-left UV.
        public static Vector2 CampfireViewport(Rect frame, float width, float height) =>
            Rect.PointToNormalized(frame, new Vector2(width * (752f / 1376), height * (138f / 768)));

        void SyncSceneFX(Camera cam, bool camp)
        {
            if (camp && campFX)
            {
                var uv = CampfireViewport(_frameSprite.rect, _camp.width, _camp.height);
                float depth = campFX.localPosition.z;
                var position = cam.ViewportToWorldPoint(new Vector3(uv.x, uv.y, depth));
                float height = cam.orthographic ? 2 * cam.orthographicSize
                    : 2 * depth * Mathf.Tan(.5f * cam.fieldOfView * Mathf.Deg2Rad);
                var scale = Vector3.one * (height * _camp.height / _frameSprite.rect.height / ReferenceHeight);
                if (campFX.position != position) campFX.position = position;
                if (campFX.localScale != scale) campFX.localScale = scale;
            }
            if (!camp) FitStationFX(cam);
            if (campFX && campFX.gameObject.activeSelf != camp) campFX.gameObject.SetActive(camp);
            if (stationFX && stationFX.gameObject.activeSelf == camp) stationFX.gameObject.SetActive(!camp);
        }

        const float ReferenceHeight = 11.547005f; // 60 degree FOV at distance 10

        [Header("Station particles")]
        [SerializeField] Transform stationFX;
        [SerializeField] ParticleSystem steamLeft;
        [SerializeField] ParticleSystem steamRight;

        ParticleSystem _activeSteam;
        float _steamClock;

        // Station emitters are authored at 16:9. Only the parent follows the
        // backdrop crop, leaving the local transforms and particle modules editable.
        void FitStationFX(Camera cam)
        {
            if (!stationFX) return;
            const float aspect = 16f / 9f;
            var pos = stationFX.localPosition;
            float height = cam.orthographic ? 2 * cam.orthographicSize
                : 2 * pos.z * Mathf.Tan(.5f * cam.fieldOfView * Mathf.Deg2Rad);
            float fullHeight = height * Mathf.Max(1, cam.aspect / aspect);
            pos.x = (fullHeight * aspect - height * cam.aspect) * .5f;
            stationFX.localPosition = pos;
            stationFX.localScale = Vector3.one * (fullHeight / ReferenceHeight);
        }

        int SelectSteamPort(int variant)
        {
            var cam = Camera.main;
            var port = variant == 0 ? steamLeft : steamRight;
            if (cam && !PortVisible(cam, port))
            {
                var other = variant == 0 ? steamRight : steamLeft;
                if (PortVisible(cam, other))
                {
                    port = other;
                    variant = 1 - variant;
                }
            }
            if (!port || !port.gameObject.activeInHierarchy) return variant;
            _activeSteam = port;
            _steamClock = 0;
            if (cam)
            {
                float x = cam.WorldToViewportPoint(port.transform.position).x;
                _station.panStereo = Mathf.Clamp(2 * x - 1, -.85f, .85f);
            }
            return variant;
        }

        static bool PortVisible(Camera cam, ParticleSystem port)
        {
            if (!port || !port.gameObject.activeInHierarchy) return false;
            var p = cam.WorldToViewportPoint(port.transform.position);
            return p.z > 0 && p.x >= 0 && p.x <= 1 && p.y >= 0 && p.y <= 1;
        }

        void SyncSteam()
        {
            if (!_activeSteam) return;
            if (!_station.isPlaying || _lastEvent != 1)
            {
                StopSteam();
                return;
            }
            // Advance Shuriken on the clip clock. Pitch changes and muted audio
            // keep the same emission timing without changing the authored curves.
            float now = _station.time;
            if (now <= _steamClock) return;
            _activeSteam.Simulate(now - _steamClock, true, _steamClock == 0, false);
            _steamClock = now;
        }

        void StopSteam()
        {
            if (_activeSteam)
                _activeSteam.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            _activeSteam = null;
        }
    }
}
