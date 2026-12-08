using Avalonia.Controls;
using Avalonia.Input;
using System;
using System.Globalization;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace Foreman.App.Tests.support {
    internal static class MenuSnapshot {
        public static string Write(NativeMenu menu) {
            var text = new StringBuilder();
            Append(text, menu, 0);
            return text.ToString();
        }

        public static string Gesture(KeyGesture? gesture) {
            if (gesture is null)
                return "-";
            var parts = new List<string>();
            if (gesture.KeyModifiers.HasFlag(KeyModifiers.Control))
                parts.Add("Ctrl");
            if (gesture.KeyModifiers.HasFlag(KeyModifiers.Alt))
                parts.Add("Alt");
            if (gesture.KeyModifiers.HasFlag(KeyModifiers.Shift))
                parts.Add("Shift");
            if (gesture.KeyModifiers.HasFlag(KeyModifiers.Meta))
                parts.Add("Meta");
            parts.Add(gesture.Key.ToString());
            return string.Join("+", parts);
        }

        public static IReadOnlyList<NativeMenuItemBase> Items(NativeMenu menu) {
            var items = new List<NativeMenuItemBase>();
            Collect(items, menu);
            return items;
        }

        public static NativeMenuItem Find(NativeMenu menu, string header) =>
            Items(menu).OfType<NativeMenuItem>().FirstOrDefault(i => i is not NativeMenuItemSeparator && i.Header == header)
                ?? throw new InvalidOperationException($"No menu item with header '{header}'.");

        private static void Collect(List<NativeMenuItemBase> items, NativeMenu menu) {
            foreach (NativeMenuItemBase item in menu.Items) {
                items.Add(item);
                if (item is NativeMenuItem { Menu: { } submenu })
                    Collect(items, submenu);
            }
        }

        private static void Append(StringBuilder text, NativeMenu menu, int depth) {
            foreach (NativeMenuItemBase item in menu.Items) {
                text.Append(' ', depth * 2);
                if (item is NativeMenuItem entry and not NativeMenuItemSeparator) {
                    text.Append(CultureInfo.InvariantCulture, $"{entry.Header}|{Gesture(entry.Gesture)}|{(entry.IsEnabled ? "enabled" : "disabled")}|{entry.ToggleType}\n");
                    if (entry.Menu is { } submenu)
                        Append(text, submenu, depth + 1);
                } else {
                    text.Append("---\n");
                }
            }
        }
    }
}
