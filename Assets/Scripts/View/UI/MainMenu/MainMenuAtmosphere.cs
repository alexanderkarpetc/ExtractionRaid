using UnityEngine;

namespace View.UI.MainMenu
{
    public partial class MainMenuController
    {
        [Header("Station particles")]
        [SerializeField] Transform stationFX;
        [SerializeField] ParticleSystem steamLeft;
        [SerializeField] ParticleSystem steamRight;

        ParticleSystem _activeSteam;
        float _steamClock;

        // The three emitters are authored at 16:9. Only the parent follows the
        // backdrop crop, leaving the local transforms and particle modules editable.
        void FitStationFX(Camera cam)
        {
            if (!stationFX || !Application.IsPlaying(gameObject)) return;
            const float referenceHeight = 11.547005f; // 60 degree FOV at distance 10
            const float aspect = 16f / 9f;
            var pos = stationFX.localPosition;
            float height = cam.orthographic ? 2 * cam.orthographicSize
                : 2 * pos.z * Mathf.Tan(.5f * cam.fieldOfView * Mathf.Deg2Rad);
            float fullHeight = height * Mathf.Max(1, cam.aspect / aspect);
            pos.x = (fullHeight * aspect - height * cam.aspect) * .5f;
            stationFX.localPosition = pos;
            stationFX.localScale = Vector3.one * (fullHeight / referenceHeight);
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
