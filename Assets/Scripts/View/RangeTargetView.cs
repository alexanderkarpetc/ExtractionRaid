using TMPro;
using UnityEngine;

namespace View
{
    // The collider and navigation obstacle stay on the stationary root.
    [DisallowMultipleComponent]
    public sealed class RangeTargetView : MonoBehaviour
    {
        public Transform Visual;
        public TextMeshPro Scoreboard;
        public float SwingDegrees = 15f;
        public float PivotHeight = 0.25f;

        const float Duration = 0.62f;
        Vector3 _restPosition;
        Quaternion _restRotation;
        float _remaining;

        public static RangeTargetView FindActive(Collider hit) =>
            hit.TryGetComponent<RangeTargetView>(out var target) && target.isActiveAndEnabled ? target : null;

        void Awake()
        {
            _restPosition = Visual.localPosition;
            _restRotation = Visual.localRotation;
        }

        int _displayedDps = -1;

        void LateUpdate()
        {
            if (!Scoreboard || !ApplicationCore.App.IsInitialized) return;
            int dps = Mathf.RoundToInt(ApplicationCore.App.Instance.RaidSession?.RaidState.RangeDps ?? 0f);
            if (_displayedDps == dps) return;
            _displayedDps = dps;
            string text = $"DPS {dps}";
            if (Scoreboard.text != text) Scoreboard.text = text;
        }

        public void React()
        {
            _remaining = Duration;
            Pose(1f);
        }

        void Update()
        {
            if (_remaining <= 0f) return;
            _remaining = Mathf.Max(0f, _remaining - Time.deltaTime);
            float t = 1f - _remaining / Duration;
            Pose(Mathf.Cos(t * Mathf.PI * 4f) * (1f - t) * (1f - t));
        }

        void Pose(float amount)
        {
            var turn = Quaternion.AngleAxis(amount * SwingDegrees, Vector3.right);
            var pivot = Vector3.up * PivotHeight;
            Visual.SetLocalPositionAndRotation(pivot + turn * (_restPosition - pivot), turn * _restRotation);
        }

        void OnDisable()
        {
            if (_remaining > 0f && Visual) Pose(0f);
            _remaining = 0f;
        }
    }
}
