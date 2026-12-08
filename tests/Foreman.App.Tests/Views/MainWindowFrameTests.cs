using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Primitives.PopupPositioning;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Foreman.App.Menus;
using Foreman.App.Services;
using Foreman.App.Tests.support;
using Foreman.Kit.Composites;
using Foreman.Kit.Controls;
using Foreman.Kit.Platform;
using Foreman.Kit.Platform.Linux;
using Foreman.DataCaching;
using Foreman.Models;
using Foreman.Models.Research;
using System;
using System.IO;
using System.Linq;
using Xunit;
using AvaloniaWindow = Avalonia.Controls.Window;

namespace Foreman.App.Tests.Views {
    public sealed class MainWindowFrameTests {
        private static void Settle() => Dispatcher.UIThread.RunJobs();

        private static Rect BoundsIn(Visual visual, Visual root) =>
            new(visual.TranslatePoint(default, root)!.Value, visual.Bounds.Size);

        private static T Named<T>(MainWindow window, string name) where T : Visual =>
            window.GetVisualDescendants().OfType<T>().Single(v => (v as StyledElement)?.Name == name);

        private static void SetDirty(MainWindow window, bool dirty) => window.ViewModel.IsDirty = dirty;

        private static void SetGraphName(MainWindow window, string name) => window.ViewModel.DocumentName = name;

        private static Color ColorOf(IBrush? brush) => ((ISolidColorBrush)brush!).Color;

        private static Color Token(MainWindow window, string key) {
            Assert.True(Application.Current!.TryGetResource(key, window.ActualThemeVariant, out object? value));
            return (Color)value!;
        }

        [AvaloniaFact]
        public void KdeFrameUsesServerDecorationsWithAnInWindowMenuBarOverTheToolbar() {
            using var rig = LinuxFrameRig.Open(UiChrome.Kde);
            MainWindow window = rig.Window;
            Settle();

            Assert.False(window.ExtendClientAreaToDecorationsHint);
            Assert.Equal(WindowDecorations.Full, window.WindowDecorations);
            Assert.Null(window.MainHeaderBar);
            MenuBarRow bar = Named<MenuBarRow>(window, "MenuBar");
            Assert.True(bar.IsVisible);
            Assert.True(BoundsIn(bar, window).Bottom <= BoundsIn(window.Toolbar, window).Top + 0.5);
            Assert.True(BoundsIn(bar, window).Top < BoundsIn(window.Toolbar, window).Top);
        }

        [AvaloniaFact]
        public void KdeToolbarRowIs52HighWithNoInsetAndNoGraphName() {
            using var rig = LinuxFrameRig.Open(UiChrome.Kde);
            MainWindow window = rig.Window;
            Settle();

            Assert.Equal(52, window.Toolbar.Bounds.Height);
            Assert.Equal(0, BoundsIn(window.Toolbar, window).Left);
            Assert.Equal(new Thickness(0), window.Toolbar.Margin);
            Assert.True(string.IsNullOrEmpty(window.Toolbar.Title));
            ToolbarItem first = window.Toolbar.Groups[0].Items[0];
            Assert.Equal(12, BoundsIn(first, window.Toolbar).Left);
        }

        [AvaloniaFact]
        public void KdeToolbarRowFollowsTheUiScale() {
            using var rig = LinuxFrameRig.Open(UiChrome.Kde);
            WindowScaler.SetScale(1.5);
            Settle();

            Assert.Equal(78, rig.Window.Toolbar.Bounds.Height);
            Assert.Equal(78, rig.Window.TitleBarRowControl.Bounds.Height);
        }

        [AvaloniaFact]
        public void ResearchGroupSitsBetweenArrangeAndShareAndView() {
            foreach (UiChrome chrome in new[] { UiChrome.Kde, UiChrome.Gnome }) {
                using var rig = LinuxFrameRig.Open(chrome);
                Assert.Equal(
                    [ToolbarGroupRole.Document, ToolbarGroupRole.Add, ToolbarGroupRole.Arrange, ToolbarGroupRole.Research, ToolbarGroupRole.ShareView],
                    rig.Window.Toolbar.Groups.Select(g => g.Role));
                Assert.Equal(["Sync Research", "Research"], rig.Window.Toolbar.Groups[3].Items.Select(i => AutomationProperties.GetName(i)));
            }
        }

        [AvaloniaFact]
        public void KdeWithTheMenuBarOffShowsAMainMenuItemThatEndsTheToolbar() {
            using var rig = LinuxFrameRig.Open(UiChrome.Kde);
            MainWindow window = rig.Window;
            Settle();
            Assert.False(window.MainMenuItem!.IsVisible);

            window.ResolveMenuCommand(MenuCommand.ShowMenubar)!.Execute(null);
            Settle();

            ToolbarItem item = window.MainMenuItem;
            Assert.True(item.IsVisible);
            Assert.False(window.MenuBarRowControl!.IsVisible);
            Assert.Equal((28, 40), (item.Bounds.Width, item.Bounds.Height));
            Assert.Equal(Application.Current!.FindResource("Kit.Glyph.Menu.20"), item.Glyph);
            Assert.Equal("Main Menu (F10)", item.Tooltip);
            Assert.Equal("Main Menu", AutomationProperties.GetName(item));
            Assert.True(BoundsIn(item, window).Left >= BoundsIn(window.Toolbar, window).Right - 0.5);
        }

        [AvaloniaFact]
        public void KdeMainMenuHoldsTheSixTopLevelMenusAsSubmenus() {
            using var rig = LinuxFrameRig.Open(UiChrome.Kde);
            MainWindow window = rig.Window;
            window.ResolveMenuCommand(MenuCommand.ShowMenubar)!.Execute(null);
            Settle();

            window.MainMenuItem!.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            Settle();

            Assert.NotNull(window.OpenPopup);
            Assert.True(window.OpenPopup.Menu.IsOpen);
            string[] headers = [.. window.OpenPopup.Menu.Items.OfType<MenuItem>().Select(i => Assert.IsType<AccessText>(((Grid)i.Header!).Children[0]).Text!)];
            Assert.Equal(["_File", "_Edit", "_View", "_Tools", "_Settings", "_Help"], headers);
            Assert.All(window.OpenPopup.Menu.Items.OfType<MenuItem>(), i => Assert.NotEmpty(i.Items));
            window.OpenPopup.Menu.Close();
        }

        [AvaloniaFact]
        public void F10OpensTheMainMenuPopupWhenTheMenuBarIsOff() {
            using var rig = LinuxFrameRig.Open(UiChrome.Kde);
            MainWindow window = rig.Window;
            window.ResolveMenuCommand(MenuCommand.ShowMenubar)!.Execute(null);
            Settle();

            window.ResolveMenuCommand(MenuCommand.MainMenu)!.Execute(null);
            Settle();

            Assert.True(window.OpenPopup!.Menu.IsOpen);
            window.OpenPopup.Menu.Close();
        }

        [AvaloniaFact]
        public void F10AnchorsTheMainMenuToTheToolbarButtonWhenTheMenuBarIsOff() {
            using var rig = LinuxFrameRig.Open(UiChrome.Kde);
            MainWindow window = rig.Window;
            window.ResolveMenuCommand(MenuCommand.ShowMenubar)!.Execute(null);
            Settle();

            window.ResolveMenuCommand(MenuCommand.MainMenu)!.Execute(null);
            Settle();

            Assert.Same(window.MainMenuItem, window.OpenPopup!.Anchor);
            window.OpenPopup.Menu.Close();
        }

        [AvaloniaFact]
        public void F10AnchorsTheMainMenuToTheWindowTopLeftWhenTheMenuBarAndToolbarAreHidden() {
            using var rig = LinuxFrameRig.Open(UiChrome.Kde);
            MainWindow window = rig.Window;
            window.ResolveMenuCommand(MenuCommand.ShowMenubar)!.Execute(null);
            window.ResolveMenuCommand(MenuCommand.ShowToolbar)!.Execute(null);
            Settle();
            Assert.False(window.MainMenuItem!.IsEffectivelyVisible);

            window.ResolveMenuCommand(MenuCommand.MainMenu)!.Execute(null);
            Settle();

            Assert.True(window.OpenPopup!.Menu.IsOpen);
            Assert.Same(window, window.OpenPopup.Anchor);
            Assert.Equal(PlacementMode.AnchorAndGravity, window.OpenPopup.Menu.Placement);
            Assert.Equal(PopupAnchor.TopLeft, window.OpenPopup.Menu.PlacementAnchor);
            Assert.Equal(PopupGravity.BottomRight, window.OpenPopup.Menu.PlacementGravity);
            window.OpenPopup.Menu.Close();
        }

        [AvaloniaFact]
        public void ShowMenuBarPersistsAcrossASettingsReload() {
            string home = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
            Directory.CreateDirectory(home);
            try {
                using var rig = LinuxFrameRig.Open(UiChrome.Kde);
                var service = new SettingsService(home);
                rig.Window.SettingsService = service;
                rig.Window.Settings = new AppSettings();

                rig.Window.ResolveMenuCommand(MenuCommand.ShowMenubar)!.Execute(null);
                Settle();

                AppSettings reloaded = service.Load();
                Assert.False(reloaded.ShowMenuBar);
                rig.Window.Settings = reloaded;
                Settle();
                Assert.False(rig.Window.MenuBarRowControl!.IsVisible);
                Assert.True(rig.Window.MainMenuItem!.IsVisible);

                rig.Window.Settings = new AppSettings { ShowMenuBar = true };
                Settle();
                Assert.True(rig.Window.MenuBarRowControl.IsVisible);
            } finally {
                Directory.Delete(home, true);
            }
        }

        [AvaloniaFact]
        public void KdeSolveStatusMovesToTheMenuBarEndWhenTheToolbarIsHidden() {
            using var rig = LinuxFrameRig.Open(UiChrome.Kde, configure: s => s.ShowToolbar = false);
            MainWindow window = rig.Window;
            Settle();

            Assert.Same(window.MenuBarSolveSlot, window.TitleBarSolveStatus.Parent);
            Assert.True(window.MenuBarSolveSlot.IsVisible);
            Assert.True(window.TitleBarSolveStatus.IsVisible);
            Assert.Equal(new Thickness(0, 0, 6, 0), window.MenuBarSolveSlot.Margin);
            Assert.Equal(BoundsIn(Named<MenuBarRow>(window, "MenuBar"), window).Right - 6, BoundsIn(window.MenuBarSolveSlot, window).Right, 0.5);
            Assert.False(window.TitleBarRowControl.IsVisible);
        }

        [AvaloniaFact]
        public void KdeSolveStatusDrawsAsACapsuleAtTheCanvasCornerWithBothHidden() {
            using var rig = LinuxFrameRig.Open(UiChrome.Kde, configure: s => { s.ShowToolbar = false; s.ShowMenuBar = false; });
            MainWindow window = rig.Window;
            Settle();

            Assert.Same(window.CanvasSolveCapsule, window.TitleBarSolveStatus.Parent);
            Assert.True(window.CanvasSolveCapsule.IsVisible);
            Assert.False(window.MenuBarSolveSlot.IsVisible);
            Assert.Equal(new Thickness(0, 12, 12, 0), window.CanvasSolveCapsule.Margin);
            Rect capsule = BoundsIn(window.CanvasSolveCapsule, window.GraphViewerHost);
            Assert.Equal(12, capsule.Top, 0.5);
            Assert.Equal(window.GraphViewerHost.Bounds.Width - 12, capsule.Right, 0.5);
        }

        [AvaloniaFact]
        public void KdeBringsTheMenuBarSolveStatusBackToTheToolbarWhenItReturns() {
            using var rig = LinuxFrameRig.Open(UiChrome.Kde, configure: s => s.ShowToolbar = false);
            rig.Window.Settings = new AppSettings { ShowToolbar = true };
            Settle();

            Assert.True(rig.Window.TitleBarRowControl.IsVisible);
            Assert.False(rig.Window.TitleBarSolveStatus.IsVisible);
            Assert.False(rig.Window.MenuBarSolveSlot.IsVisible);
            Assert.False(rig.Window.CanvasSolveCapsule.IsVisible);
            Assert.NotSame(rig.Window.MenuBarSolveSlot, rig.Window.TitleBarSolveStatus.Parent);
            Assert.NotSame(rig.Window.CanvasSolveCapsule, rig.Window.TitleBarSolveStatus.Parent);
        }

        [AvaloniaFact]
        public void GnomeFrameKeepsTheExtendedClientAreaWithBorderOnlyDecorations() {
            using var rig = LinuxFrameRig.Open(UiChrome.Gnome);
            Assert.True(rig.Window.ExtendClientAreaToDecorationsHint);
            Assert.Equal(WindowDecorations.BorderOnly, rig.Window.WindowDecorations);
        }

        [AvaloniaFact]
        public void GnomeHeaderBarIsTheMainKindWithNoInset() {
            using var rig = LinuxFrameRig.Open(UiChrome.Gnome);
            Settle();
            HeaderBar bar = rig.Window.MainHeaderBar!;

            Assert.True(bar.IsVisible);
            Assert.Equal(HeaderBarKind.Main, bar.Kind);
            Assert.Equal(52, bar.Bounds.Height);
            Assert.Equal(0, BoundsIn(bar, rig.Window).Left);
            Assert.Same(rig.Window.Toolbar, bar.CenterContent);
            Assert.Same(rig.Window.GraphNameButton, bar.StartContent);
        }

        [AvaloniaFact]
        public void GnomeMainHeaderBarPaintsNoTitleOverTheToolbar() {
            using var rig = LinuxFrameRig.Open(UiChrome.Gnome);
            MainWindow window = rig.Window;
            SetGraphName(window, "Megabase");
            SetDirty(window, true);
            Settle();

            Panel titleBox = Named<Panel>(window, "PART_TitleBox");
            Assert.False(titleBox.IsEffectivelyVisible);
            Assert.True(string.IsNullOrEmpty(window.MainHeaderBar!.Title));
            Assert.True(string.IsNullOrEmpty(window.MainHeaderBar.Subtitle));

            window.Settings = new AppSettings { ShowToolbar = false };
            Settle();
            Assert.True(titleBox.IsEffectivelyVisible);
            Assert.Equal("Megabase", window.MainHeaderBar.Title);
            Assert.Equal("Edited", window.MainHeaderBar.Subtitle);

            window.Settings = new AppSettings { ShowToolbar = true };
            Settle();
            Assert.False(titleBox.IsEffectivelyVisible);
        }

        [AvaloniaFact]
        public void GnomeHeaderBarOrdersItsPartsLeadingToTrailing() {
            using var rig = LinuxFrameRig.Open(UiChrome.Gnome, buttons: ButtonLayout.Parse("close:minimize,maximize"));
            MainWindow window = rig.Window;
            window.Width = 1800;
            Settle();
            window.UpdateLayout();
            HeaderBar bar = window.MainHeaderBar!;
            WindowButtons leading = Named<WindowButtons>(window, "PART_Leading");
            WindowButtons trailing = Named<WindowButtons>(window, "PART_Trailing");

            double leadingRight = BoundsIn(leading, window).Right;
            double graph = BoundsIn(window.GraphNameButton!, window).Left;
            double firstGroup = BoundsIn(window.Toolbar.Groups[0].Items[0], window).Left;
            double find = BoundsIn(window.Toolbar.SearchField, window).Left;
            double zoom = BoundsIn(window.Toolbar.ZoomStepper, window).Left;
            double menu = BoundsIn(window.MainMenuItem!, window).Left;
            double trailingLeft = BoundsIn(trailing, window).Left;

            Assert.True(leadingRight <= graph);
            Assert.True(graph < firstGroup);
            Assert.True(firstGroup < find);
            Assert.True(find < zoom);
            Assert.True(zoom < menu);
            Assert.True(menu < trailingLeft);
            Assert.Equal(12, trailingLeft - BoundsIn(window.MainMenuItem!, window).Right, 0.5);
            Assert.Equal(window.Bounds.Width, BoundsIn(trailing, window).Right, 0.5);
            Assert.Equal(bar.Bounds.Width, window.Bounds.Width, 0.5);
        }

        [AvaloniaFact]
        public void GnomeGraphNameButtonCarriesTheNameSubtitleAndDisclosure() {
            using var rig = LinuxFrameRig.Open(UiChrome.Gnome);
            MainWindow window = rig.Window;
            SetGraphName(window, "Megabase");
            Settle();
            Button button = window.GraphNameButton!;
            TextBlock name = Named<TextBlock>(window, "GraphNameText");
            TextBlock edited = Named<TextBlock>(window, "GraphEditedText");

            Assert.Equal("Megabase", name.Text);
            Assert.Equal(13, name.FontSize);
            Assert.Equal(FontWeight.SemiBold, name.FontWeight);
            Assert.False(edited.IsVisible);
            Assert.Equal(new Thickness(3, 6), button.Padding);
            Assert.Equal(new CornerRadius(6), button.CornerRadius);
            Assert.Equal(16, button.Margin.Right);
            Assert.Equal("Megabase, graph menu", AutomationProperties.GetName(button));
            Assert.Equal(200, name.MaxWidth);
            Assert.Contains("middle-ellipsis", name.Classes);
            Viewbox disclosure = button.GetVisualDescendants().OfType<Viewbox>().Single();
            Assert.Equal((10, 10), (disclosure.Width, disclosure.Height));

            SetDirty(window, true);
            Settle();
            Assert.True(edited.IsVisible);
            Assert.Equal("Edited", edited.Text);
            Assert.Equal(11, edited.FontSize);
            Assert.Equal(Token(window, "Foreman.Color.TextSecondary"), ColorOf(edited.Foreground));
        }

        [AvaloniaFact]
        public void GnomeGraphNameButtonShowsAnUnderscoredNameAsTyped() {
            using var rig = LinuxFrameRig.Open(UiChrome.Gnome);
            SetGraphName(rig.Window, "iron_gears");
            Settle();
            Assert.Equal("iron_gears", Named<TextBlock>(rig.Window, "GraphNameText").Text);
            Assert.Equal("iron_gears, graph menu", AutomationProperties.GetName(rig.Window.GraphNameButton!));
        }

        [AvaloniaFact]
        public void GnomeGraphNameButtonMaxWidthFollowsTheUiScale() {
            using var rig = LinuxFrameRig.Open(UiChrome.Gnome);
            WindowScaler.SetScale(1.5);
            Settle();
            Assert.Equal(300, Named<TextBlock>(rig.Window, "GraphNameText").MaxWidth);
        }

        [AvaloniaFact]
        public void GnomeGraphNameButtonHoverFillsWithControlBackgroundHover() {
            using var rig = LinuxFrameRig.Open(UiChrome.Gnome);
            MainWindow window = rig.Window;
            SetGraphName(window, "Megabase");
            Settle();
            Border fill = window.GraphNameButton!.GetVisualDescendants().OfType<Border>().First();
            Assert.Equal(Colors.Transparent, ColorOf(fill.Background));

            Rect bounds = BoundsIn(window.GraphNameButton!, window);
            window.MouseMove(bounds.Center, RawInputModifiers.None);
            Settle();

            Assert.Equal(Token(window, "Foreman.Color.ControlBackgroundHover"), ColorOf(fill.Background));
        }

        [AvaloniaFact]
        public void GnomeGraphNameButtonOpensTheGraphMenu() {
            using var rig = LinuxFrameRig.Open(UiChrome.Gnome);
            MainWindow window = rig.Window;
            Settle();

            window.GraphNameButton!.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            Settle();

            Assert.NotNull(window.OpenPopup);
            Assert.True(window.OpenPopup.Menu.IsOpen);
            Assert.Equal(window.Menus.GraphMenu!.Items.Count, window.OpenPopup.Menu.Items.Count);
            window.OpenPopup.Menu.Close();
        }

        [AvaloniaFact]
        public void GnomeLoadIsASplitItemWithARecentGraphsSegment() {
            using var rig = LinuxFrameRig.Open(UiChrome.Gnome);
            MainWindow window = rig.Window;
            Settle();
            ToolbarItem load = window.LoadItem!;

            Assert.Equal(14, load.TrailingWidth);
            Assert.Equal("Recent graphs", load.TrailingName);
            Assert.Equal("Open", AutomationProperties.GetName(load));
            Button segment = load.GetVisualDescendants().OfType<Button>().Single(b => b.Name == "PART_Trailing");
            Assert.Equal(14, segment.Bounds.Width);
            Assert.True(load.Bounds.Width - segment.Bounds.Width >= 44);
            Assert.Equal(new Thickness(1, 0, 0, 0), segment.GetVisualDescendants().OfType<Border>().First().BorderThickness);

            segment.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            Settle();
            Assert.True(window.OpenPopup!.Menu.IsOpen);
            Assert.Equal(window.Menus.LoadMenu!.Items.Count, window.OpenPopup.Menu.Items.Count);
            window.OpenPopup.Menu.Close();
        }

        [AvaloniaFact]
        public void KdeLoadIsAPlainItem() {
            using var rig = LinuxFrameRig.Open(UiChrome.Kde);
            Assert.Equal(0, rig.Window.LoadItem!.TrailingWidth);
        }

        [AvaloniaFact]
        public void GnomeMainMenuItemIsAnIconOnlyItemBeforeTheTrailingButtons() {
            using var rig = LinuxFrameRig.Open(UiChrome.Gnome);
            MainWindow window = rig.Window;
            Settle();
            ToolbarItem item = window.MainMenuItem!;

            Assert.True(item.IsVisible);
            Assert.Equal((28, 40), (item.Bounds.Width, item.Bounds.Height));
            Assert.Equal("Main Menu (F10)", item.Tooltip);
            Assert.Equal("Main Menu", AutomationProperties.GetName(item));
            Assert.Equal(Application.Current!.FindResource("Kit.Glyph.Menu.20"), item.Glyph);

            item.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            Settle();
            Assert.True(window.OpenPopup!.Menu.IsOpen);
            window.OpenPopup.Menu.Close();
        }

        [AvaloniaFact]
        public void GnomeNarrowWindowFoldsGroupsButNeverTheFixedParts() {
            using var rig = LinuxFrameRig.Open(UiChrome.Gnome, buttons: ButtonLayout.Parse("close:minimize,maximize"));
            MainWindow window = rig.Window;
            SetGraphName(window, "a_rather_long_graph_name_that_hits_the_limit");
            window.WindowState = WindowState.Normal;
            window.Width = 900;
            Settle();

            Assert.True(window.Toolbar.OverflowButton.IsVisible);
            Assert.False(window.Toolbar.Groups[3].Items[0].IsEffectivelyVisible);
            Assert.True(window.GraphNameButton!.IsEffectivelyVisible);
            Assert.True(window.MainMenuItem!.IsEffectivelyVisible);
            Assert.True(Named<WindowButtons>(window, "PART_Trailing").IsEffectivelyVisible);
            Assert.True(window.Toolbar.SearchField.Width <= 120);
            Assert.Equal(["Sync Research", "Research", "", "Export Image…", "Graph Summary", "View Options"], window.Toolbar.OverflowButton.ActionItems.Select(a => a.Text));
            Assert.True(BoundsIn(window.MainMenuItem!, window).Right <= BoundsIn(Named<WindowButtons>(window, "PART_Trailing"), window).Left + 0.5);
        }

        [AvaloniaFact]
        public void GnomeWithTheToolbarHiddenShowsACenteredTitleAndSubtitleInASmallerBar() {
            using var rig = LinuxFrameRig.Open(UiChrome.Gnome, configure: s => s.ShowToolbar = false);
            MainWindow window = rig.Window;
            SetGraphName(window, "Megabase");
            SetDirty(window, true);
            Settle();
            HeaderBar bar = window.MainHeaderBar!;

            Assert.Equal(HeaderBarKind.Secondary, bar.Kind);
            Assert.Equal(46, bar.Bounds.Height);
            Assert.Null(bar.CenterContent);
            Assert.Null(bar.StartContent);
            Assert.Equal("Megabase", bar.Title);
            Assert.Equal("Edited", bar.Subtitle);
            Panel titleBox = Named<Panel>(window, "PART_TitleBox");
            Assert.Equal(new Thickness(80, 0), titleBox.Margin);
            Assert.Equal(window.Bounds.Width / 2, BoundsIn(titleBox, window).Center.X, 1);
            Assert.True(window.TitleBarSolveStatus.IsVisible);
            Assert.True(window.MainMenuItem!.IsEffectivelyVisible);
            Assert.True(Named<WindowButtons>(window, "PART_Trailing").IsEffectivelyVisible);
            Assert.False(window.Toolbar.IsVisible);
        }

        [AvaloniaFact]
        public void GnomeHeaderBarReturnsToTheMainKindWhenTheToolbarComesBack() {
            using var rig = LinuxFrameRig.Open(UiChrome.Gnome, configure: s => s.ShowToolbar = false);
            rig.Window.Settings = new AppSettings { ShowToolbar = true };
            Settle();

            Assert.Equal(HeaderBarKind.Main, rig.Window.MainHeaderBar!.Kind);
            Assert.Equal(52, rig.Window.MainHeaderBar.Bounds.Height);
            Assert.Same(rig.Window.Toolbar, rig.Window.MainHeaderBar.CenterContent);
            Assert.False(rig.Window.TitleBarSolveStatus.IsVisible);
        }

        [AvaloniaFact]
        public void GnomeViewOptionsHasAFitToGraphButtonUnderPauseAllCalculations() {
            using var rig = LinuxFrameRig.Open(UiChrome.Gnome);
            MainWindow window = rig.Window;
            Button fit = Named<Button>(window, "FitToGraphButton");
            CheckBox pause = Named<CheckBox>(window, "PauseUpdatesCheckbox");

            Assert.Equal("Fit to Graph", fit.Content);
            Assert.Same(pause.Parent, fit.Parent);
            Panel host = Assert.IsAssignableFrom<Panel>(pause.Parent);
            Assert.Equal(host.Children.IndexOf(pause) + 1, host.Children.IndexOf(fit));
        }

        [AvaloniaFact]
        public void KdeViewOptionsHasNoFitToGraphButton() {
            using var rig = LinuxFrameRig.Open(UiChrome.Kde);
            Assert.DoesNotContain(rig.Window.GetVisualDescendants().OfType<Button>(), b => b.Name == "FitToGraphButton");
        }

        [AvaloniaTheory]
        [InlineData(UiChrome.Kde, "Research (Ctrl+Shift+T)")]
        [InlineData(UiChrome.Gnome, "Research (Shift+Ctrl+T)")]
        public void ResearchToggleTooltipNamesTheChrome(UiChrome chrome, string expected) {
            using var rig = LinuxFrameRig.Open(chrome);
            Assert.Equal(expected, ToolTip.GetTip(Item(rig.Window, "ResearchButton")));
        }

        private static ToolbarItem Item(MainWindow window, string name) =>
            window.Toolbar.Groups.SelectMany(g => g.Items).Single(i => i.Name == name);

        [AvaloniaTheory]
        [InlineData(UiChrome.Kde)]
        [InlineData(UiChrome.Gnome)]
        public void SyncTooltipsNameTheChord(UiChrome chrome) {
            using var rig = LinuxFrameRig.Open(chrome);
            MainWindow window = rig.Window;
            ToolbarItem sync = Item(window, "SyncResearchButton");
            Assert.Equal("Sync research from a save (Ctrl+R)", ToolTip.GetTip(sync));

            string folder = Path.Combine(Path.GetTempPath(), "frame-tests-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            try {
                string path = Path.Combine(folder, "Megabase.zip");
                File.WriteAllBytes(path, []);
                window.GraphCanvas.Viewer.Graph.Research = ResearchStateMapper.FromSave(new SaveFileInfo { TicksPlayed = 100 }, path, new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc));
                Assert.Equal("Sync research from “Megabase” (Ctrl+R)", ToolTip.GetTip(sync));
            } finally {
                Directory.Delete(folder, true);
            }
        }

        [AvaloniaTheory]
        [InlineData(UiChrome.Kde)]
        [InlineData(UiChrome.Gnome)]
        public void ToolbarAcceleratorTextAndZoomTooltipUseTheChordText(UiChrome chrome) {
            using var rig = LinuxFrameRig.Open(chrome);
            MainWindow window = rig.Window;
            Settle();
            Assert.Equal("Ctrl+S", AutomationProperties.GetAcceleratorKey(Item(window, "SaveButton")));
            Assert.Equal("Ctrl+N", AutomationProperties.GetAcceleratorKey(Item(window, "NewGraphButton")));
            Assert.Equal("Ctrl+O", AutomationProperties.GetAcceleratorKey(Item(window, "LoadGraphButton")));
            Assert.Equal("Ctrl+R", AutomationProperties.GetAcceleratorKey(Item(window, "SyncResearchButton")));
            Assert.Equal(chrome == UiChrome.Kde ? "Ctrl+Shift+E" : "Shift+Ctrl+E", AutomationProperties.GetAcceleratorKey(Item(window, "ExportImageButton")));
            Button readout = window.Toolbar.ZoomStepper.GetVisualDescendants().OfType<Button>().Single(b => b.Name == "PART_Readout");
            Assert.Equal("Actual Size (Ctrl+0)", ToolTip.GetTip(readout));
        }

        [AvaloniaTheory]
        [InlineData(UiChrome.Kde)]
        [InlineData(UiChrome.Gnome)]
        public void MinimumSizeIsTheClientArea900By600(UiChrome chrome) {
            using var rig = LinuxFrameRig.Open(chrome);
            Assert.Equal((900d, 600d), (rig.Window.MinWidth, rig.Window.MinHeight));
        }

        [AvaloniaTheory]
        [InlineData(UiChrome.Kde, "Megabase [modified] — Foreman 2")]
        [InlineData(UiChrome.Gnome, "Megabase — Foreman 2")]
        public void WindowTitleFollowsTheChromePattern(UiChrome chrome, string dirtyTitle) {
            using var rig = LinuxFrameRig.Open(chrome);
            SetGraphName(rig.Window, "Megabase");
            Assert.Equal("Megabase — Foreman 2", rig.Window.Title);
            SetDirty(rig.Window, true);
            Settle();
            Assert.Equal(dirtyTitle, rig.Window.Title);
        }
    }
}
