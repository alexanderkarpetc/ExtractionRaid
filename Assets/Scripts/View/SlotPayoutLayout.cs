using UnityEngine;
using UnityEngine.UIElements;

namespace View
{
    [DisallowMultipleComponent]
    public sealed class SlotPayoutLayout : MonoBehaviour
    {
        [Header("Payouts")]
        [Tooltip("Left edge in the 1157 x 637 UI layout. Positive moves right.")]
        [SerializeField] float _positionX = 641f;
        [Tooltip("Top edge in the 1157 x 637 UI layout. Positive moves down.")]
        [SerializeField] float _positionY = 84f;
        [Tooltip("Uniform scale around the center, including the text and balance.")]
        [SerializeField, Range(.25f, 2f)] float _scale = 1f;

        [Header("Slot Machine")]
        [Tooltip("Horizontal position in the slot UI layout. Positive moves right.")]
        [SerializeField] float _machinePositionX = 35f;
        [Tooltip("Vertical position in the slot UI layout. Positive moves down.")]
        [SerializeField] float _machinePositionY;
        [Tooltip("Uniform scale around the center, including the button hit area.")]
        [SerializeField, Range(.25f, 2f)] float _machineScale = 1f;

        Vector3 MachineSettings => new Vector3(_machinePositionX, _machinePositionY, _machineScale);
        VisualElement _machine;

        Vector3 Settings => new Vector3(_positionX, _positionY, _scale);
        VisualElement _panel;
        Vector3 _applied, _appliedMachine;
#if UNITY_EDITOR
        SlotPayoutLayout _source;
        Vector3 _lastSource, _lastSourceMachine;
#endif

        internal void Bind(VisualElement panel, VisualElement machine, GameObject prefab)
        {
            _panel = panel;
            _machine = machine;
#if UNITY_EDITOR
            _source = prefab.GetComponent<SlotPayoutLayout>();
            if (_source)
            {
                _lastSource = _source.Settings;
                _lastSourceMachine = _source.MachineSettings;
            }
#endif
            Apply();
        }

#if UNITY_EDITOR
        // A live instance can be tuned independently. Only sync changed prefab fields.
        void LateUpdate()
        {
            if (_panel == null) return;
            if (_source)
            {
                var next = _source.Settings;
                if (next.x != _lastSource.x) _positionX = next.x;
                if (next.y != _lastSource.y) _positionY = next.y;
                if (next.z != _lastSource.z) _scale = next.z;
                _lastSource = next;

                var machine = _source.MachineSettings;
                if (machine.x != _lastSourceMachine.x) _machinePositionX = machine.x;
                if (machine.y != _lastSourceMachine.y) _machinePositionY = machine.y;
                if (machine.z != _lastSourceMachine.z) _machineScale = machine.z;
                _lastSourceMachine = machine;
            }
            if (!_applied.Equals(Settings) || !_appliedMachine.Equals(MachineSettings)) Apply();
        }
#endif

        void Apply()
        {
            _appliedMachine = MachineSettings;
            ApplyMachine(_machine, _appliedMachine);
            _applied = Settings;
            _panel.style.left = _positionX;
            _panel.style.top = _positionY;
            _panel.style.scale = new Scale(new Vector3(_scale, _scale, 1f));
        }

        internal static void ApplyMachine(VisualElement stage, Vector3 settings)
        {
            const float designSize = 637f;
            const float renderSize = designSize * SlotMachinePreview.FramePadding;
            const float margin = (renderSize - designSize) * .5f;
            stage.style.width = renderSize;
            stage.style.height = renderSize;
            stage.style.left = settings.x - margin;
            stage.style.top = settings.y - margin;
            stage.style.scale = new Scale(new Vector3(settings.z, settings.z, 1f));
        }

    }
}
