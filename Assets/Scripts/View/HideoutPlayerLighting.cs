using UnityEngine;

namespace View
{
    // Scene-local rig. The player is spawned after the hideout scene loads.
    [DisallowMultipleComponent]
    public sealed class HideoutPlayerLighting : MonoBehaviour
    {
        [SerializeField] Transform rig;
        PlayerView _player;
        float _nextSearch;

        void OnDisable()
        {
            if (rig) rig.gameObject.SetActive(false);
        }

        void LateUpdate()
        {
            if (!_player && Time.unscaledTime >= _nextSearch)
            {
                _nextSearch = Time.unscaledTime + .5f;
                _player = FindFirstObjectByType<PlayerView>();
            }

            bool visible = _player && _player.isActiveAndEnabled;
            if (rig.gameObject.activeSelf != visible) rig.gameObject.SetActive(visible);
            if (!visible) return;

            // The hideout has a flat floor, with raised tile in the diner and living quarters.
            var position = _player.transform.position;
            position.y = 0f;
            rig.position = position;
        }
    }
}
