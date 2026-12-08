using Avalonia.Controls;
using Foreman.App.Menus;
using Foreman.Kit.Platform;
using System.Collections.Generic;
using System.Linq;

namespace Foreman.App.Tests.Platform {
    internal static class MenuText {
        public static string Line(NativeMenuItemBase item, UiChrome chrome) {
            if (item is NativeMenuItemSeparator || item is not NativeMenuItem entry)
                return "—";
            string check = entry.ToggleType == MenuItemToggleType.CheckBox ? "[x] " : "";
            string arrow = entry.Menu is not null ? " ▸" : "";
            string shortcut = entry.Gesture is { } gesture ? ShortcutText.Format(gesture, chrome) : "";
            return $"{check}{entry.Header}{arrow}|{shortcut}";
        }

        public static string[] Lines(NativeMenu menu, UiChrome chrome) => [.. menu.Items.Select(i => Line(i, chrome))];

        public static NativeMenu Submenu(NativeMenu menu, string header) =>
            menu.Items.OfType<NativeMenuItem>().Single(i => i.Header == header).Menu!;

        public static string[] Items(NativeMenu menu, string header, UiChrome chrome) => Lines(Submenu(menu, header), chrome);

        public static IEnumerable<NativeMenuItem> All(NativeMenu menu) {
            foreach (NativeMenuItem item in menu.Items.OfType<NativeMenuItem>().Where(i => i is not NativeMenuItemSeparator)) {
                yield return item;
                if (item.Menu is { } submenu)
                    foreach (NativeMenuItem nested in All(submenu))
                        yield return nested;
            }
        }

        public static IEnumerable<MenuCommand> Commands(NativeMenu menu) => All(menu).OfType<CommandMenuItem>().Select(i => i.Id);
    }
}
