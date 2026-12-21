using Session;
using UnityEngine;

namespace View.Audio.Ambience
{
    /// <summary>
    /// Owns the single AudioListener. It sits above the player at camera height, so every
    /// existing sound projected onto the camera plane keeps its height while distance and
    /// panning are measured from the player rather than from the offset camera. Yaw follows the
    /// camera so left/right still match the screen. The camera's own listener is disabled while
    /// this one is active and restored on Dispose.
    /// </summary>
    public sealed class AudioListenerPresenter
    {
        readonly AmbienceConfig _config;
        GameObject _root;
        AudioListener _listener;
        AudioListener _suppressed;
        Camera _camera;

        public AudioListenerPresenter(AmbienceConfig config) => _config = config;

        public void LateTick(RaidSession session)
        {
            var camera = Camera.main;
            var player = session?.RaidState?.PlayerEntity;
            if (!_config.ListenerFollowsPlayer || camera == null || player == null)
            {
                Release();
                return;
            }

            if (_root == null)
            {
                _root = new GameObject("[AudioListener]");
                Object.DontDestroyOnLoad(_root);
                _listener = _root.AddComponent<AudioListener>();
                _listener.enabled = false;
            }

            if (camera != _camera)
            {
                RestoreSuppressed();
                _camera = camera;
            }
            if (_suppressed == null)
            {
                var cameraListener = camera.GetComponent<AudioListener>();
                if (cameraListener != null && cameraListener.enabled)
                {
                    cameraListener.enabled = false;
                    _suppressed = cameraListener;
                }
            }

            var camTransform = camera.transform;
            var position = player.Position;
            position.y = camTransform.position.y;
            _root.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, camTransform.eulerAngles.y, 0f));
            _listener.enabled = true;
        }

        void Release()
        {
            if (_listener != null) _listener.enabled = false;
            RestoreSuppressed();
            _camera = null;
        }

        void RestoreSuppressed()
        {
            if (_suppressed != null) _suppressed.enabled = true;
            _suppressed = null;
        }

        public void Dispose()
        {
            RestoreSuppressed();
            if (_root != null) Object.Destroy(_root);
            _root = null;
            _listener = null;
            _camera = null;
        }
    }
}
