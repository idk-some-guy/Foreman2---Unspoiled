using Avalonia.Controls;
using Foreman.App.Menus;
using Foreman.Kit.Platform;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Input;

namespace Foreman.App.Platform.Linux {
    internal static class LinuxMenuItems {
        public static CommandMenuItem Item(UiChrome chrome, Func<MenuCommand, ICommand?> resolve, MenuCommand id, string header,
            MenuItemToggleType toggle = MenuItemToggleType.None, object? parameter = null, bool bindCommand = true) {
            var item = new CommandMenuItem(id, header, parameter) { ToggleType = toggle, Gesture = Accelerators.For(id, chrome) is [var first, ..] ? first : null };
            if (bindCommand && resolve(id) is { } command) {
                item.CommandParameter = parameter;
                item.Command = command;
                item.IsEnabled = command.CanExecute(parameter);
            }
            return item;
        }

        public static NativeMenuItem Disabled(UiChrome chrome, Func<MenuCommand, ICommand?> resolve, MenuCommand id, string header) {
            CommandMenuItem item = Item(chrome, resolve, id, header, bindCommand: false);
            item.IsEnabled = false;
            return item;
        }

        public static NativeMenuItem Submenu(string header, NativeMenu menu) => new(header) { Menu = menu };

        public static NativeMenuItem Submenu(CommandMenuItem item, NativeMenu menu) {
            item.Menu = menu;
            return item;
        }

        public static NativeMenu Menu(params IEnumerable<NativeMenuItemBase> items) {
            var menu = new NativeMenu();
            foreach (NativeMenuItemBase item in items)
                menu.Items.Add(item);
            return menu;
        }

        public static NativeMenuItemBase Separator() => new NativeMenuItemSeparator();

        public static NativeMenu Radios(UiChrome chrome, Func<MenuCommand, ICommand?> resolve, MenuCommand id, IReadOnlyList<string> labels) =>
            Menu(labels.Select((label, i) => (NativeMenuItemBase)Item(chrome, resolve, id, label, MenuItemToggleType.Radio, i)));
    }
}
