using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Input;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.Input;
using Foreman.App.Menus;
using Foreman.App.Services;
using Foreman.DataCaching;
using Foreman.DataCaching.Storage;
using Foreman.Models;
using Foreman.Kit.Platform;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace Foreman.App {
    public partial class MainWindow {
        internal static NativeMenu BuildMacAppMenu() {
            var menu = new NativeMenu();
            menu.Items.Add(WindowActionItem("About Foreman 2", w => w.ShowAbout()));
            menu.Items.Add(new NativeMenuItemSeparator());
            menu.Items.Add(WindowActionItem("Settings…", w => w.Commands.SettingsCommand.Execute(null), new KeyGesture(Key.OemComma, PlatformModifiers.Primary)));
            menu.Items.Add(new NativeMenuItemSeparator());
            foreach (NativeMenuItemBase item in ShellHost.BuildNoWindowItems())
                menu.Items.Add(item);
            menu.Items.Add(new NativeMenuItem("Hide Foreman 2") { Command = new DeferredMenuCommand(new RelayCommand(ShellHost.HideForeman)), Gesture = new KeyGesture(Key.H, PlatformModifiers.Primary) });
            menu.Items.Add(DisabledItem("Hide Others", new KeyGesture(Key.H, PlatformModifiers.Primary | KeyModifiers.Alt)));
            menu.Items.Add(DisabledItem("Show All"));
            menu.Items.Add(new NativeMenuItemSeparator());
            menu.Items.Add(QuitMenuItem());
            menu.Opening += (_, _) => ShellHost.Sync();
            return menu;
        }

        private static NativeMenuItem WindowActionItem(string header, Action<MainWindow> action, KeyGesture? gesture = null) =>
            new(header) { Command = new DeferredMenuCommand(new RelayCommand(() => Async.Fire(RunOnLiveWindowAsync(action), header))), Gesture = gesture };

        private static async Task RunOnLiveWindowAsync(Action<MainWindow> action) {
            if (await ShellHost.LiveWindowAsync().ConfigureAwait(true) is { } window)
                action(window);
        }

        internal NativeMenu BuildNativeMenu() {
            presetComparatorCommand = new RelayCommand(ShowPresetComparator, () => ComparablePresets() is not null);
            revertToLastSavedCommand = new RelayCommand(RevertToLastSaved, () => Library?.OpenGraphSavedAt is not null);
            NativeMenuItem save = MenuItem("Save", Commands.SaveCommand, new KeyGesture(Key.S, PlatformModifiers.Primary));
            NativeMenuItem duplicate = ActionItem("Duplicate", DuplicateGraph, new KeyGesture(Key.S, PlatformModifiers.Primary | KeyModifiers.Shift));
            NativeMenuItem rename = ActionItem("Rename…", () => Async.Fire(RenameGraphAsync(), nameof(RenameGraphAsync)));
            var revertMenu = new NativeMenu {
                Items = {
                    new NativeMenuItem("Last Saved Version") { Command = new DeferredMenuCommand(revertToLastSavedCommand) },
                    new NativeMenuItemSeparator(),
                    ActionItem("Browse Versions…", () => Async.Fire(BrowseVersionsAsync(), nameof(BrowseVersionsAsync))),
                },
            };
            NativeMenuItem revert = new("Revert To") { Menu = revertMenu };
            NativeMenuItem exportFjson = ActionItem("Export as .fjson…", () => Async.Fire(ExportGraphFileAsync(), nameof(ExportGraphFileAsync)));
            NativeMenuItem exportImage = MenuItem("Export Image…", Commands.ExportImageCommand, new KeyGesture(Key.E, PlatformModifiers.Primary | KeyModifiers.Shift));
            NativeMenuItem close = ActionItem("Close", Close, new KeyGesture(Key.W, PlatformModifiers.Primary));
            openRecentItem = new NativeMenuItem("Open Recent") { IsEnabled = false, Menu = [] };
            syncResearchMenuItem = MenuItem("Sync Research…", Commands.SyncResearchCommand, new KeyGesture(Key.R, PlatformModifiers.Primary));
            syncResearchFromAnotherMenuItem = MenuItem("Sync Research From Another Save…", Commands.SyncResearchFromAnotherSaveCommand, new KeyGesture(Key.R, PlatformModifiers.Primary | KeyModifiers.Shift));
            var fileMenu = new NativeMenu {
                Items = {
                    MenuItem("New Graph", Commands.NewCommand, new KeyGesture(Key.N, PlatformModifiers.Primary)),
                    MenuItem("Open…", Commands.LoadCommand, new KeyGesture(Key.O, PlatformModifiers.Primary)),
                    openRecentItem,
                    new NativeMenuItemSeparator(),
                    close,
                    save,
                    duplicate,
                    rename,
                    revert,
                    new NativeMenuItemSeparator(),
                    syncResearchMenuItem,
                    syncResearchFromAnotherMenuItem,
                    new NativeMenuItemSeparator(),
                    MenuItem("Import Graph…", Commands.ImportCommand),
                    exportFjson,
                    exportImage,
                },
            };
            fileMenu.Opening += (_, _) => RefreshLibraryMenus();

            selectNextNodeCommand = new RelayCommand(() => GraphCanvas.StepNode(forward: true), CanSelectNode);
            selectPreviousNodeCommand = new RelayCommand(() => GraphCanvas.StepNode(forward: false), CanSelectNode);
            selectNextNodeItem = new NativeMenuItem("Select Next Node") { Command = new DeferredMenuCommand(selectNextNodeCommand), IsEnabled = false };
            selectPreviousNodeItem = new NativeMenuItem("Select Previous Node") { Command = new DeferredMenuCommand(selectPreviousNodeCommand), IsEnabled = false };
            var findMenu = new NativeMenu {
                Items = {
                    ActionItem("Find Node…", FocusSearchField, new KeyGesture(Key.F, PlatformModifiers.Primary)),
                    ActionItem("Find Next", () => StepSearchMatch(forward: true), new KeyGesture(Key.G, PlatformModifiers.Primary)),
                    ActionItem("Find Previous", () => StepSearchMatch(forward: false), new KeyGesture(Key.G, PlatformModifiers.Primary | KeyModifiers.Shift)),
                    new NativeMenuItemSeparator(),
                    selectNextNodeItem,
                    selectPreviousNodeItem,
                },
            };

            //Cut/Copy/Paste/Delete carry no gesture: GraphCanvasControl owns Cmd+C/X/V/Delete, and a second binding would steal or double-fire
            var editMenu = new NativeMenu {
                Items = {
                    DisabledItem("Undo", new KeyGesture(Key.Z, PlatformModifiers.Primary)),
                    DisabledItem("Redo", new KeyGesture(Key.Z, PlatformModifiers.Primary | KeyModifiers.Shift)),
                    new NativeMenuItemSeparator(),
                    ActionItem("Cut", MenuCut),
                    ActionItem("Copy", MenuCopy),
                    ActionItem("Paste", MenuPaste),
                    new NativeMenuItemSeparator(),
                    ActionItem("Delete", MenuDelete),
                    ActionItem("Select All", MenuSelectAll, new KeyGesture(Key.A, PlatformModifiers.Primary)),
                    ActionItem("Deselect All", MenuDeselectAll, new KeyGesture(Key.A, PlatformModifiers.Primary | KeyModifiers.Shift)),
                    new NativeMenuItemSeparator(),
                    new NativeMenuItem("Find") { Menu = findMenu },
                },
            };

            minorGridlinesMenuItems = RadioItems(GridlineLabels, MenuSetMinorGridlines, Array.IndexOf(GridlineLabels, minorGridlinesPopUp.SelectedItem));
            majorGridlinesMenuItems = RadioItems(GridlineLabels, MenuSetMajorGridlines, Array.IndexOf(GridlineLabels, majorGridlinesPopUp.SelectedItem));
            rateUnitMenuItems = RadioItems(RateUnitLabels, MenuSetRateUnit, Array.IndexOf(RateUnitOptions, rateOptionsPopUp.SelectedItem));

            //A NativeMenu gesture on an unmodified key swallows every space typed in a text field
            showGridlinesMenuItem = new NativeMenuItem("Show Gridlines") {
                ToggleType = MenuItemToggleType.CheckBox,
                IsChecked = gridlinesCheckBox.IsChecked == true,
                Gesture = new KeyGesture(Key.G, PlatformModifiers.Primary | KeyModifiers.Alt),
                Command = new DeferredMenuCommand(new RelayCommand(MenuToggleShowGridlines)),
            };
            iconViewMenuItem = new NativeMenuItem("Icon View") {
                ToggleType = MenuItemToggleType.CheckBox,
                IsChecked = iconViewCheckBox.IsChecked == true,
                Command = new DeferredMenuCommand(new RelayCommand(MenuToggleIconView)),
            };
            showLogisticsMenuItem = new NativeMenuItem("Show Logistics") {
                ToggleType = MenuItemToggleType.CheckBox,
                IsChecked = showLogisticsCheckBox.IsChecked == true,
                IsEnabled = HasLogisticsData,
                Gesture = new KeyGesture(Key.L, PlatformModifiers.Primary | KeyModifiers.Alt),
                Command = new DeferredMenuCommand(new RelayCommand(MenuToggleShowLogistics)),
            };
            pauseCalculationsMenuItem = new NativeMenuItem("Pause All Calculations") {
                ToggleType = MenuItemToggleType.CheckBox,
                IsChecked = pauseUpdatesCheckBox.IsChecked == true,
                Gesture = new KeyGesture(Key.P, PlatformModifiers.Primary | KeyModifiers.Alt),
                Command = new DeferredMenuCommand(new RelayCommand(MenuTogglePauseCalculations)),
            };
            showInspectorMenuItem = new NativeMenuItem("Show Inspector") {
                ToggleType = MenuItemToggleType.CheckBox,
                IsChecked = ViewModel.Inspector.ShowOverride,
                Gesture = new KeyGesture(Key.I, PlatformModifiers.Primary | KeyModifiers.Alt),
                Command = new DeferredMenuCommand(new RelayCommand(MenuToggleShowInspector)),
            };
            pinInspectorMenuItem = new NativeMenuItem("Pin Inspector") {
                ToggleType = MenuItemToggleType.CheckBox,
                IsChecked = ViewModel.Inspector.IsPinned,
                Gesture = new KeyGesture(Key.I, PlatformModifiers.Primary | KeyModifiers.Alt | KeyModifiers.Shift),
                Command = new DeferredMenuCommand(new RelayCommand(MenuTogglePinInspector)),
            };

            showNetworksMenuItem = new NativeMenuItem("Show Networks") {
                Gesture = new KeyGesture(Key.N, PlatformModifiers.Primary | KeyModifiers.Alt),
                Command = new DeferredMenuCommand(new RelayCommand(MenuShowNetworks)),
            };

            showToolbarMenuItem = new NativeMenuItem("Show Toolbar") {
                ToggleType = MenuItemToggleType.CheckBox,
                IsChecked = showToolbar,
                Gesture = new KeyGesture(Key.T, PlatformModifiers.Primary | KeyModifiers.Alt),
                Command = new DeferredMenuCommand(new RelayCommand(MenuToggleShowToolbar)),
            };

            roundedRoutingMenuItem = RoutingItem("Rounded", LinkRouting.Rounded);
            orthogonalRoutingMenuItem = RoutingItem("Orthogonal", LinkRouting.Orthogonal);
            clearWaypointsMenuItem = ActionItem("Clear Waypoints", MenuClearWaypoints);
            clearWaypointsMenuItem.IsEnabled = false;
            var linkRoutingMenu = new NativeMenu {
                Items = {
                    roundedRoutingMenuItem,
                    orthogonalRoutingMenuItem,
                    new NativeMenuItemSeparator(),
                    clearWaypointsMenuItem,
                },
            };
            linkRoutingMenu.Opening += (_, _) => UpdateLinkRoutingMenu();
            GraphCanvas.Viewer.SelectionChanged += (_, _) => UpdateLinkRoutingMenu();

            NativeMenuItemBase[] canvasHalf = [
                MenuItem("Zoom In", ZoomInCommand, new KeyGesture(Key.OemPlus, PlatformModifiers.Primary)),
                MenuItem("Zoom Out", ZoomOutCommand, new KeyGesture(Key.OemMinus, PlatformModifiers.Primary)),
                ActionItem("Actual Size", MenuActualSize, new KeyGesture(Key.D0, PlatformModifiers.Primary)),
                ActionItem("Fit to Graph", MenuFitToGraph, new KeyGesture(Key.D0, PlatformModifiers.Primary | KeyModifiers.Shift)),
                new NativeMenuItemSeparator(),
                showGridlinesMenuItem,
                new NativeMenuItem("Minor Gridlines") { Menu = SubmenuFrom(minorGridlinesMenuItems) },
                new NativeMenuItem("Major Gridlines") { Menu = SubmenuFrom(majorGridlinesMenuItems) },
                new NativeMenuItem("Rate Unit") { Menu = SubmenuFrom(rateUnitMenuItems) },
                new NativeMenuItem("Link Routing") { Menu = linkRoutingMenu },
                iconViewMenuItem,
                showLogisticsMenuItem,
                pauseCalculationsMenuItem,
                new NativeMenuItemSeparator(),
                showInspectorMenuItem,
                pinInspectorMenuItem,
                showNetworksMenuItem,
            ];
            var viewMenu = new NativeMenu();
            viewMenu.Opening += (_, _) => UpdateLinkRoutingMenu();
            foreach (NativeMenuItemBase item in canvasHalf)
                viewMenu.Items.Add(item);
            viewMenu.Items.Insert(viewMenu.Items.IndexOf(pauseCalculationsMenuItem) + 1, showSolveErrorMenuItem);
            viewMenu.Items.Add(new NativeMenuItemSeparator());
            viewMenu.Items.Add(showToolbarMenuItem);
            viewMenu.Items.Add(DisabledItem("Customize Toolbar…"));
            viewMenu.Items.Add(ActionItem("Enter Full Screen", MenuToggleFullScreen, EnterFullScreenGesture()));

            researchMenuItem = MenuItem("Research", Commands.ResearchWindowCommand, new KeyGesture(Key.R, PlatformModifiers.Primary | KeyModifiers.Alt));
            var windowMenu = new NativeMenu {
                Items = {
                    ActionItem("Minimize", MenuMinimize, new KeyGesture(Key.M, PlatformModifiers.Primary)),
                    ActionItem("Zoom", MenuZoomWindow),
                    new NativeMenuItemSeparator(),
                    ActionItem("Welcome to Foreman", ShowWelcome, new KeyGesture(Key.D1, PlatformModifiers.Primary | KeyModifiers.Shift)),
                    new NativeMenuItem("Preset Comparator") { Command = new DeferredMenuCommand(presetComparatorCommand) },
                    researchMenuItem,
                    new NativeMenuItemSeparator(),
                    ActionItem("Bring All to Front", MenuBringAllToFront),
                },
            };

            windowMenu.Opening += (_, _) => presetComparatorCommand.NotifyCanExecuteChanged();

            var helpMenu = new NativeMenu {
                Items = {
                    ActionItem("Foreman 2 Help", () => OpenInBrowser(RepositoryUrl + "#readme"), new KeyGesture(Key.OemQuestion, PlatformModifiers.Primary | KeyModifiers.Shift)),
                    ActionItem("Keyboard Shortcuts", () => OpenInBrowser(RepositoryUrl + "/blob/main/docs/keyboard-shortcuts.md")),
                    new NativeMenuItemSeparator(),
                    ActionItem("Foreman 2 on GitHub", () => OpenInBrowser(RepositoryUrl)),
                    ActionItem("Report an Issue…", () => OpenInBrowser(ReportIssueUrl())),
                },
            };

            documentScopedMenuItems = [.. WithSubmenuItems([save, duplicate, rename, revert, exportFjson, exportImage, close, .. editMenu.Items, .. canvasHalf])];

            return new NativeMenu {
                Items = {
                    new NativeMenuItem("File") { Menu = fileMenu },
                    new NativeMenuItem("Edit") { Menu = editMenu },
                    new NativeMenuItem("View") { Menu = viewMenu },
                    new NativeMenuItem("Window") { Menu = windowMenu },
                    new NativeMenuItem("Help") { Menu = helpMenu },
                },
            };
        }

        private static KeyGesture? EnterFullScreenGesture() =>
            PlatformModifiers.Primary == KeyModifiers.Meta ? new KeyGesture(Key.F, KeyModifiers.Meta | KeyModifiers.Control) : null;

        private static IEnumerable<NativeMenuItem> WithSubmenuItems(IEnumerable<NativeMenuItemBase> items) {
            foreach (NativeMenuItem item in items.OfType<NativeMenuItem>().Where(i => i is not NativeMenuItemSeparator)) {
                yield return item;
                if (item.Menu is NativeMenu submenu)
                    foreach (NativeMenuItem nested in WithSubmenuItems(submenu.Items))
                        yield return nested;
            }
        }

        internal static NativeMenu BuildOpenRecentMenu(GraphLibraryService? library, AppSettings? settings, PresetResolver? resolver, Action<Guid> open, Action clear) {
            IReadOnlyList<GraphRow> rows = library?.OpenRecent(settings?.OpenRecentClearedAt) ?? [];
            HashSet<string> installed = resolver is not null && settings is not null
                ? [.. resolver.BuildPresetList(settings.CurrentPresetName).Select(p => p.Name)]
                : [];
            var menu = new NativeMenu();
            foreach (GraphRow row in rows) {
                bool missing = resolver is not null && !installed.Contains(row.PresetName);
                Guid id = row.Id;
                menu.Items.Add(new NativeMenuItem(AccessKeys.Escape(rows.Count(r => r.Name == row.Name) > 1 ? $"{row.Name} — {row.PresetName}" : row.Name)) {
                    Command = new DeferredMenuCommand(new RelayCommand(() => open(id))),
                    IsEnabled = !missing,
                    ToolTip = missing ? $"Needs the “{row.PresetName}” preset" : null,
                });
            }
            if (rows.Count > 0)
                menu.Items.Add(new NativeMenuItemSeparator());
            menu.Items.Add(new NativeMenuItem(Chrome.Current == UiChrome.Mac ? "Clear Menu" : "Clear Recent Graphs") { Command = new DeferredMenuCommand(new RelayCommand(clear)), IsEnabled = rows.Count > 0 });
            return menu;
        }

        private static NativeMenuItem MenuItem(string header, IRelayCommand command, KeyGesture? gesture = null) =>
            new(header) { Command = new DeferredMenuCommand(command), IsEnabled = command.CanExecute(null), Gesture = gesture };

        private static NativeMenuItem ActionItem(string header, Action action, KeyGesture? gesture = null) =>
            new(header) { Command = new DeferredMenuCommand(new RelayCommand(action)), Gesture = gesture };


        private static NativeMenuItem DisabledItem(string header, KeyGesture? gesture = null) =>
            new(header) { IsEnabled = false, Gesture = gesture };

        private static NativeMenuItem[] RadioItems(string[] labels, Action<int> onSelect, int currentIndex) {
            var command = new DeferredMenuCommand(new RelayCommand<int>(onSelect));
            var items = new NativeMenuItem[labels.Length];
            for (int i = 0; i < labels.Length; i++) {
                items[i] = new NativeMenuItem(labels[i]) {
                    ToggleType = MenuItemToggleType.Radio,
                    IsChecked = i == currentIndex,
                    //CommandParameter must be set before Command, or IsEnabled snapshots CanExecute(null)
                    CommandParameter = i,
                    Command = command,
                };
            }
            return items;
        }

        private static NativeMenu SubmenuFrom(NativeMenuItem[] items) {
            var menu = new NativeMenu();
            foreach (NativeMenuItem item in items)
                menu.Items.Add(item);
            return menu;
        }

        private static NativeMenuItem QuitMenuItem() {
            var command = new RelayCommand(() => (Application.Current?.ApplicationLifetime as IClassicDesktopStyleApplicationLifetime)?.TryShutdown());
            return new NativeMenuItem("Quit Foreman 2") {
                Gesture = new KeyGesture(Key.Q, PlatformModifiers.Primary),
                Command = new DeferredMenuCommand(command),
            };
        }
    }
}
