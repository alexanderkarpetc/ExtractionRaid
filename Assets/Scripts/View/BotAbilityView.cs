using State;
using UnityEngine;

namespace View
{
    /// <summary>
    /// Draws what a boss is about to do: ground lines for the aim, the charge lane, the fire cone and
    /// the healing beam, plus a short callout above the head. Reads state only.
    /// </summary>
    public class BotAbilityView : MonoBehaviour
    {
        const float GroundHeight = 0.08f;
        const float MuzzleHeight = 1.2f;
        const float CueHeight = 3.1f;

        static readonly Color Warning = new(1f, 0.55f, 0.1f);
        static readonly Color Danger = new(1f, 0.1f, 0.05f);
        static readonly Color Healing = new(0.3f, 1f, 0.45f);
        static readonly Color Opening = new(0.45f, 0.85f, 1f);

        LineRenderer _line;
        Material _material;
        TextMesh _cue;
        MeshRenderer _cueRenderer;
        BotCue _shownCue;

        public static BotAbilityView Create(Transform parent)
        {
            var root = new GameObject("AbilityView");
            root.transform.SetParent(parent, false);
            var view = root.AddComponent<BotAbilityView>();

            view._material = new Material(Shader.Find("Sprites/Default"));
            view._line = root.AddComponent<LineRenderer>();
            view._line.sharedMaterial = view._material;
            view._line.useWorldSpace = true;
            view._line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            view._line.receiveShadows = false;
            view._line.enabled = false;

            var cue = new GameObject("Cue");
            cue.transform.SetParent(root.transform, false);
            cue.transform.localPosition = new Vector3(0f, CueHeight, 0f);
            view._cue = cue.AddComponent<TextMesh>();
            view._cue.anchor = TextAnchor.LowerCenter;
            view._cue.alignment = TextAlignment.Center;
            view._cue.characterSize = 0.09f;
            view._cue.fontSize = 48;
            view._cue.fontStyle = FontStyle.Bold;
            view._cueRenderer = cue.GetComponent<MeshRenderer>();
            view._cueRenderer.enabled = false;
            return view;
        }

        /// <param name="visible">Whether the player sees the bot. Ground warnings ignore it: an
        /// attack from the fog must still be readable.</param>
        public void Sync(BotEntityState bot, float now, bool visible)
        {
            SyncLine(bot);

            var ability = bot.Ability;
            bool showCue = visible && ability.Cue != BotCue.None && now < ability.CueEndTime;
            _cueRenderer.enabled = showCue;
            if (!showCue || _shownCue == ability.Cue) return;
            _shownCue = ability.Cue;
            (_cue.text, _cue.color) = CueLook(ability.Cue);
        }

        void SyncLine(BotEntityState bot)
        {
            var ability = bot.Ability;
            _line.enabled = ability.Telegraph != BotTelegraph.None;
            if (!_line.enabled) return;

            var color = Color.Lerp(Warning, Danger, ability.TelegraphProgress);
            var from = bot.Position;
            var to = ability.TelegraphEnd;
            switch (ability.Telegraph)
            {
                case BotTelegraph.AimLine:
                    // Thin beam that swells just before the shot.
                    DrawLine(from + Vector3.up * MuzzleHeight, to + Vector3.up * MuzzleHeight,
                        ability.TelegraphProgress > 0.75f ? 0.09f : 0.035f, color, 0.85f, LineAlignment.View);
                    break;

                case BotTelegraph.HealBeam:
                    DrawLine(from + Vector3.up * MuzzleHeight, to + Vector3.up * MuzzleHeight,
                        0.08f, Healing, 0.7f, LineAlignment.View);
                    break;

                case BotTelegraph.FireCone:
                    // One line that widens from the gun to the far end of the cone.
                    float length = Vector3.Distance(from, to);
                    DrawLine(from + Vector3.up * GroundHeight, to + Vector3.up * GroundHeight, 0.2f, color,
                        0.1f + 0.2f * ability.TelegraphProgress, LineAlignment.TransformZ);
                    _line.endWidth = 2f * length * Mathf.Tan(ability.TelegraphHalfAngle * Mathf.Deg2Rad);
                    break;
            }
        }

        void DrawLine(Vector3 from, Vector3 to, float width, Color color, float alpha, LineAlignment alignment)
        {
            // TransformZ lays the ribbon flat when the transform looks straight up or down.
            transform.rotation = Quaternion.LookRotation(Vector3.down, Vector3.forward);
            _line.alignment = alignment;
            _line.positionCount = 2;
            _line.SetPosition(0, from);
            _line.SetPosition(1, to);
            _line.startWidth = _line.endWidth = width;
            color.a = alpha;
            _line.startColor = _line.endColor = color;
        }

        static (string, Color) CueLook(BotCue cue) => cue switch
        {
            BotCue.Rally        => ("GET OVER HERE, BOYS!", Warning),
            BotCue.OrderAssault => ("PUSH!", Danger),
            BotCue.OrderGuard   => ("COVER ME!", Warning),
            BotCue.OrderFlank   => ("FLANK!", Warning),
            BotCue.Enraged      => ("NOW YOU'RE DEAD!", Danger),
            BotCue.Overheated   => ("OVERHEATED", Opening),
            _                   => ("", Color.white),
        };

        void LateUpdate()
        {
            if (!_cueRenderer.enabled) return;
            var cam = Camera.main;
            if (cam == null) return;
            // The parent turns with the bot and lies flat for the ground lines.
            _cue.transform.SetPositionAndRotation(
                transform.position + Vector3.up * CueHeight, cam.transform.rotation);
        }

        void OnDestroy()
        {
            if (_material != null) Destroy(_material);
        }
    }
}
