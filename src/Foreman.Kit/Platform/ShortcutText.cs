using Avalonia.Input;
using System.Collections.Generic;

namespace Foreman.Kit.Platform {
    public static class ShortcutText {
        public static string Format(KeyGesture gesture, UiChrome chrome) {
            KeyModifiers mods = gesture.KeyModifiers;
            if (gesture.Key == Key.OemQuestion && chrome != UiChrome.Mac)
                mods &= ~KeyModifiers.Shift;
            if (chrome == UiChrome.Mac) {
                string glyphs = (mods.HasFlag(KeyModifiers.Control) ? "⌃" : "") + (mods.HasFlag(KeyModifiers.Alt) ? "⌥" : "")
                    + (mods.HasFlag(KeyModifiers.Shift) ? "⇧" : "") + (mods.HasFlag(KeyModifiers.Meta) ? "⌘" : "");
                return glyphs + MacKey(gesture.Key);
            }
            var parts = new List<string>();
            bool gtk = chrome.ShortcutText() == ShortcutTextStyle.Gtk;
            if (gtk && mods.HasFlag(KeyModifiers.Shift))
                parts.Add("Shift");
            if (mods.HasFlag(KeyModifiers.Control))
                parts.Add("Ctrl");
            if (mods.HasFlag(KeyModifiers.Alt))
                parts.Add("Alt");
            if (!gtk && mods.HasFlag(KeyModifiers.Shift))
                parts.Add("Shift");
            if (mods.HasFlag(KeyModifiers.Meta))
                parts.Add("Meta");
            parts.Add(LinuxKey(gesture.Key));
            return string.Join("+", parts);
        }

        private static string MacKey(Key key) => key switch {
            Key.Back => "⌫",
            Key.Enter => "↩",
            Key.Escape => "⎋",
            Key.Tab => "⇥",
            Key.Delete => "⌦",
            Key.Up => "↑",
            Key.Down => "↓",
            Key.Left => "←",
            Key.Right => "→",
            _ => LinuxKey(key),
        };

        private static string LinuxKey(Key key) => key switch {
            Key.Enter => "Enter",
            Key.Escape => "Esc",
            Key.Back => "Backspace",
            Key.PageUp => "Page Up",
            Key.PageDown => "Page Down",
            Key.OemPlus => "+",
            Key.OemMinus => "-",
            Key.OemComma => ",",
            Key.OemPeriod => ".",
            Key.OemQuestion => "?",
            Key.OemOpenBrackets => "[",
            Key.OemCloseBrackets => "]",
            >= Key.D0 and <= Key.D9 => ((int)key - (int)Key.D0).ToString(System.Globalization.CultureInfo.InvariantCulture),
            _ => key.ToString(),
        };
    }
}
