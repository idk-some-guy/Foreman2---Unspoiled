using Avalonia.Controls;
using Foreman.App.Menus;
using Foreman.Kit.Platform;
using System;
using System.Collections.Generic;
using System.Windows.Input;
using static Foreman.App.Platform.Linux.LinuxMenuItems;

namespace Foreman.App.Platform.Linux {
    public static class KdeMenuModel {
        private const UiChrome Chrome = UiChrome.Kde;
        private const MenuItemToggleType Check = MenuItemToggleType.CheckBox;

        private static readonly Dictionary<MenuCommand, string> Headers = new() {
            [MenuCommand.NewGraph] = "_New Graph",
            [MenuCommand.Open] = "_Open…",
            [MenuCommand.OpenRecent] = "Open _Recent",
            [MenuCommand.Save] = "_Save",
            [MenuCommand.Duplicate] = "_Duplicate",
            [MenuCommand.Rename] = "Rena_me…",
            [MenuCommand.RevertTo] = "Re_vert To",
            [MenuCommand.RevertToLastSaved] = "_Last Saved Version",
            [MenuCommand.BrowseVersions] = "_Browse Versions…",
            [MenuCommand.SyncResearchFromAnotherSave] = "Sync Research From _Another Save…",
            [MenuCommand.ImportGraph] = "_Import Graph…",
            [MenuCommand.ExportFjson] = "Export as ._fjson…",
            [MenuCommand.ExportImage] = "Export Ima_ge…",
            [MenuCommand.Welcome] = "_Welcome to Foreman",
            [MenuCommand.Close] = "_Close",
            [MenuCommand.Quit] = "_Quit",
            [MenuCommand.Undo] = "Undo",
            [MenuCommand.Redo] = "Redo",
            [MenuCommand.Cut] = "Cu_t",
            [MenuCommand.Copy] = "_Copy",
            [MenuCommand.Paste] = "_Paste",
            [MenuCommand.Delete] = "_Delete",
            [MenuCommand.SelectAll] = "Select _All",
            [MenuCommand.DeselectAll] = "Dese_lect All",
            [MenuCommand.FindNode] = "_Find Node…",
            [MenuCommand.FindNext] = "Find _Next",
            [MenuCommand.FindPrevious] = "Find Pre_vious",
            [MenuCommand.SelectNextNode] = "Select Next Node",
            [MenuCommand.SelectPreviousNode] = "Select Previous Node",
            [MenuCommand.ZoomIn] = "Zoom _In",
            [MenuCommand.ZoomOut] = "Zoom _Out",
            [MenuCommand.ActualSize] = "_Actual Size",
            [MenuCommand.FitToGraph] = "_Fit to Graph",
            [MenuCommand.ShowGridlines] = "Show _Gridlines",
            [MenuCommand.MinorGridlines] = "Mi_nor Gridlines",
            [MenuCommand.MajorGridlines] = "Ma_jor Gridlines",
            [MenuCommand.RateUnit] = "_Rate Unit",
            [MenuCommand.LinkRouting] = "Link Ro_uting",
            [MenuCommand.IconView] = "I_con View",
            [MenuCommand.ShowLogistics] = "Show _Logistics",
            [MenuCommand.PauseAllCalculations] = "_Pause All Calculations",
            [MenuCommand.ShowSolveError] = "Show Solve _Error",
            [MenuCommand.ShowInspector] = "Show In_spector",
            [MenuCommand.PinInspector] = "Pin Inspec_tor",
            [MenuCommand.ShowNetworks] = "Show Net_works",
            [MenuCommand.FullScreen] = "Full Screen Mo_de",
            [MenuCommand.PresetComparator] = "_Preset Comparator",
            [MenuCommand.Research] = "_Research",
            [MenuCommand.ShowMenubar] = "Show _Menubar",
            [MenuCommand.ShowToolbar] = "Show _Toolbar",
            [MenuCommand.Settings] = "_Configure Foreman 2…",
            [MenuCommand.Help] = "Foreman 2 _Handbook",
            [MenuCommand.KeyboardShortcuts] = "_Keyboard Shortcuts",
            [MenuCommand.GitHub] = "Foreman 2 on _GitHub",
            [MenuCommand.ReportBug] = "_Report Bug…",
            [MenuCommand.About] = "_About Foreman 2",
        };

        public static NativeMenu Build(Func<MenuCommand, ICommand?> resolve, NativeMenu recent, bool hasStoredSave) {
            CommandMenuItem I(MenuCommand id, MenuItemToggleType toggle = MenuItemToggleType.None) => Item(Chrome, resolve, id, Headers[id], toggle);

            CommandMenuItem openRecent = Item(Chrome, resolve, MenuCommand.OpenRecent, Headers[MenuCommand.OpenRecent], bindCommand: false);
            openRecent.Menu = recent;
            CommandMenuItem revert = Item(Chrome, resolve, MenuCommand.RevertTo, Headers[MenuCommand.RevertTo], bindCommand: false);
            revert.Menu = Menu(I(MenuCommand.RevertToLastSaved), Separator(), I(MenuCommand.BrowseVersions));
            CommandMenuItem sync = Item(Chrome, resolve, MenuCommand.SyncResearch, MenuModel.SyncResearchHeader(Chrome, hasStoredSave));

            NativeMenu file = Menu(
                I(MenuCommand.NewGraph), I(MenuCommand.Open), openRecent, Separator(),
                I(MenuCommand.Save), I(MenuCommand.Duplicate), I(MenuCommand.Rename), revert, Separator(),
                sync, I(MenuCommand.SyncResearchFromAnotherSave), Separator(),
                I(MenuCommand.ImportGraph), I(MenuCommand.ExportFjson), I(MenuCommand.ExportImage), Separator(),
                I(MenuCommand.Welcome), Separator(),
                I(MenuCommand.Close), I(MenuCommand.Quit));

            NativeMenu edit = Menu(
                Disabled(Chrome, resolve, MenuCommand.Undo, Headers[MenuCommand.Undo]), Disabled(Chrome, resolve, MenuCommand.Redo, Headers[MenuCommand.Redo]), Separator(),
                I(MenuCommand.Cut), I(MenuCommand.Copy), I(MenuCommand.Paste), I(MenuCommand.Delete), Separator(),
                I(MenuCommand.SelectAll), I(MenuCommand.DeselectAll), Separator(),
                I(MenuCommand.FindNode), I(MenuCommand.FindNext), I(MenuCommand.FindPrevious), I(MenuCommand.SelectNextNode), I(MenuCommand.SelectPreviousNode));

            NativeMenu view = Menu(
                I(MenuCommand.ZoomIn), I(MenuCommand.ZoomOut), I(MenuCommand.ActualSize), I(MenuCommand.FitToGraph), Separator(),
                I(MenuCommand.ShowGridlines, Check),
                Parent(MenuCommand.MinorGridlines, Radios(Chrome, resolve, MenuCommand.MinorGridlines, MainWindow.GridlineLabels)),
                Parent(MenuCommand.MajorGridlines, Radios(Chrome, resolve, MenuCommand.MajorGridlines, MainWindow.GridlineLabels)),
                Parent(MenuCommand.RateUnit, Radios(Chrome, resolve, MenuCommand.RateUnit, MainWindow.RateUnitLabels)),
                Parent(MenuCommand.LinkRouting, Menu(
                    Item(Chrome, resolve, MenuCommand.LinkRouting, "Rounded", MenuItemToggleType.Radio, LinkRoutingAction.Rounded),
                    Item(Chrome, resolve, MenuCommand.LinkRouting, "Orthogonal", MenuItemToggleType.Radio, LinkRoutingAction.Orthogonal),
                    Separator(),
                    Item(Chrome, resolve, MenuCommand.LinkRouting, "Clear Waypoints", parameter: LinkRoutingAction.ClearWaypoints))),
                I(MenuCommand.IconView, Check), I(MenuCommand.ShowLogistics, Check), I(MenuCommand.PauseAllCalculations, Check), I(MenuCommand.ShowSolveError), Separator(),
                I(MenuCommand.ShowInspector, Check), I(MenuCommand.PinInspector, Check), I(MenuCommand.ShowNetworks), Separator(),
                I(MenuCommand.FullScreen));

            NativeMenu tools = Menu(I(MenuCommand.PresetComparator), I(MenuCommand.Research));

            NativeMenu settings = Menu(I(MenuCommand.ShowMenubar, Check), I(MenuCommand.ShowToolbar, Check), Separator(), I(MenuCommand.Settings));

            NativeMenu help = Menu(
                I(MenuCommand.Help), I(MenuCommand.KeyboardShortcuts), Separator(),
                I(MenuCommand.GitHub), I(MenuCommand.ReportBug), Separator(),
                I(MenuCommand.About));

            return Menu(Submenu("_File", file), Submenu("_Edit", edit), Submenu("_View", view), Submenu("_Tools", tools), Submenu("_Settings", settings), Submenu("_Help", help));

            CommandMenuItem Parent(MenuCommand id, NativeMenu submenu) {
                CommandMenuItem parent = Item(Chrome, resolve, id, Headers[id], bindCommand: false);
                parent.Menu = submenu;
                return parent;
            }
        }

        internal static NativeMenu BuildWelcomeMenu(Func<MenuCommand, ICommand?> resolve) {
            CommandMenuItem I(MenuCommand id) => Item(Chrome, resolve, id, Headers[id]);
            return Menu(I(MenuCommand.Settings), I(MenuCommand.Help), I(MenuCommand.ReportBug), I(MenuCommand.About), I(MenuCommand.Quit));
        }
    }
}
