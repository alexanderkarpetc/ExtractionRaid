using UnityEngine;

namespace View
{
    /// <summary>Drives the cat's in-place clips, including when a parent moves the prefab.</summary>
    [DisallowMultipleComponent, RequireComponent(typeof(Animator))]
    public sealed class CatLocomotionView : MonoBehaviour
    {
        static readonly int SpeedX = Animator.StringToHash("SpeedX");
        static readonly int SpeedY = Animator.StringToHash("SpeedY");
        static readonly int Moving = Animator.StringToHash("Moving");

        [System.Serializable]
        struct Sole
        {
            public Transform Foot;
            public Vector3[] Points;
        }

        [SerializeField] Transform _hips;
        [SerializeField] Sole[] _soles;

        Animator _animator;
        Vector3 _previousPosition;
        float _remainingRunTime;

        void OnEnable()
        {
            _animator = GetComponent<Animator>();
            _previousPosition = transform.position;
            _remainingRunTime = 0f;
        }

        void Update()
        {
            var position = transform.position;
            var delta = position - _previousPosition;
            _previousPosition = position;
            delta.y = 0f;

            float dt = Time.deltaTime;
            if (dt <= 0f || !_animator.isActiveAndEnabled) return;

            // CharacterBody supplies normalized local velocity. Standalone instances
            // can also move without a CharacterBody, e.g. under a moving parent.
            float x = _animator.GetFloat(SpeedX);
            float y = _animator.GetFloat(SpeedY);
            float minimumStep = 0.1f * dt;
            bool moving = delta.sqrMagnitude > minimumStep * minimumStep || x * x + y * y > 0.01f;

            // Bridge frames between physics ticks without restarting the blend.
            _remainingRunTime = moving ? 0.05f : Mathf.Max(0f, _remainingRunTime - dt);
            _animator.SetBool(Moving, _remainingRunTime > 0f);
        }

        // Blending the joint rotations can straighten the knee enough to put
        // a boot below the prefab's floor. Only lift the visual skeleton.
        void LateUpdate()
        {
            if (!_hips || !_animator.isActiveAndEnabled || !_animator.IsInTransition(0)) return;

            var toLocal = transform.worldToLocalMatrix;
            float lowest = 0f;
            foreach (var sole in _soles)
            {
                var footToLocal = toLocal * sole.Foot.localToWorldMatrix;
                foreach (var point in sole.Points)
                    lowest = Mathf.Min(lowest, footToLocal.MultiplyPoint3x4(point).y);
            }

            if (lowest < 0f)
                _hips.position += transform.TransformVector(Vector3.down * lowest);
        }
    }
}
