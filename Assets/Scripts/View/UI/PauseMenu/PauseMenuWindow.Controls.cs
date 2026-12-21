using Adapters;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace View.UI.PauseMenu
{
    internal sealed partial class SettingsPanel
    {
        ScrollView _bindings;
        Label _bindingHint;
        string _capturing, _conflict;

        void BuildControls()
        {
            _bindings = _root.Q<ScrollView>("bindings");
            _bindingHint = _root.Q<Label>("bindingHint");
            _root.Q<Button>("controlsTab").clicked += () => SelectPage("controls");
            _root.Q<Button>("resetBtn").clicked += () =>
            {
                ControlBindings.Reset();
                CancelCapture();
                _bindingHint.text = "Default controls restored.";
            };
            foreach (var action in ControlBindings.Actions)
            {
                var row = new VisualElement();
                row.AddToClassList("pm-option");
                var title = new Label(action.Title);
                title.AddToClassList("pm-option-name");
                row.Add(title);
                var button = new Button { name = action.Id, text = ControlBindings.Label(action.Id) };
                button.AddToClassList("pm-btn");
                _bindSound?.Invoke(button);
                button.clicked += () =>
                {
                    CancelCapture();
                    _capturing = action.Id;
                    button.text = "...";
                    button.AddToClassList("pm-selected");
                    button.Blur();
                    _bindingHint.text = action.Id == "LMB" || action.Id == "RMB"
                        ? "Press a key or mouse button. Esc cancels."
                        : "Press a key. Esc cancels.";
                };
                row.Add(button);
                _bindings.Add(row);
            }
        }

        void CancelCapture()
        {
            _capturing = _conflict = null;
            _bindingHint.text = "Select a key to change it. Changes save automatically.";
            foreach (var action in ControlBindings.Actions)
            {
                var button = _bindings.Q<Button>(action.Id);
                button.text = ControlBindings.Label(action.Id);
                button.RemoveFromClassList("pm-selected");
            }
        }

        void CaptureBinding(Keyboard keyboard)
        {
            if (keyboard?.escapeKey.wasPressedThisFrame == true)
            {
                CancelCapture();
                return;
            }
            string value = null;
            if (keyboard != null)
                foreach (var key in keyboard.allKeys)
                {
                    if (!key.wasPressedThisFrame) continue;
                    if (!ControlBindings.Allowed(key.keyCode))
                    {
                        _conflict = null;
                        _bindingHint.text = "Reserved key. Choose another or press Esc.";
                        return;
                    }
                    value = ControlBindings.Name(key.keyCode);
                    break;
                }
            var mouse = Mouse.current;
            if (mouse != null && (_capturing == "LMB" || _capturing == "RMB"))
            {
                if (mouse.leftButton.wasPressedThisFrame) value = "LMB";
                else if (mouse.rightButton.wasPressedThisFrame) value = "RMB";
                else if (mouse.middleButton.wasPressedThisFrame) value = "MMB";
                else if (mouse.backButton.wasPressedThisFrame) value = "Mouse 4";
                else if (mouse.forwardButton.wasPressedThisFrame) value = "Mouse 5";
            }
            if (value == null) return;
            string message = ControlBindings.TryAssign(_capturing, value, value == _conflict);
            if (message == null) CancelCapture();
            else
            {
                _conflict = value;
                _bindingHint.text = message;
            }
        }
    }
}
