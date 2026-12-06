using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Foreman.App.Services;
using Foreman.App.Tests.support;
using Foreman.App.ViewModels;
using Foreman.App.Views;
using Foreman.DataCaching;
using Foreman.Kit.Composites;
using Foreman.Kit.Controls;
using Foreman.Kit.Platform;
using Foreman.Kit.Platform.Linux;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Xunit;

namespace Foreman.App.Tests.Views {
    public sealed class SecondaryWindowFrameTests {
        private static void Settle() => Dispatcher.UIThread.RunJobs();

        private static HeaderBar? Bar(Window window) => window.GetVisualDescendants().OfType<HeaderBar>().SingleOrDefault();

        private static T Named<T>(Window window, string name) where T : Control => window.GetVisualDescendants().OfType<T>().Single(c => c.Name == name);

        private static double Top(Visual visual, Visual root) => visual.TranslatePoint(default, root)!.Value.Y;

        private static T Shown<T>(T window) where T : Window {
            window.Show();
            Settle();
            return window;
        }

        private static AddBrowserWindow NewBrowser() {
            CatalogFixture fx = CatalogFixture.WithGroups();
            var settings = new AppSettings();
            var vm = new AddBrowserViewModel(new AddCatalog(fx.Cache, settings), fx.Cache, settings, (_, _) => null);
            return new AddBrowserWindow { DataContext = vm };
        }

        private static void AssertKdeFrame(Window window) {
            Assert.False(window.ExtendClientAreaToDecorationsHint);
            Assert.Equal(WindowDecorations.Full, window.WindowDecorations);
            Assert.Null(Bar(window));
        }

        private static void AssertGnomeFrame(Window window) {
            Assert.True(window.ExtendClientAreaToDecorationsHint);
            Assert.Equal(WindowDecorations.BorderOnly, window.WindowDecorations);
            Assert.Equal(46, window.ExtendClientAreaTitleBarHeightHint);
            HeaderBar bar = Assert.IsType<HeaderBar>(Bar(window));
            Assert.Equal(HeaderBarKind.Secondary, bar.Kind);
            Assert.Equal(46, bar.Bounds.Height);
            Assert.Equal(ButtonLayout.Current, bar.Layout);
        }

        [AvaloniaFact]
        public async Task GnomeHeaderBarFollowsTheButtonLayoutWhenTheDeferredPortalReadAnswers() {
            using IDisposable chrome = Chrome.UseOverride(UiChrome.Gnome, hostIsMac: false);
            Avalonia.Markup.Xaml.Styling.ResourceInclude? tokens = ((App)Application.Current!).MergeChromeTokens(UiChrome.Gnome);
            var answer = new TaskCompletionSource<ButtonLayout>();
            using IDisposable reader = ButtonLayout.UseStartupReader(() => answer.Task);
            AddBrowserWindow window = Shown(NewBrowser());
            HeaderBar bar = Assert.IsType<HeaderBar>(Bar(window));
            Assert.Equal(ButtonLayout.Resolve(null, Environment.GetEnvironmentVariable), bar.Layout);

            answer.SetResult(ButtonLayout.Parse("close:"));
            for (int i = 0; i < 600 && bar.Layout != ButtonLayout.Parse("close:"); i++) {
                Settle();
                await Task.Delay(50, TestContext.Current.CancellationToken);
            }

            Assert.Equal(ButtonLayout.Parse("close:"), bar.Layout);
            window.Close();
            if (tokens is not null)
                Application.Current!.Resources.MergedDictionaries.Remove(tokens);
        }

        [AvaloniaFact]
        public void AddToGraphKdeKeepsTheServerFrameAndTheFixedTitle() {
            using var scope = ChromeScope.Open(UiChrome.Kde);
            AddBrowserWindow window = Shown(NewBrowser());

            Assert.Equal("Add to Graph — Foreman 2", window.Title);
            AssertKdeFrame(window);
            Assert.Equal(new Size(760, 520), window.ClientSize);
            Assert.Equal(520, window.MinHeight);
        }

        [AvaloniaFact]
        public void AddToGraphGnomeDrawsTheHeaderBarAboveTheUnchangedToolbarRow() {
            using var scope = ChromeScope.Open(UiChrome.Gnome);
            AddBrowserWindow window = Shown(NewBrowser());

            Assert.Equal("Add to Graph — Foreman 2", window.Title);
            AssertGnomeFrame(window);
            Assert.Equal("Add to Graph", Bar(window)!.Title);
            Assert.True(Top(Named<Border>(window, "ToolbarRow"), window) >= 46);
            Assert.Equal(new Size(760, 566), window.ClientSize);
            Assert.Equal(566, window.MinHeight);
        }

        [AvaloniaFact]
        public void GnomePreviewOnAMacHostDrawsTheHeaderWithNoNativeDecorations() {
            using var scope = ChromeScope.Open(UiChrome.Gnome, hostIsMac: true);
            AddBrowserWindow window = Shown(NewBrowser());

            Assert.True(window.ExtendClientAreaToDecorationsHint);
            Assert.Equal(WindowDecorations.None, window.WindowDecorations);
            Assert.Equal("Add to Graph", Bar(window)!.Title);
        }

        [AvaloniaFact]
        public void AddToGraphOnTheMacKeepsTheNativeTitle() {
            using var scope = ChromeScope.Open(UiChrome.Mac, hostIsMac: true);
            AddBrowserWindow window = Shown(NewBrowser());

            Assert.Equal("Add to Graph", window.Title);
            Assert.Null(Bar(window));
            Assert.Equal(new Size(760, 520), window.ClientSize);
        }

        [AvaloniaFact]
        public void AddToGraphControlDigitsPickTheAddAsRoleOnBothChromes() {
            foreach (UiChrome chrome in new[] { UiChrome.Kde, UiChrome.Gnome }) {
                using var scope = ChromeScope.Open(chrome);
                AddBrowserWindow window = Shown(NewBrowser());
                var vm = (AddBrowserViewModel)window.DataContext!;
                vm.SelectCell(vm.Sections.SelectMany(s => s.Cells).First());
                BrowserRole first = vm.SelectedRole;

                WindowKeys.Press(window, Key.D2, KeyModifiers.Control);

                Assert.Equal(AddBrowserViewModel.Roles[1], vm.SelectedRole);
                Assert.NotEqual(first, vm.SelectedRole);
                WindowKeys.Press(window, Key.D1, KeyModifiers.Control);
                Assert.Equal(first, vm.SelectedRole);
                window.Close();
            }
        }

        [AvaloniaFact]
        public void AddToGraphFooterAddButtonCarriesTheAccessKeyLabelOnLinuxOnly() {
            foreach ((UiChrome chrome, bool host, string label) in new[] { (UiChrome.Kde, false, "_Add"), (UiChrome.Gnome, false, "_Add"), (UiChrome.Mac, true, "Add") }) {
                using var scope = ChromeScope.Open(chrome, host);
                AddBrowserWindow window = Shown(NewBrowser());

                Button add = Named<ButtonRow>(window, "FooterButtons").Items.OfType<Button>().Single(b => b.Content is string text && text.Replace("_", "") == "Add");
                Assert.Equal(label, add.Content);
                window.Close();
            }
        }

        [AvaloniaFact]
        public void GraphSummaryKdeKeepsBothMacRowsAndTheFixedTitle() {
            using var scope = ChromeScope.Open(UiChrome.Kde);
            GraphSummaryWindow window = Shown(new GraphSummaryWindow());

            window.SetTitle("Megabase");
            Assert.Equal("Graph Summary — Foreman 2", window.Title);
            AssertKdeFrame(window);
            Border row = Named<Border>(window, "ToolbarRow");
            Assert.Equal(38, row.Bounds.Height);
            Assert.Same(row, window.TopSegmentControl.GetVisualAncestors().OfType<Border>().First(b => b.Name == "ToolbarRow"));
            Assert.True(window.SubSegmentControl.Bounds.Width > 0);
        }

        [AvaloniaFact]
        public void GraphSummaryGnomeMovesTheSegmentedControlIntoTheHeaderBar() {
            using var scope = ChromeScope.Open(UiChrome.Gnome);
            GraphSummaryWindow window = Shown(new GraphSummaryWindow());

            AssertGnomeFrame(window);
            HeaderBar bar = Bar(window)!;
            Assert.Same(window.TopSegmentControl, bar.CenterContent);
            Assert.Null(bar.Title);
            Assert.Equal(["Buildings", "Items and fluids", "Key nodes"], window.TopSegmentControl.Items);
            Assert.DoesNotContain(window.GetVisualDescendants().OfType<Border>(), b => b.Name == "ToolbarRow");
            Assert.True(Top(window.SubSegmentControl, window) >= 46);
        }

        [AvaloniaFact]
        public void GraphSummaryAltDigitsSwitchViewsAndControlDigitsTheSecondSegment() {
            foreach (UiChrome chrome in new[] { UiChrome.Kde, UiChrome.Gnome }) {
                using var scope = ChromeScope.Open(chrome);
                GraphSummaryWindow window = Shown(new GraphSummaryWindow());

                WindowKeys.Press(window, Key.D3, KeyModifiers.Alt);
                Assert.Equal(2, window.SegmentIndex);
                WindowKeys.Press(window, Key.D1, KeyModifiers.Alt);
                Assert.Equal(0, window.SegmentIndex);
                WindowKeys.Press(window, Key.D4, KeyModifiers.Control);
                Assert.Equal(3, window.SubSegmentControl.SelectedIndex);
                WindowKeys.Press(window, Key.D2, KeyModifiers.Control);
                Assert.Equal(1, window.SubSegmentControl.SelectedIndex);
                window.Close();
            }
        }

        [AvaloniaFact]
        public void GraphSummaryOnTheMacStillSwitchesWithCommandDigitsAndTitlesTheGraph() {
            using var scope = ChromeScope.Open(UiChrome.Mac, hostIsMac: true);
            GraphSummaryWindow window = Shown(new GraphSummaryWindow());

            window.SetTitle("Megabase");
            Assert.Equal("Graph Summary — Megabase", window.Title);
            WindowKeys.Press(window, Key.D2, KeyModifiers.Meta);
            Assert.Equal(1, window.SegmentIndex);
            WindowKeys.Press(window, Key.D1, KeyModifiers.Meta | KeyModifiers.Alt);
            Assert.Equal(0, window.SubSegmentControl.SelectedIndex);
        }

        [AvaloniaFact]
        public void ComparatorKdeAndGnomeTitleAndFrame() {
            using (ChromeScope.Open(UiChrome.Kde)) {
                PresetComparatorWindow window = Shown(new PresetComparatorWindow());
                Assert.Equal("Preset Comparator — Foreman 2", window.Title);
                AssertKdeFrame(window);
                Assert.Equal(new Size(1000, 700), window.ClientSize);
                window.Close();
            }
            using (ChromeScope.Open(UiChrome.Gnome)) {
                PresetComparatorWindow window = Shown(new PresetComparatorWindow());
                Assert.Equal("Preset Comparator — Foreman 2", window.Title);
                AssertGnomeFrame(window);
                Assert.Equal("Preset Comparator", Bar(window)!.Title);
                Assert.True(Top(window.ComparisonTabStripControl, window) >= 46);
                Assert.Equal(new Size(1000, 746), window.ClientSize);
                window.Close();
            }
        }

        [AvaloniaFact]
        public void ComparatorAltDigitsPickTheCategoryAndTheTooltipsNameThem() {
            foreach (UiChrome chrome in new[] { UiChrome.Kde, UiChrome.Gnome }) {
                using var scope = ChromeScope.Open(chrome);
                PresetComparatorWindow window = Shown(new PresetComparatorWindow());

                for (int i = 0; i < 8; i++) {
                    WindowKeys.Press(window, Key.D1 + i, KeyModifiers.Alt);
                    Assert.Equal(i, window.ComparisonTabStripControl.SelectedIndex);
                }
                Assert.Equal("Mods — Alt+1", window.ComparisonTabStripControl.Items[0].ToolTip);
                Assert.Equal("Modules — Alt+8", window.ComparisonTabStripControl.Items[7].ToolTip);
                window.Close();
            }
        }

        [AvaloniaFact]
        public void AboutKdeKeepsTheServerFrame() {
            using var scope = ChromeScope.Open(UiChrome.Kde);
            AboutWindow window = Shown(new AboutWindow("v 2.2.0"));

            Assert.Equal("About Foreman 2", window.Title);
            AssertKdeFrame(window);
            Assert.False(window.CanResize);
            Assert.False(window.CanMinimize);
        }

        [AvaloniaFact]
        public void AboutGnomeHasACloseOnlyHeaderWithNoTitle() {
            using var scope = ChromeScope.Open(UiChrome.Gnome, buttons: ButtonLayout.Parse(":minimize,maximize,close"));
            AboutWindow window = Shown(new AboutWindow("v 2.2.0"));

            Assert.Equal("About Foreman 2", window.Title);
            HeaderBar bar = Assert.IsType<HeaderBar>(Bar(window));
            Assert.Empty(bar.Layout.Leading);
            Assert.Equal([WindowButtonKind.Close], bar.Layout.Trailing);
            Assert.True(string.IsNullOrEmpty(bar.Title));
            Assert.Equal(46, bar.Bounds.Height);
        }

        [AvaloniaFact]
        public void AboutGnomeKeepsTheCloseButtonOnTheSideTheLayoutPutsIt() {
            using var scope = ChromeScope.Open(UiChrome.Gnome, buttons: ButtonLayout.Parse("close,minimize,maximize:"));
            AboutWindow window = Shown(new AboutWindow("v 2.2.0"));

            HeaderBar bar = Bar(window)!;
            Assert.Equal([WindowButtonKind.Close], bar.Layout.Leading);
            Assert.Empty(bar.Layout.Trailing);
        }

        [AvaloniaFact]
        public void AboutCommandWClosesOnTheMacAndControlWOnLinux() {
            foreach ((UiChrome chrome, bool host, KeyModifiers modifiers) in new[] { (UiChrome.Mac, true, KeyModifiers.Meta), (UiChrome.Kde, false, KeyModifiers.Control) }) {
                using var scope = ChromeScope.Open(chrome, host);
                AboutWindow window = Shown(new AboutWindow("v 2.2.0"));
                bool closed = false;
                window.Closed += (_, _) => closed = true;

                window.KeyPress(Key.W, (RawInputModifiers)modifiers, PhysicalKey.None, null);

                Assert.True(closed);
            }
        }

        private static DataLoadWindow NewLoading(List<(string, string)> alerts) =>
            new(new Preset("Factorio 2.0 Vanilla", true, true), true, DataLoadMode.AtLaunch, null,
                (_, _, _, ct) => Task.Delay(Timeout.Infinite, ct), (_, title, message) => { alerts.Add((title, message)); return Task.CompletedTask; });

        [AvaloniaFact]
        public void LoadingPresetKdeTitleAndCloseRaiseTheStillLoadingAlert() {
            using var scope = ChromeScope.Open(UiChrome.Kde);
            var alerts = new List<(string, string)>();
            DataLoadWindow window = Shown(NewLoading(alerts));

            Assert.Equal("Loading Preset — Foreman 2", window.Title);
            AssertKdeFrame(window);
            window.Close();
            Settle();

            Assert.Single(alerts);
            Assert.True(window.IsVisible);
        }

        [AvaloniaFact]
        public void LoadingPresetGnomeHasATitledHeaderWithoutWindowButtonsAndCloseRaisesTheAlert() {
            using var scope = ChromeScope.Open(UiChrome.Gnome);
            var alerts = new List<(string, string)>();
            DataLoadWindow window = Shown(NewLoading(alerts));

            Assert.Equal("Loading Preset — Foreman 2", window.Title);
            AssertGnomeFrame(window);
            HeaderBar bar = Bar(window)!;
            Assert.Equal("Loading Preset", bar.Title);
            Assert.False(bar.ShowWindowButtons);
            Assert.Equal(110 + 46, window.ClientSize.Height);
            window.Close();
            Settle();

            Assert.Single(alerts);
            Assert.True(window.IsVisible);
        }

        [AvaloniaFact]
        public void LoadingPresetControlPeriodTriggersTheSameAlertOnLinux() {
            using var scope = ChromeScope.Open(UiChrome.Kde);
            var alerts = new List<(string, string)>();
            DataLoadWindow window = Shown(NewLoading(alerts));

            WindowKeys.Press(window, Key.OemPeriod, KeyModifiers.Control);

            Assert.Single(alerts);
        }

        [AvaloniaFact]
        public void GalleryCarriesTheChromeClassesUnderKdeAndGnome() {
            DataCache cache = Task.Run(Foreman.App.Tests.Inspector.InspectorTestSupport.GetCacheAsync).GetAwaiter().GetResult();
            foreach ((UiChrome chrome, string name) in new[] { (UiChrome.Kde, "chrome-kde"), (UiChrome.Gnome, "chrome-gnome") }) {
                using var scope = ChromeScope.Open(chrome);
                var window = new GalleryWindow(cache, new AppSettings());

                Assert.Contains("platform-linux", window.Classes);
                Assert.Contains(name, window.Classes);
                window.Close();
            }
        }
    }
}
