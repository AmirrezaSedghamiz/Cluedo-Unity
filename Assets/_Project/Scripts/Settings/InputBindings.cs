using System;
using System.Collections.Generic;
using UnityEngine;

namespace TomorrowsCrime.Settings
{
    public enum ControlAction
    {
        // Movement
        MoveForward,
        MoveBackward,
        MoveLeft,
        MoveRight,
        Sprint,
        Crouch,
        Jump,

        // Interaction
        Interact,
        KnockDoor,
        GrabProp,
        DropProp,

        // Detective Tools & Menus
        Flashlight,
        Magnifier,
        PocketWatch,
        AskArthur,
        CaseDossier,
        ToggleLeadsBar
    }

    /// <summary>
    /// Central persistent, conflict-safe keybinding service for Tomorrow's Crime.
    /// Drives both actual gameplay input polling and every dynamic UI badge, reticle prompt,
    /// menu shortcut sheet, localization template, and Partner Arthur guidance line.
    /// </summary>
    public static class InputBindings
    {
        private const string PrefPrefix = "TC_Keybind_";

        private static readonly Dictionary<ControlAction, KeyCode> DefaultBindings = new Dictionary<ControlAction, KeyCode>
        {
            [ControlAction.MoveForward] = KeyCode.W,
            [ControlAction.MoveBackward] = KeyCode.S,
            [ControlAction.MoveLeft] = KeyCode.A,
            [ControlAction.MoveRight] = KeyCode.D,
            [ControlAction.Sprint] = KeyCode.LeftShift,
            [ControlAction.Crouch] = KeyCode.C,
            [ControlAction.Jump] = KeyCode.Space,

            [ControlAction.Interact] = KeyCode.E,
            [ControlAction.KnockDoor] = KeyCode.K,
            [ControlAction.GrabProp] = KeyCode.G,
            [ControlAction.DropProp] = KeyCode.Q,

            [ControlAction.Flashlight] = KeyCode.F,
            [ControlAction.Magnifier] = KeyCode.Mouse1,
            [ControlAction.PocketWatch] = KeyCode.T,
            [ControlAction.AskArthur] = KeyCode.H,
            [ControlAction.CaseDossier] = KeyCode.Tab,
            [ControlAction.ToggleLeadsBar] = KeyCode.J
        };

        public static readonly ControlAction[] MovementActions =
        {
            ControlAction.MoveForward,
            ControlAction.MoveBackward,
            ControlAction.MoveLeft,
            ControlAction.MoveRight,
            ControlAction.Sprint,
            ControlAction.Crouch,
            ControlAction.Jump
        };

        public static readonly ControlAction[] InteractionActions =
        {
            ControlAction.Interact,
            ControlAction.KnockDoor,
            ControlAction.GrabProp,
            ControlAction.DropProp
        };

        public static readonly ControlAction[] ToolActions =
        {
            ControlAction.Flashlight,
            ControlAction.Magnifier,
            ControlAction.PocketWatch,
            ControlAction.AskArthur,
            ControlAction.CaseDossier,
            ControlAction.ToggleLeadsBar
        };

        public static readonly ControlAction[] AllActions =
        {
            ControlAction.MoveForward,
            ControlAction.MoveBackward,
            ControlAction.MoveLeft,
            ControlAction.MoveRight,
            ControlAction.Sprint,
            ControlAction.Crouch,
            ControlAction.Jump,
            ControlAction.Interact,
            ControlAction.KnockDoor,
            ControlAction.GrabProp,
            ControlAction.DropProp,
            ControlAction.Flashlight,
            ControlAction.Magnifier,
            ControlAction.PocketWatch,
            ControlAction.AskArthur,
            ControlAction.CaseDossier,
            ControlAction.ToggleLeadsBar
        };

        private static readonly Dictionary<ControlAction, KeyCode> _currentBindings = new Dictionary<ControlAction, KeyCode>();
        private static bool _initialized;

        public static int BindingsVersion { get; private set; }
        public static bool IsListeningForRebind { get; set; }
        public static event Action OnBindingsChanged;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            _initialized = false;
            IsListeningForRebind = false;
            _currentBindings.Clear();
            OnBindingsChanged = null;
        }

        public static void EnsureInitialized()
        {
            if (_initialized) return;
            _initialized = true;
            _currentBindings.Clear();

            foreach (var kv in DefaultBindings)
            {
                string prefKey = PrefPrefix + kv.Key.ToString();
                KeyCode loaded = kv.Value;
                if (PlayerPrefs.HasKey(prefKey))
                {
                    int raw = PlayerPrefs.GetInt(prefKey, (int)kv.Value);
                    if (Enum.IsDefined(typeof(KeyCode), raw))
                    {
                        KeyCode candidate = (KeyCode)raw;
                        if (candidate != KeyCode.None && candidate != KeyCode.Escape)
                        {
                            loaded = candidate;
                        }
                    }
                }
                _currentBindings[kv.Key] = loaded;
            }
        }

        public static KeyCode GetBinding(ControlAction action)
        {
            EnsureInitialized();
            if (_currentBindings.TryGetValue(action, out KeyCode key))
            {
                return key;
            }
            return GetDefaultBinding(action);
        }

        public static KeyCode GetDefaultBinding(ControlAction action)
        {
            return DefaultBindings.TryGetValue(action, out KeyCode key) ? key : KeyCode.None;
        }

        public static bool IsKeyBound(KeyCode key)
        {
            if (key == KeyCode.None) return false;
            EnsureInitialized();
            foreach (var kv in _currentBindings)
            {
                if (kv.Value == key) return true;
            }
            return false;
        }

        /// <summary>
        /// Assigns a new key to an action. Rejects KeyCode.None and reserved KeyCode.Escape.
        /// If another action already uses newKey, cleanly swaps their keys to prevent conflicts.
        /// </summary>
        public static bool TrySetBinding(ControlAction action, KeyCode newKey, out ControlAction? swappedWith)
        {
            swappedWith = null;
            if (newKey == KeyCode.None || newKey == KeyCode.Escape)
            {
                return false;
            }

            EnsureInitialized();
            KeyCode previousKey = GetBinding(action);
            if (previousKey == newKey)
            {
                return true;
            }

            ControlAction? conflict = null;
            foreach (var kv in _currentBindings)
            {
                if (kv.Key != action && kv.Value == newKey)
                {
                    conflict = kv.Key;
                    break;
                }
            }

            _currentBindings[action] = newKey;
            PlayerPrefs.SetInt(PrefPrefix + action.ToString(), (int)newKey);

            if (conflict.HasValue)
            {
                _currentBindings[conflict.Value] = previousKey;
                PlayerPrefs.SetInt(PrefPrefix + conflict.Value.ToString(), (int)previousKey);
                swappedWith = conflict.Value;
            }

            PlayerPrefs.Save();
            BindingsVersion++;
            OnBindingsChanged?.Invoke();
            return true;
        }

        public static void ResetToDefaults()
        {
            EnsureInitialized();
            foreach (var kv in DefaultBindings)
            {
                _currentBindings[kv.Key] = kv.Value;
                PlayerPrefs.SetInt(PrefPrefix + kv.Key.ToString(), (int)kv.Value);
            }
            PlayerPrefs.Save();
            BindingsVersion++;
            OnBindingsChanged?.Invoke();
        }

        public static bool GetKey(ControlAction action)
        {
            return Input.GetKey(GetBinding(action));
        }

        public static bool GetKeyDown(ControlAction action)
        {
            return Input.GetKeyDown(GetBinding(action));
        }

        public static float GetHorizontalAxis()
        {
            float h = 0f;
            bool right = GetKey(ControlAction.MoveRight) || (!IsKeyBound(KeyCode.RightArrow) && Input.GetKey(KeyCode.RightArrow));
            bool left = GetKey(ControlAction.MoveLeft) || (!IsKeyBound(KeyCode.LeftArrow) && Input.GetKey(KeyCode.LeftArrow));
            if (right) h += 1f;
            if (left) h -= 1f;
            return h;
        }

        public static float GetVerticalAxis()
        {
            float v = 0f;
            bool forward = GetKey(ControlAction.MoveForward) || (!IsKeyBound(KeyCode.UpArrow) && Input.GetKey(KeyCode.UpArrow));
            bool back = GetKey(ControlAction.MoveBackward) || (!IsKeyBound(KeyCode.DownArrow) && Input.GetKey(KeyCode.DownArrow));
            if (forward) v += 1f;
            if (back) v -= 1f;
            return v;
        }

        public static string FormatKey(KeyCode key)
        {
            switch (key)
            {
                case KeyCode.Mouse0: return "LMB";
                case KeyCode.Mouse1: return "RMB";
                case KeyCode.Mouse2: return "MMB";
                case KeyCode.Mouse3: return "M4";
                case KeyCode.Mouse4: return "M5";
                case KeyCode.Tab: return "TAB";
                case KeyCode.Space: return "SPACE";
                case KeyCode.LeftShift: return "L-SHIFT";
                case KeyCode.RightShift: return "R-SHIFT";
                case KeyCode.LeftControl: return "L-CTRL";
                case KeyCode.RightControl: return "R-CTRL";
                case KeyCode.LeftAlt: return "L-ALT";
                case KeyCode.RightAlt: return "R-ALT";
                case KeyCode.Return:
                case KeyCode.KeypadEnter: return "ENTER";
                case KeyCode.Backspace: return "BKSP";
                case KeyCode.UpArrow: return "UP";
                case KeyCode.DownArrow: return "DOWN";
                case KeyCode.LeftArrow: return "LEFT";
                case KeyCode.RightArrow: return "RIGHT";
                case KeyCode.CapsLock: return "CAPS";
                case KeyCode.BackQuote: return "`";
                case KeyCode.Alpha0: return "0";
                case KeyCode.Alpha1: return "1";
                case KeyCode.Alpha2: return "2";
                case KeyCode.Alpha3: return "3";
                case KeyCode.Alpha4: return "4";
                case KeyCode.Alpha5: return "5";
                case KeyCode.Alpha6: return "6";
                case KeyCode.Alpha7: return "7";
                case KeyCode.Alpha8: return "8";
                case KeyCode.Alpha9: return "9";
                case KeyCode.Keypad0: return "NUM 0";
                case KeyCode.Keypad1: return "NUM 1";
                case KeyCode.Keypad2: return "NUM 2";
                case KeyCode.Keypad3: return "NUM 3";
                case KeyCode.Keypad4: return "NUM 4";
                case KeyCode.Keypad5: return "NUM 5";
                case KeyCode.Keypad6: return "NUM 6";
                case KeyCode.Keypad7: return "NUM 7";
                case KeyCode.Keypad8: return "NUM 8";
                case KeyCode.Keypad9: return "NUM 9";
                default: return key.ToString().ToUpperInvariant();
            }
        }

        public static string GetKeyLabel(ControlAction action)
        {
            return FormatKey(GetBinding(action));
        }

        public static string GetBracketTag(ControlAction action)
        {
            return "[" + GetKeyLabel(action) + "]";
        }

        public static string GetMoveGroupLabel()
        {
            return $"{GetKeyLabel(ControlAction.MoveForward)} {GetKeyLabel(ControlAction.MoveLeft)} {GetKeyLabel(ControlAction.MoveBackward)} {GetKeyLabel(ControlAction.MoveRight)}";
        }

        /// <summary>
        /// Natural key description for dialogue/guidance prose in both English and Persian.
        /// Preserves exact phrasing for default bindings (Tab / Right-Click / H / F / K).
        /// </summary>
        public static string GetSpokenKeyName(ControlAction action, bool persian)
        {
            KeyCode key = GetBinding(action);
            switch (key)
            {
                case KeyCode.Mouse1: return persian ? "کلیک راست" : "Right-Click";
                case KeyCode.Mouse0: return persian ? "کلیک چپ" : "Left-Click";
                case KeyCode.Mouse2: return persian ? "کلیک وسط" : "Middle-Click";
                case KeyCode.Tab: return persian ? "کلید Tab" : "Tab";
                case KeyCode.Space: return persian ? "کلید Space" : "Space";
                default:
                    string lbl = FormatKey(key);
                    return persian ? $"کلید {lbl}" : lbl;
            }
        }

        public static string GetActionDisplayName(ControlAction action, bool persian)
        {
            if (persian)
            {
                return action switch
                {
                    ControlAction.MoveForward => "حرکت به جلو",
                    ControlAction.MoveBackward => "حرکت به عقب",
                    ControlAction.MoveLeft => "حرکت به چپ",
                    ControlAction.MoveRight => "حرکت به راست",
                    ControlAction.Sprint => "دویدن سریع",
                    ControlAction.Crouch => "نشستن / خم شدن",
                    ControlAction.Jump => "پریدن / بلند شدن",
                    ControlAction.Interact => "تعامل، بررسی و گفت‌وگو",
                    ControlAction.KnockDoor => "در زدن روی درهای بسته",
                    ControlAction.GrabProp => "برداشتن اشیا فیزیکی",
                    ControlAction.DropProp => "زمین گذاشتن شی",
                    ControlAction.Flashlight => "چراغ‌قوه برنجی",
                    ControlAction.Magnifier => "ذره‌بین کارآگاهی (نگه داشتن)",
                    ControlAction.PocketWatch => "ساعت جیبی و زمان",
                    ControlAction.AskArthur => "مشورت فوری با دستیار آرتور",
                    ControlAction.CaseDossier => "باز کردن پرونده و سرنخ‌ها",
                    ControlAction.ToggleLeadsBar => "نمایش / مخفی کردن نوار راهنما",
                    _ => action.ToString()
                };
            }

            return action switch
            {
                ControlAction.MoveForward => "Move Forward",
                ControlAction.MoveBackward => "Move Backward",
                ControlAction.MoveLeft => "Move Left",
                ControlAction.MoveRight => "Move Right",
                ControlAction.Sprint => "Sprint",
                ControlAction.Crouch => "Crouch / Toggle Stance",
                ControlAction.Jump => "Jump / Stand Up",
                ControlAction.Interact => "Interact, Inspect & Question",
                ControlAction.KnockDoor => "Knock on Closed Door",
                ControlAction.GrabProp => "Pick Up Physics Prop",
                ControlAction.DropProp => "Set Down Held Prop",
                ControlAction.Flashlight => "Brass Flashlight",
                ControlAction.Magnifier => "Magnifying Glass (Hold)",
                ControlAction.PocketWatch => "Check Pocket Watch",
                ControlAction.AskArthur => "Ask Partner Arthur for Advice",
                ControlAction.CaseDossier => "Open Case Dossier & Accusation",
                ControlAction.ToggleLeadsBar => "Show / Hide Cluedo Leads Bar",
                _ => action.ToString()
            };
        }
    }
}
