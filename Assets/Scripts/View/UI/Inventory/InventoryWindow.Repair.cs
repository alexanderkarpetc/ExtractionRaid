using System.Collections.Generic;
using ApplicationCore;
using State;
using Systems;
using UnityEngine;
using UnityEngine.UIElements;
using Offer = Systems.ArmorRepairSystem.Offer;
using Mode = Systems.ArmorRepairSystem.Mode;

namespace View.UI.Inventory
{
    public partial class InventoryWindow
    {
        Label _repairCredits, _repairCount, _repairRemaining;
        Button _repairConfirm;
        ScrollView _repairItems;
        bool _repairOpen => _page == "repair";
        int _repairBalance, _repairVersion;
        readonly List<Offer> _repairOrder = new();

        bool AtRepairCounter => _isVisible && _repairOpen && _vendor?.OwnerNpcId == ShopSystem.Armorer &&
            _vendor == FindNearbyShop() && App.Instance.IsInHideout;

        void BuildRepairs()
        {
            var pane = _inner.Q("repairPane");
            _repairItems = pane.Q<ScrollView>("repairItems");
            _repairCredits = pane.Q<Label>("repairCredits");
            _repairCount = pane.Q<Label>("repairCount");
            _repairRemaining = pane.Q<Label>("repairRemaining");
            _repairConfirm = pane.Q<Button>("repairConfirm");
            _repairConfirm.clicked += ConfirmRepairs;
            pane.Q<Button>("closeRepair").clicked += Close;
            foreach (var swatch in pane.Q("repairLegend").Children())
                if (swatch is not Label && !swatch.ClassListContains("repair-now"))
                    AddHatching(swatch);
        }

        void ClearRepairs()
        {
            _repairOrder.Clear();
            _repairItems.Clear();
        }

        void ListRepairs()
        {
            ClearRepairs();
            var owner = App.Instance.Player;
            var bag = owner.Inventory;
            _repairBalance = owner.Credits;
            _repairCredits.text = $"{_repairBalance:N0} ¢";
            _repairVersion = bag.Version;
            string section = null;

            void Add(ItemState item, InventorySlotRef slot, string group, bool stash = false)
            {
                if (item?.Definition?.Category != ItemCategory.Armor || !item.HasCustomDurability ||
                    item.CurrentDurability >= item.MaxDurability) return;
                if (section != group)
                {
                    section = group;
                    var heading = new Label(group);
                    heading.AddToClassList("repair-heading");
                    _repairItems.Add(heading);
                }
                var session = App.Instance.RaidSession;
                bool quick = session.QuoteRepair(slot, stash, item, Mode.Restore, out var restore);
                bool full = session.QuoteRepair(slot, stash, item, Mode.Full, out var overhaul);
                _repairItems.Add(RepairRow(item, quick ? restore : null, full ? overhaul : null));
            }

            Add(bag.HelmetSlot, InventorySlotRef.Helmet(), "Equipped");
            Add(bag.BodyArmorSlot, InventorySlotRef.BodyArmor(), "Equipped");
            for (int i = 0; i < bag.Backpack.Length; i++)
                Add(bag.Backpack[i], InventorySlotRef.BackpackSlot(i), "Backpack");
            for (int i = 0; i < owner.Stash.Count; i++)
                Add(owner.Stash[i], InventorySlotRef.BackpackSlot(i), "Stash", true);
            if (section == null)
                _repairItems.Add(new Label("No damaged helmets or body armor.") { name = "repairEmpty" });
            UpdateRepairTotal();
        }

        static void AddHatching(VisualElement band)
        {
            band.generateVisualContent += ctx =>
            {
                var r = band.contentRect;
                if (r.width <= 0 || r.height <= 0) return;
                var pen = ctx.painter2D;
                pen.strokeColor = band.resolvedStyle.color;
                pen.lineWidth = 2;
                pen.BeginPath();
                for (float x = 0; x < r.width + r.height; x += 7)
                {
                    pen.MoveTo(new Vector2(Mathf.Max(0, x - r.height), Mathf.Min(x, r.height)));
                    pen.LineTo(new Vector2(Mathf.Min(r.width, x), Mathf.Max(0, x - r.width)));
                }
                pen.Stroke();
            };
        }

        VisualElement RepairRow(ItemState item, Offer? quick, Offer? full)
        {
            var row = new VisualElement();
            row.AddToClassList("repair-row");
            var line = new VisualElement();
            line.AddToClassList("row");
            row.Add(line);
            var icon = new VisualElement { pickingMode = PickingMode.Ignore };
            icon.AddToClassList("sale-icon");
            SetPicture(icon, item.DefinitionId);
            line.Add(icon);
            var info = new VisualElement();
            info.AddToClassList("sale-info");
            line.Add(info);
            var title = new Label(item.DisplayName);
            title.AddToClassList("repair-name");
            info.Add(title);
            float cur = item.CurrentDurability, max = item.MaxDurability;
            float factory = Mathf.Max(max, item.Definition.MaxDurability);
            var detail = new Label($"Class {item.Definition.ArmorClass}  ·  {cur / max:P0}");
            detail.AddToClassList("repair-class");
            info.Add(detail);
            var stats = new Label();
            info.Add(stats);

            var bar = new VisualElement();
            bar.AddToClassList("repair-track");
            row.Add(bar);
            VisualElement Band(string style)
            {
                var band = new VisualElement();
                if (style != null) band.AddToClassList(style);
                bar.Add(band);
                return band;
            }
            Length Width(float value) => Length.Percent(100 * Mathf.Clamp01(value / factory));
            Band("repair-now").style.width = Width(cur);
            var gain = Band("repair-gain");
            AddHatching(gain);
            Band(null).style.flexGrow = 1;
            var loss = Band("repair-loss");
            AddHatching(loss);
            var old = Band("repair-old");
            old.style.width = Width(factory - max);
            AddHatching(old);

            Offer? selected = null;
            Button active = null;
            Choice("Quick", quick, full.HasValue ? "Not needed" : "Unavailable");
            Choice("Overhaul", full, "Unavailable");
            Preview(null);
            return row;

            void Preview(Offer? offer)
            {
                gain.style.width = Width((offer?.After ?? cur) - cur);
                loss.style.width = Width(max - (offer?.NewMax ?? max));
                stats.text = $"{cur:0} / {max:0}";
                if (offer is Offer q)
                    stats.text += $"  →  <color=#85E6CD>{q.After:0} / {q.NewMax:0}</color>";
            }

            void Select(Button button, Offer q)
            {
                if (!AtRepairCounter || row.panel == null) return;
                if (selected.HasValue) _repairOrder.Remove(selected.Value);
                active?.RemoveFromClassList("chosen");
                selected = selected?.Service == q.Service ? null : q;
                if (selected.HasValue) _repairOrder.Add(selected.Value);
                active = selected.HasValue ? button : null;
                active?.AddToClassList("chosen");
                row.EnableInClassList("chosen", selected.HasValue);
                Preview(selected);
                UpdateRepairTotal();
            }

            void Choice(string title, Offer? offer, string unavailable)
            {
                var button = new Button();
                button.AddToClassList("repair-choice");
                line.Add(button);
                void Caption(string text, string style)
                {
                    var label = new Label(text) { pickingMode = PickingMode.Ignore };
                    label.AddToClassList(style);
                    button.Add(label);
                }
                Caption(title, "service");
                if (offer is not Offer q)
                {
                    Caption(unavailable, "unavailable");
                    button.SetEnabled(false);
                    return;
                }
                Caption($"{q.Cost:N0}¢", "price");
                Caption($"Max −{max - q.NewMax:0}" + (q.FinalService ? " · Last" : ""), "wear");
                var check = new VisualElement { pickingMode = PickingMode.Ignore };
                check.AddToClassList("repair-check");
                button.Add(check);
                button.RegisterCallback<PointerEnterEvent>(_ => Preview(q));
                button.RegisterCallback<PointerLeaveEvent>(_ => Preview(selected));
                button.RegisterCallback<FocusInEvent>(_ => Preview(q));
                button.RegisterCallback<FocusOutEvent>(_ => Preview(selected));
                button.EnableInClassList("expensive", q.Cost > _repairBalance);
                button.SetEnabled(q.Cost <= _repairBalance);
                button.clicked += () => Select(button, q);
            }
        }

        long RepairTotal()
        {
            long total = 0;
            foreach (var offer in _repairOrder) total += offer.Cost;
            return total;
        }

        void UpdateRepairTotal()
        {
            long total = RepairTotal();
            int count = _repairOrder.Count;
            _repairCount.text = count == 0 ? "Select a repair" : count == 1 ? "1 item selected" : $"{count} items selected";
            _repairRemaining.EnableInClassList("short", total > _repairBalance);
            _repairRemaining.text = count == 0 ? "Repairs permanently reduce maximum durability."
                : total > _repairBalance ? $"Need {total - _repairBalance:N0}¢ more"
                : $"Balance after repair  ·  {_repairBalance - total:N0}¢";
            _repairConfirm.text = count == 0 ? "Repair" : $"Repair for {total:N0}¢";
            _repairConfirm.SetEnabled(count > 0 && total <= _repairBalance);
        }

        void ConfirmRepairs()
        {
            if (!AtRepairCounter || _repairOrder.Count == 0) return;
            int count = _repairOrder.Count;
            var result = App.Instance.RaidSession.Repair(_repairOrder);
            if (result == ArmorRepairSystem.Result.Success)
                HideoutFeedback.Success("Repaired", count == 1 ? "1 item repaired" : $"{count} items repaired", $"−{RepairTotal():N0}¢");
            else
                HideoutFeedback.Reject(Adapters.RaidEventType.WorkbenchRejected, "Repair", "Order cancelled",
                    result == ArmorRepairSystem.Result.InsufficientFunds ? "Not enough credits." : "Offer changed. Try again.");
            ListRepairs();
        }
    }
}

