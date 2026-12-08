using Avalonia.Controls;
using Foreman.App.Menus;
using Foreman.App.Platform.Linux;
using Foreman.Kit.Platform;
using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;

namespace Foreman.App.Tests.Platform {
    public class MenuHomesTests {
        private static readonly MenuCommand[] WindowManagerOwned = [
            MenuCommand.Hide, MenuCommand.HideOthers, MenuCommand.ShowAll, MenuCommand.Minimize, MenuCommand.Zoom, MenuCommand.BringAllToFront,
        ];

        private static readonly MenuCommand[] Dropped = [.. WindowManagerOwned, MenuCommand.CustomizeToolbar, MenuCommand.Undo, MenuCommand.Redo];

        private static readonly MenuCommand[] ViewOptionsPopover = [
            MenuCommand.ShowGridlines, MenuCommand.MinorGridlines, MenuCommand.MajorGridlines, MenuCommand.RateUnit, MenuCommand.IconView,
            MenuCommand.ShowLogistics, MenuCommand.PauseAllCalculations, MenuCommand.FitToGraph,
        ];

        private static readonly MenuCommand[] Toolbar = [
            MenuCommand.NewGraph, MenuCommand.Save, MenuCommand.SyncResearch, MenuCommand.Research, MenuCommand.ExportImage,
            MenuCommand.ZoomIn, MenuCommand.ZoomOut, MenuCommand.ActualSize,
        ];

        private static readonly MenuCommand[] ContextMenus = [MenuCommand.LinkRouting, MenuCommand.ShowInspector];

        private static readonly MenuCommand[] SolveStatus = [MenuCommand.ShowSolveError];

        private static readonly MenuCommand[] AboutWindow = [MenuCommand.GitHub, MenuCommand.ReportBug];

        private static readonly MenuCommand[] ShortcutOnly = [
            MenuCommand.Close, MenuCommand.Quit, MenuCommand.SelectAll, MenuCommand.DeselectAll, MenuCommand.Cut, MenuCommand.Copy, MenuCommand.Paste,
            MenuCommand.Delete, MenuCommand.FindNode, MenuCommand.FindNext, MenuCommand.FindPrevious, MenuCommand.SelectNextNode, MenuCommand.SelectPreviousNode,
            MenuCommand.FitToGraph, MenuCommand.ShowGridlines, MenuCommand.ShowLogistics, MenuCommand.PauseAllCalculations,
            MenuCommand.MainMenu, MenuCommand.CancelInFlight,
        ];

        private static readonly MenuCommand[] RecentMenuContent = [MenuCommand.ClearRecentGraphs];

        private static readonly MenuCommand[] MacOnlyOrLinuxOnly = [MenuCommand.ShowMenubar, MenuCommand.MainMenu];

        private static HashSet<MenuCommand> GnomeHomes() {
            HashSet<MenuCommand> homes = [
                .. MenuText.Commands(GnomeMenuModel.BuildMainMenu(StubCommands.Resolve)),
                .. MenuText.Commands(GnomeMenuModel.BuildGraphMenu(StubCommands.Resolve)),
                .. MenuText.Commands(GnomeMenuModel.BuildLoadMenu(StubCommands.Resolve, [])),
                .. ViewOptionsPopover, .. Toolbar, .. ContextMenus, .. SolveStatus, .. AboutWindow, .. ShortcutOnly, .. RecentMenuContent, .. Dropped,
                MenuCommand.OpenRecent, MenuCommand.Welcome,
            ];
            return homes;
        }

        private static HashSet<MenuCommand> KdeHomes() => [
            .. MenuText.Commands(KdeMenuModel.Build(StubCommands.Resolve, [], hasStoredSave: true)),
            .. ShortcutOnly, .. RecentMenuContent, .. Dropped,
        ];

        [Fact]
        public void EveryMacCommandHasAGnomeHome() {
            HashSet<MenuCommand> homes = GnomeHomes();
            Assert.Equal<MenuCommand>([], [.. Enum.GetValues<MenuCommand>().Where(c => !homes.Contains(c) && !MacOnlyOrLinuxOnly.Contains(c))]);
        }

        [Fact]
        public void EveryMacCommandHasAKdeHome() {
            HashSet<MenuCommand> homes = KdeHomes();
            Assert.Equal<MenuCommand>([], [.. Enum.GetValues<MenuCommand>().Where(c => !homes.Contains(c) && !MacOnlyOrLinuxOnly.Contains(c))]);
        }

        [Fact]
        public void NoLinuxMenuHoldsAWindowManagerCommand() {
            IEnumerable<MenuCommand> inMenus = [
                .. MenuText.Commands(KdeMenuModel.Build(StubCommands.Resolve, [], hasStoredSave: true)),
                .. MenuText.Commands(GnomeMenuModel.BuildMainMenu(StubCommands.Resolve)),
                .. MenuText.Commands(GnomeMenuModel.BuildGraphMenu(StubCommands.Resolve)),
                .. MenuText.Commands(GnomeMenuModel.BuildLoadMenu(StubCommands.Resolve, [])),
            ];
            Assert.Equal<MenuCommand>([], [.. inMenus.Where(c => WindowManagerOwned.Contains(c) || c == MenuCommand.CustomizeToolbar)]);
        }

        [Fact]
        public void GnomeMenusNeverHoldQuit() {
            IEnumerable<MenuCommand> inMenus = [
                .. MenuText.Commands(GnomeMenuModel.BuildMainMenu(StubCommands.Resolve)),
                .. MenuText.Commands(GnomeMenuModel.BuildGraphMenu(StubCommands.Resolve)),
                .. MenuText.Commands(GnomeMenuModel.BuildLoadMenu(StubCommands.Resolve, [])),
            ];
            Assert.DoesNotContain(MenuCommand.Quit, inMenus);
        }
    }
}
