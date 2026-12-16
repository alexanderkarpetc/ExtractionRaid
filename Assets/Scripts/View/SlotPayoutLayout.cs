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

        [Header("Payout artwork and text")]
        [SerializeField] ContentLayout _content = ContentLayout.Default;

        [System.Serializable]
        struct ContentLayout
        {
            [Tooltip("Artwork width and height in design pixels, before Payouts Scale.")]
            public Vector2 Size;
            [Tooltip("Left and right inset of the three payout rows as a percentage of artwork width.")]
            public Vector2 RowInsets;
            [Tooltip("Left and right inset of the balance row as a percentage of artwork width.")]
            public Vector2 BalanceInsets;
            [Tooltip("Vertical center of the row as a percentage of artwork height.")]
            [Range(0f, 100f)] public float JackpotY;
            [Range(0f, 100f)] public float TripleY;
            [Range(0f, 100f)] public float PairY;
            [Range(0f, 100f)] public float BalanceY;
            [Tooltip("Top of the result message as a percentage of artwork height.")]
            [Range(0f, 125f)] public float ResultY;

            public static ContentLayout Default => new ContentLayout
            {
                Size = new Vector2(700f, 700f),
                RowInsets = new Vector2(18f, 18f),
                BalanceInsets = new Vector2(24f, 24f),
                JackpotY = 45f,
                TripleY = 55f,
                PairY = 65f,
                BalanceY = 84f,
                ResultY = 100f
            };

            public void Apply(VisualElement panel)
            {
                panel.style.width = Mathf.Max(1f, Size.x);
                panel.style.height = Mathf.Max(1f, Size.y);
                ApplyRow(panel.Q("jackpot-row"), RowInsets, JackpotY);
                ApplyRow(panel.Q("triple-row"), RowInsets, TripleY);
                ApplyRow(panel.Q("pair-row"), RowInsets, PairY);
                ApplyRow(panel.Q("wallet-row"), BalanceInsets, BalanceY);
                panel.Q("slot-result").style.top = Length.Percent(ResultY);
            }

            static void ApplyRow(VisualElement row, Vector2 insets, float centerY)
            {
                row.style.left = Length.Percent(insets.x);
                row.style.right = Length.Percent(insets.y);
                row.style.top = Length.Percent(centerY);
                row.style.translate = new StyleTranslate(new Translate(0f, Length.Percent(-50f)));
            }
        }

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
        ContentLayout _appliedContent;
#if UNITY_EDITOR
        SlotPayoutLayout _source;
        Vector3 _lastSource, _lastSourceMachine;
        ContentLayout _lastSourceContent;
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
                _lastSourceContent = _source._content;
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
                var content = _source._content;
                if (!content.Equals(_lastSourceContent)) _content = content;
                _lastSourceContent = content;
            }
            if (!_applied.Equals(Settings) || !_appliedMachine.Equals(MachineSettings)
                || !_appliedContent.Equals(_content)) Apply();
        }
#endif

        void Apply()
        {
            _appliedMachine = MachineSettings;
            ApplyMachine(_machine, _appliedMachine);
            _applied = Settings;
            _appliedContent = _content;
            _content.Apply(_panel);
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
