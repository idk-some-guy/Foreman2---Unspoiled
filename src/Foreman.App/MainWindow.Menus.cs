using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Controls.Primitives.PopupPositioning;
using Avalonia.Input;
using CommunityToolkit.Mvvm.Input;
using Foreman.App.Menus;
using Foreman.App.Platform.Linux;
using Foreman.Kit.Composites;
using Foreman.App.Services;
using Foreman.Models;
using Foreman.Kit.Platform;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Input;

namespace Foreman.App {
    public partial class MainWindow {
        private static readonly HashSet<MenuCommand> DocumentScopedCommands = [
            MenuCommand.Save, MenuCommand.Duplicate, MenuCommand.Rename, MenuCommand.RevertTo, MenuCommand.RevertToLastSaved, MenuCommand.BrowseVersions,
            MenuCommand.ExportFjson, MenuCommand.ExportImage, MenuCommand.Close, MenuCommand.Undo, MenuCommand.Redo, MenuCommand.Cut, MenuCommand.Copy,
            MenuCommand.Paste, MenuCommand.Delete, MenuCommand.SelectAll, MenuCommand.DeselectAll, MenuCommand.FindNode, MenuCommand.FindNext,
            MenuCommand.FindPrevious, MenuCommand.SelectNextNode, MenuCommand.SelectPreviousNode, MenuCommand.ZoomIn, MenuCommand.ZoomOut,
            MenuCommand.ActualSize, MenuCommand.FitToGraph, MenuCommand.ShowGridlines, MenuCommand.MinorGridlines, MenuCommand.MajorGridlines,
            MenuCommand.RateUnit, MenuCommand.LinkRouting, MenuCommand.IconView, MenuCommand.ShowLogistics, MenuCommand.PauseAllCalculations,
            MenuCommand.ShowInspector, MenuCommand.PinInspector, MenuCommand.ShowNetworks,
        ];

        private readonly Dictionary<MenuCommand, ICommand?> menuCommands = [];
        private readonly Dictionary<(MenuCommand, object?), CommandMenuItem> primaryMenuItems = [];
        private readonly List<NativeMenuItem> mirroredRecentItems = [];
        private NativeMenu? gnomeLoadMenu;
        private bool showMenubar = true;
        private MenuBarRow? menuBarRow;

        internal MenuSet Menus { get; private set; } = new(null, null, null, null);

        internal event EventHandler? MainMenuRequested;

        internal ICommand? ResolveMenuCommand(MenuCommand command) {
            EnsureMenuCommands();
            if (!menuCommands.TryGetValue(command, out ICommand? resolved))
                menuCommands[command] = resolved = CreateMenuCommand(command);
            return resolved;
        }

        private void EnsureMenuCommands() {
            presetComparatorCommand ??= new RelayCommand(ShowPresetComparator, () => ComparablePresets() is not null);
            revertToLastSavedCommand ??= new RelayCommand(RevertToLastSaved, () => Library?.OpenGraphSavedAt is not null);
            selectNextNodeCommand ??= new RelayCommand(() => GraphCanvas.StepNode(forward: true), CanSelectNode);
            selectPreviousNodeCommand ??= new RelayCommand(() => GraphCanvas.StepNode(forward: false), CanSelectNode);
        }

        private ICommand? CreateMenuCommand(MenuCommand command) {
            static ICommand Act(Action action) => new RelayCommand(action);
            return command switch {
                MenuCommand.NewGraph => Commands.NewCommand,
                MenuCommand.Open => Commands.LoadCommand,
                MenuCommand.Save => Commands.SaveCommand,
                MenuCommand.Duplicate => Act(DuplicateGraph),
                MenuCommand.Rename => Act(() => Async.Fire(RenameGraphAsync(), nameof(RenameGraphAsync))),
                MenuCommand.RevertToLastSaved => revertToLastSavedCommand,
                MenuCommand.BrowseVersions => Act(() => Async.Fire(BrowseVersionsAsync(), nameof(BrowseVersionsAsync))),
                MenuCommand.SyncResearch => Commands.SyncResearchCommand,
                MenuCommand.SyncResearchFromAnotherSave => Commands.SyncResearchFromAnotherSaveCommand,
                MenuCommand.ImportGraph => Commands.ImportCommand,
                MenuCommand.ExportFjson => Act(() => Async.Fire(ExportGraphFileAsync(), nameof(ExportGraphFileAsync))),
                MenuCommand.ExportImage => Commands.ExportImageCommand,
                MenuCommand.Welcome => Act(ShowWelcome),
                MenuCommand.Close => Act(Close),
                MenuCommand.Quit => Act(ShellHost.Quit),
                MenuCommand.Cut => Act(MenuCut),
                MenuCommand.Copy => Act(MenuCopy),
                MenuCommand.Paste => Act(MenuPaste),
                MenuCommand.Delete => Act(MenuDelete),
                MenuCommand.SelectAll => Act(MenuSelectAll),
                MenuCommand.DeselectAll => Act(MenuDeselectAll),
                MenuCommand.FindNode => Act(FocusSearchField),
                MenuCommand.FindNext => Act(() => StepSearchMatch(forward: true)),
                MenuCommand.FindPrevious => Act(() => StepSearchMatch(forward: false)),
                MenuCommand.SelectNextNode => selectNextNodeCommand,
                MenuCommand.SelectPreviousNode => selectPreviousNodeCommand,
                MenuCommand.ZoomIn => ZoomInCommand,
                MenuCommand.ZoomOut => ZoomOutCommand,
                MenuCommand.ActualSize => ActualSizeCommand,
                MenuCommand.FitToGraph => Act(MenuFitToGraph),
                MenuCommand.ShowGridlines => Act(MenuToggleShowGridlines),
                MenuCommand.MinorGridlines => new RelayCommand<int>(MenuSetMinorGridlines),
                MenuCommand.MajorGridlines => new RelayCommand<int>(MenuSetMajorGridlines),
                MenuCommand.RateUnit => new RelayCommand<int>(MenuSetRateUnit),
                MenuCommand.LinkRouting => new RelayCommand<LinkRoutingAction>(RunLinkRoutingAction),
                MenuCommand.IconView => Act(MenuToggleIconView),
                MenuCommand.ShowLogistics => Act(MenuToggleShowLogistics),
                MenuCommand.PauseAllCalculations => Act(MenuTogglePauseCalculations),
                MenuCommand.ShowSolveError => showSolveErrorCommand,
                MenuCommand.ShowInspector => Act(MenuToggleShowInspector),
                MenuCommand.PinInspector => Act(MenuTogglePinInspector),
                MenuCommand.ShowNetworks => Act(MenuShowNetworks),
                MenuCommand.FullScreen => Act(MenuToggleFullScreen),
                MenuCommand.PresetComparator => presetComparatorCommand,
                MenuCommand.Research => Commands.ResearchWindowCommand,
                MenuCommand.ShowMenubar => Act(ToggleMenubar),
                MenuCommand.ShowToolbar => Act(MenuToggleShowToolbar),
                MenuCommand.Settings => Commands.SettingsCommand,
                MenuCommand.Help => Act(() => OpenInBrowser(ExternalLinks.HelpUrl)),
                MenuCommand.KeyboardShortcuts => Act(() => OpenInBrowser(ExternalLinks.KeyboardShortcutsUrl)),
                MenuCommand.GitHub => Act(() => OpenInBrowser(RepositoryUrl)),
                MenuCommand.ReportBug => Act(() => OpenInBrowser(ReportIssueUrl())),
                MenuCommand.About => Act(ShowAbout),
                MenuCommand.MainMenu => Act(OpenMainMenu),
                _ => null,
            };
        }

        private void RunLinkRoutingAction(LinkRoutingAction action) {
            if (action == LinkRoutingAction.ClearWaypoints)
                MenuClearWaypoints();
            else
                MenuSetLinkRouting(action == LinkRoutingAction.Rounded ? LinkRouting.Rounded : LinkRouting.Orthogonal);
        }

        private void OpenMainMenu() {
            if (Chrome.Current == UiChrome.Kde && menuBarRow is { IsVisible: true })
                menuBarRow.OpenFirstMenu();
            else if (Chrome.Current == UiChrome.Kde && mainMenuItem is { IsEffectivelyVisible: true })
                ShowPopup(Menus.MainMenu, mainMenuItem, PlacementMode.BottomEdgeAlignedRight);
            else if (Chrome.Current == UiChrome.Kde)
                ShowPopup(Menus.MainMenu, this, PlacementMode.AnchorAndGravity, menu => {
                    menu.PlacementAnchor = PopupAnchor.TopLeft;
                    menu.PlacementGravity = PopupGravity.BottomRight;
                });
            else
                MainMenuRequested?.Invoke(this, EventArgs.Empty);
        }

        private void ToggleMenubar() {
            SetShowMenubar(!showMenubar);
            if (Settings is AppSettings current)
                SettingsService?.Save(current);
        }

        private void SetShowMenubar(bool value) {
            showMenubar = value;
            if (Settings is AppSettings current)
                current.ShowMenuBar = value;
            ApplyMenubarShown();
        }

        private void ApplyMenubarShown() {
            if (menuBarRow is null)
                return;
            menuBarRow.SetCurrentValue(IsVisibleProperty, showMenubar && !menuBarRow.IsExported);
            if (primaryMenuItems.TryGetValue((MenuCommand.ShowMenubar, null), out CommandMenuItem? item))
                item.IsChecked = showMenubar;
            ApplyMainMenuItemVisibility();
            PlaceSolveStatus(IsToolbarShown);
        }

        private bool HasStoredSave => GraphCanvas.Viewer.Graph.Research.Source is not null;

        private NativeMenu BuildRecentMenu() => BuildOpenRecentMenu(Library, Settings, PresetResolver,
            id => Async.Fire(OpenLibraryGraphAsync(id), nameof(OpenLibraryGraphAsync)), ClearOpenRecent);

        internal MenuSet BuildKdeMenus() {
            EnsureMenuCommands();
            DetachMenuItemFields();
            NativeMenu bar = KdeMenuModel.Build(ResolveMenuCommand, BuildRecentMenu(), HasStoredSave);
            NativeMenu main = KdeMenuModel.Build(ResolveMenuCommand, BuildRecentMenu(), HasStoredSave);
            AdoptMenuItems([bar], primary: true);
            AdoptMenuItems([main], primary: false);
            HookMenuRefresh(bar);
            HookMenuRefresh(main);
            GraphCanvas.Viewer.SelectionChanged += (_, _) => UpdateLinkRoutingMenu();
            return new MenuSet(bar, main, null, null);
        }

        internal MenuSet BuildGnomeMenus() {
            EnsureMenuCommands();
            DetachMenuItemFields();
            NativeMenu main = GnomeMenuModel.BuildMainMenu(ResolveMenuCommand);
            NativeMenu graph = GnomeMenuModel.BuildGraphMenu(ResolveMenuCommand);
            NativeMenu load = GnomeMenuModel.BuildLoadMenu(ResolveMenuCommand, BuildRecentMenu());
            gnomeLoadMenu = load;
            AdoptMenuItems([main, graph, load], primary: true);
            HookMenuRefresh(main);
            HookMenuRefresh(graph);
            HookMenuRefresh(load);
            GraphCanvas.Viewer.SelectionChanged += (_, _) => UpdateLinkRoutingMenu();
            return new MenuSet(null, main, graph, load);
        }

        private void DetachMenuItemFields() {
            NativeMenuItem Spare() => new();
            showGridlinesMenuItem = Spare();
            iconViewMenuItem = Spare();
            showLogisticsMenuItem = Spare();
            pauseCalculationsMenuItem = Spare();
            showInspectorMenuItem = Spare();
            pinInspectorMenuItem = Spare();
            showNetworksMenuItem = Spare();
            researchMenuItem = Spare();
            syncResearchMenuItem = Spare();
            syncResearchFromAnotherMenuItem = Spare();
            selectNextNodeItem = Spare();
            selectPreviousNodeItem = Spare();
            openRecentItem = Spare();
            minorGridlinesMenuItems = [.. GridlineLabels.Select(_ => Spare())];
            majorGridlinesMenuItems = [.. GridlineLabels.Select(_ => Spare())];
            rateUnitMenuItems = [.. RateUnitLabels.Select(_ => Spare())];
            showToolbarMenuItem = null;
            roundedRoutingMenuItem = null;
            orthogonalRoutingMenuItem = null;
            clearWaypointsMenuItem = null;
        }

        private static IEnumerable<NativeMenuItem> Flatten(NativeMenu menu) {
            foreach (NativeMenuItem item in menu.Items.OfType<NativeMenuItem>().Where(i => i is not NativeMenuItemSeparator)) {
                yield return item;
                if (item.Menu is { } submenu)
                    foreach (NativeMenuItem nested in Flatten(submenu))
                        yield return nested;
            }
        }

        private void AdoptMenuItems(IEnumerable<NativeMenu> menus, bool primary) {
            foreach (CommandMenuItem item in menus.SelectMany(Flatten).OfType<CommandMenuItem>()) {
                (MenuCommand, object?) key = (item.Id, item.Parameter);
                if (!primary) {
                    if (primaryMenuItems.TryGetValue(key, out CommandMenuItem? original))
                        Mirror(original, item);
                    else if (item.Id == MenuCommand.OpenRecent)
                        mirroredRecentItems.Add(item);
                    continue;
                }
                primaryMenuItems[key] = item;
                switch (item.Id) {
                    case MenuCommand.SyncResearch: syncResearchMenuItem = item; break;
                    case MenuCommand.SyncResearchFromAnotherSave: syncResearchFromAnotherMenuItem = item; break;
                    case MenuCommand.Research: researchMenuItem = item; break;
                    case MenuCommand.ShowGridlines: showGridlinesMenuItem = item; break;
                    case MenuCommand.IconView: iconViewMenuItem = item; break;
                    case MenuCommand.ShowLogistics: showLogisticsMenuItem = item; break;
                    case MenuCommand.PauseAllCalculations: pauseCalculationsMenuItem = item; break;
                    case MenuCommand.ShowInspector: showInspectorMenuItem = item; break;
                    case MenuCommand.PinInspector: pinInspectorMenuItem = item; break;
                    case MenuCommand.ShowNetworks: showNetworksMenuItem = item; break;
                    case MenuCommand.ShowToolbar: showToolbarMenuItem = item; break;
                    case MenuCommand.ShowSolveError: showSolveErrorMenuItem = item; break;
                    case MenuCommand.SelectNextNode: selectNextNodeItem = item; break;
                    case MenuCommand.SelectPreviousNode: selectPreviousNodeItem = item; break;
                    case MenuCommand.OpenRecent: openRecentItem = item; break;
                    case MenuCommand.MinorGridlines when item.Parameter is int i: minorGridlinesMenuItems[i] = item; break;
                    case MenuCommand.MajorGridlines when item.Parameter is int i: majorGridlinesMenuItems[i] = item; break;
                    case MenuCommand.RateUnit when item.Parameter is int i: rateUnitMenuItems[i] = item; break;
                    case MenuCommand.LinkRouting when item.Parameter is LinkRoutingAction.Rounded: roundedRoutingMenuItem = item; break;
                    case MenuCommand.LinkRouting when item.Parameter is LinkRoutingAction.Orthogonal: orthogonalRoutingMenuItem = item; break;
                    case MenuCommand.LinkRouting when item.Parameter is LinkRoutingAction.ClearWaypoints: clearWaypointsMenuItem = item; break;
                }
            }
            if (!primary)
                return;
            documentScopedMenuItems = [.. primaryMenuItems.Values.Where(i => DocumentScopedCommands.Contains(i.Id))];
            roundedRoutingMenuItem?.IsEnabled = false;
            orthogonalRoutingMenuItem?.IsEnabled = false;
            clearWaypointsMenuItem?.IsEnabled = false;
            showSolveErrorMenuItem.IsEnabled = solveTracker.State == SolveStatusState.Failed;
            showLogisticsMenuItem.IsEnabled = HasLogisticsData;
            ResyncNativeMenuCheckedStates();
            showToolbarMenuItem?.IsChecked = showToolbar;
            if (primaryMenuItems.TryGetValue((MenuCommand.ShowMenubar, null), out CommandMenuItem? menubarItem))
                menubarItem.IsChecked = showMenubar;
            UpdateSelectNodeMenuItems();
        }

        private sealed class ExportedSink(MainWindow window) : IObserver<bool> {
            public void OnNext(bool exported) {
                if (window.menuBarRow is not { } row)
                    return;
                row.IsExported = exported;
                window.ApplyMenubarShown();
            }

            public void OnError(Exception error) { }
            public void OnCompleted() { }
        }

        private void HookMenuRefresh(NativeMenu root) {
            foreach (NativeMenu menu in root.Items.OfType<NativeMenuItem>().Where(i => i.Menu is not null).Select(i => i.Menu!).Prepend(root))
                menu.Opening += (_, _) => RefreshMenuState(menu);
        }

        private void RefreshMenuState(NativeMenu menu) {
            MenuCommand[] ids = [.. Flatten(menu).OfType<CommandMenuItem>().Select(i => i.Id)];
            if (ReferenceEquals(menu, gnomeLoadMenu) || ids.Any(id => id is MenuCommand.OpenRecent or MenuCommand.RevertToLastSaved or MenuCommand.SyncResearch))
                RefreshLibraryMenus();
            if (ids.Contains(MenuCommand.LinkRouting))
                UpdateLinkRoutingMenu();
            if (ids.Contains(MenuCommand.PresetComparator))
                presetComparatorCommand.NotifyCanExecuteChanged();
        }

        private void OnMenuBarSubmenuOpening(NativeMenuItem item) {
            if (item.Menu is { } menu)
                RefreshMenuState(menu);
        }

        private static void Mirror(NativeMenuItem original, NativeMenuItem clone) {
            clone.IsEnabled = original.IsEnabled;
            clone.IsChecked = original.IsChecked;
            clone.Header = original.Header;
            clone.Gesture = original.Gesture;
            original.PropertyChanged += (_, e) => {
                if (e.Property == NativeMenuItem.IsEnabledProperty)
                    clone.IsEnabled = original.IsEnabled;
                else if (e.Property == NativeMenuItem.IsCheckedProperty)
                    clone.IsChecked = original.IsChecked;
                else if (e.Property == NativeMenuItem.HeaderProperty)
                    clone.Header = original.Header;
                else if (e.Property == NativeMenuItem.GestureProperty)
                    clone.Gesture = original.Gesture;
            };
        }

        private void InstallMenus() {
            UiChrome chrome = Chrome.Current;
            Menus = MenuModel.Build(chrome, this);
            if (chrome == UiChrome.Mac) {
                NativeMenu.SetMenu(this, Menus.MenuBar);
                return;
            }
            foreach (KeyBinding binding in Accelerators.Bindings(chrome, ResolveMenuCommand))
                KeyBindings.Add(binding);
            if (chrome != UiChrome.Kde)
                return;
            if (!Chrome.IsPreview)
                NativeMenu.SetMenu(this, Menus.MenuBar);
            menuBarRow = this.FindControl<MenuBarRow>("MenuBar")!;
            menuBarRow.Menu = Menus.MenuBar;
            menuBarRow.SubmenuOpening += (_, item) => OnMenuBarSubmenuOpening(item);
            menuBarRow.IsExported = !Chrome.IsPreview && NativeMenu.GetIsNativeMenuExported(this);
            this.GetObservable(NativeMenu.IsNativeMenuExportedProperty).Subscribe(new ExportedSink(this));
            ApplyMenubarShown();
        }
    }
}
