using System;
using UnityEngine;
using UnityEngine.UIElements;
using View.UI.Tooltip;

namespace View.UI.WeaponBuilder.Elements
{
    /// <summary>
    /// One selectable module or mod in the Weapon Builder: the inventory icon, the name and a tooltip.
    /// </summary>
    public class ModuleCardElement : Button
    {
        public string DefinitionId { get; }

        public ModuleCardElement(string definitionId, string title, Sprite icon,
            Func<TooltipModel> tooltipModel, Action onClick) : base(onClick)
        {
            DefinitionId = definitionId;
            AddToClassList("wb-card");

            var glow = new VisualElement { pickingMode = PickingMode.Ignore };
            glow.AddToClassList("wb-card-glow");
            Add(glow);

            var picture = new VisualElement { pickingMode = PickingMode.Ignore };
            picture.AddToClassList("wb-card-icon");
            if (icon != null) picture.style.backgroundImage = new StyleBackground(icon);
            Add(picture);

            var label = new Label(string.IsNullOrEmpty(title) ? definitionId : title) { pickingMode = PickingMode.Ignore };
            label.AddToClassList("wb-card-title");
            Add(label);

            RegisterCallback<PointerEnterEvent>(evt =>
                TooltipController.Instance?.ShowFromPanel(tooltipModel(), evt.position));
            RegisterCallback<PointerLeaveEvent>(_ => TooltipController.Instance?.Hide());
        }

        public void SetSelected(bool selected) => EnableInClassList("wb-card-selected", selected);

        /// <summary>Dims a card the player does not own. It can still be tried on the model, but blocks Build.</summary>
        public void SetAvailable(bool available) => EnableInClassList("wb-card-unavailable", !available);
    }
}
