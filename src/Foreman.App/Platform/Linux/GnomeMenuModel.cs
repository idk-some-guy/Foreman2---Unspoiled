using Avalonia.Controls;
using Foreman.App.Menus;
using Foreman.Kit.Platform;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Input;
using static Foreman.App.Platform.Linux.LinuxMenuItems;

namespace Foreman.App.Platform.Linux {
    public static class GnomeMenuModel {
        private const UiChrome Chrome = UiChrome.Gnome;
        private const MenuItemToggleType Check = MenuItemToggleType.CheckBox;

        private static readonly Dictionary<MenuCommand, string> Headers = new() {
            [MenuCommand.Welcome] = "Welcome to Foreman",
            [MenuCommand.PresetComparator] = "Preset Comparator",
            [MenuCommand.ShowInspector] = "Show Inspector",
            [MenuCommand.PinInspector] = "Pin Inspector",
            [MenuCommand.ShowToolbar] = "Show Toolbar",
            [MenuCommand.FullScreen] = "Fullscreen",
            [MenuCommand.Settings] = "Preferences",
            [MenuCommand.KeyboardShortcuts] = "Keyboard Shortcuts",
            [MenuCommand.Help] = "Help",
            [MenuCommand.About] = "About Foreman 2",
            [MenuCommand.Rename] = "Rename…",
            [MenuCommand.Duplicate] = "Duplicate",
            [MenuCommand.RevertTo] = "Revert To",
            [MenuCommand.RevertToLastSaved] = "Last Saved Version",
            [MenuCommand.BrowseVersions] = "Browse Versions…",
            [MenuCommand.SyncResearch] = "Sync Research",
            [MenuCommand.SyncResearchFromAnotherSave] = "Sync Research From Another Save…",
            [MenuCommand.Research] = "Research",
            [MenuCommand.ShowNetworks] = "Show Networks",
            [MenuCommand.ImportGraph] = "Import Graph…",
            [MenuCommand.ExportFjson] = "Export as .fjson…",
            [MenuCommand.ExportImage] = "Export Image…",
            [MenuCommand.Open] = "Open…",
            [MenuCommand.ClearRecentGraphs] = "Clear Recent Graphs",
        };

        public static NativeMenu BuildMainMenu(Func<MenuCommand, ICommand?> resolve) {
            CommandMenuItem I(MenuCommand id, MenuItemToggleType toggle = MenuItemToggleType.None) => Item(Chrome, resolve, id, Headers[id], toggle);
            return Menu(
                I(MenuCommand.Welcome), I(MenuCommand.PresetComparator), Separator(),
                I(MenuCommand.ShowInspector, Check), I(MenuCommand.PinInspector, Check), I(MenuCommand.ShowToolbar, Check), I(MenuCommand.FullScreen), Separator(),
                I(MenuCommand.Settings), I(MenuCommand.KeyboardShortcuts), I(MenuCommand.Help), I(MenuCommand.About));
        }

        public static NativeMenu BuildGraphMenu(Func<MenuCommand, ICommand?> resolve) {
            CommandMenuItem I(MenuCommand id) => Item(Chrome, resolve, id, Headers[id]);
            CommandMenuItem revert = Item(Chrome, resolve, MenuCommand.RevertTo, Headers[MenuCommand.RevertTo], bindCommand: false);
            revert.Menu = Menu(I(MenuCommand.RevertToLastSaved), I(MenuCommand.BrowseVersions));
            return Menu(
                I(MenuCommand.Rename), I(MenuCommand.Duplicate), revert, Separator(),
                I(MenuCommand.SyncResearch), I(MenuCommand.SyncResearchFromAnotherSave), I(MenuCommand.Research), I(MenuCommand.ShowNetworks), Separator(),
                I(MenuCommand.ImportGraph), I(MenuCommand.ExportFjson), I(MenuCommand.ExportImage));
        }

        public static NativeMenu BuildLoadMenu(Func<MenuCommand, ICommand?> resolve, NativeMenu recent) {
            NativeMenu menu = Menu(Item(Chrome, resolve, MenuCommand.Open, Headers[MenuCommand.Open]), Separator());
            AppendRecent(menu, recent);
            return menu;
        }

        internal static void ReplaceRecent(NativeMenu load, NativeMenu recent) {
            while (load.Items.Count > 2)
                load.Items.RemoveAt(2);
            AppendRecent(load, recent);
        }

        internal static NativeMenu BuildWelcomeMenu(Func<MenuCommand, ICommand?> resolve) {
            CommandMenuItem I(MenuCommand id) => Item(Chrome, resolve, id, Headers[id]);
            return Menu(I(MenuCommand.Settings), I(MenuCommand.KeyboardShortcuts), I(MenuCommand.Help), I(MenuCommand.About));
        }

        private static void AppendRecent(NativeMenu menu, NativeMenu recent) {
            foreach (NativeMenuItemBase item in recent.Items.ToList()) {
                recent.Items.Remove(item);
                menu.Items.Add(item);
            }
        }
    }
}
