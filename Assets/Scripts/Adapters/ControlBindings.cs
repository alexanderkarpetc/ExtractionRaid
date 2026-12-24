using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

namespace Adapters
{
    // Stable IDs are the original shortcuts. UI navigation and mouse clicks in menus stay fixed.
    public static class ControlBindings
    {
        public static readonly (string Id, string Title)[] Actions =
        {
            ("W", "Move forward"), ("S", "Move back"), ("A", "Move left"), ("D", "Move right"),
            ("Shift", "Sprint"), ("Space", "Dodge / Roll"),
            ("LMB", "Fire"), ("RMB", "Aim"), ("R", "Reload"), ("B", "Switch ammo"), ("G", "Throw grenade"),
            ("F", "Pick up / Interact"), ("E", "Workbench"), ("Tab", "Inventory"),
            ("M", "Map (hold)"), ("I", "Quests"), ("N", "Field notes"),
            ("K", "Progression"), ("O", "Controls"),
            ("1", "Weapon 1"), ("2", "Weapon 2"), ("3", "Quick slot 3"), ("4", "Quick slot 4"),
            ("5", "Quick slot 5"), ("6", "Quick slot 6"), ("7", "Quick slot 7"),
            ("8", "Quick slot 8"), ("9", "Quick slot 9")
        };

        const string Prefix = "Controls.";
        static readonly Dictionary<string, string> Values = new();
        static readonly Dictionary<string, Key> Keys = new();
        public static event Action Changed;
        public static int Version { get; private set; }

        static ControlBindings()
        {
            foreach (Key key in Enum.GetValues(typeof(Key)))
                if (Allowed(key)) Keys[Name(key)] = key;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Load()
        {
            Changed = null;
            Version = 0;
            Values.Clear();
            var used = new HashSet<string>();
            foreach (var action in Actions)
            {
                var value = PlayerPrefs.GetString(Prefix + action.Id, action.Id);
                if (!Valid(action.Id, value) || !used.Add(value))
                {
                    Values.Clear();
                    return;
                }
                Values[action.Id] = value;
            }
        }

        public static bool Allowed(Key key) =>
            key >= Key.A && key <= Key.Z || key >= Key.Digit1 && key <= Key.Digit0 ||
            key == Key.LeftShift || key == Key.RightShift || key == Key.Space || key == Key.Tab ||
            key == Key.Comma || key == Key.Period || key == Key.Minus || key == Key.Equals ||
            key == Key.Slash || key == Key.Semicolon || key == Key.Quote ||
            key == Key.LeftBracket || key == Key.RightBracket || key == Key.Backslash ||
            key == Key.CapsLock || key >= Key.Numpad0 && key <= Key.Numpad9;

        public static string Name(Key key) => key switch
        {
            Key.LeftShift => "Shift", Key.RightShift => "R Shift",
            >= Key.Digit1 and <= Key.Digit0 => key.ToString().Substring(5),
            Key.Comma => ",", Key.Period => ".", Key.Minus => "-", Key.Equals => "=",
            Key.Slash => "/", Key.Semicolon => ";", Key.Quote => "'", Key.LeftBracket => "[",
            Key.RightBracket => "]", Key.Backslash => @"\", Key.CapsLock => "Caps",
            >= Key.Numpad0 and <= Key.Numpad9 => "Num " + (key - Key.Numpad0),
            _ => key.ToString()
        };

        static bool Valid(string id, string value) => Keys.ContainsKey(value) ||
            (id == "LMB" || id == "RMB") &&
            (value == "LMB" || value == "RMB" || value == "MMB" || value == "Mouse 4" || value == "Mouse 5");

        public static string Label(string id) => Values.TryGetValue(id, out var value) ? value : id;
        public static Key Bound(string id) => Keys[Label(id)];
        public static readonly string[] Slots = { "1", "2", "3", "4", "5", "6", "7", "8", "9" };
        public static string Slot(int number) => Label(Slots[number - 1]);

        public static ButtonControl Button(string id) => Label(id) switch
        {
            "LMB" => Mouse.current?.leftButton, "RMB" => Mouse.current?.rightButton,
            "MMB" => Mouse.current?.middleButton, "Mouse 4" => Mouse.current?.backButton,
            "Mouse 5" => Mouse.current?.forwardButton,
            var label => Keyboard.current?[Keys[label]]
        };

        public static string TryAssign(string id, string value, bool swap)
        {
            string error = TryAssign(Values, id, value, swap);
            if (error == null) Save();
            return error;
        }

        public static string TryAssign(Dictionary<string, string> bindings, string id, string value, bool swap)
        {
            string Current(string action) => bindings.TryGetValue(action, out var key) ? key : action;
            if (!Valid(id, value)) return "Choose a keyboard key for this action.";
            foreach (var other in Actions)
            {
                if (other.Id == id || Current(other.Id) != value) continue;
                if (!Valid(other.Id, Current(id))) return $"Already used by {other.Title}. Choose another key.";
                if (!swap) return $"Used by {other.Title}. Press again to swap.";
                bindings[other.Id] = Current(id);
                break;
            }
            bindings[id] = value;
            return null;
        }

        public static void Reset()
        {
            Values.Clear();
            Save();
        }

        static void Save()
        {
            foreach (var action in Actions)
            {
                if (Label(action.Id) == action.Id) PlayerPrefs.DeleteKey(Prefix + action.Id);
                else PlayerPrefs.SetString(Prefix + action.Id, Label(action.Id));
            }
            PlayerPrefs.Save();
            Version++;
            Changed?.Invoke();
        }
    }
}
