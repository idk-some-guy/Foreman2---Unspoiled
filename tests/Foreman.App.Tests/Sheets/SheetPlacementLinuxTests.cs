using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Foreman.App.Services;
using Foreman.App.Tests.Platform;
using Foreman.App.Tests.support;
using Foreman.App.Views;
using Foreman.App.Views.Sheets;
using Foreman.Kit.Composites;
using Foreman.Kit.Platform;
using System;
using System.Linq;
using System.Threading.Tasks;
using Xunit;

namespace Foreman.App.Tests.Sheets {
    public sealed class SheetPlacementLinuxTests : IDisposable {
        public void Dispose() => MacPins.CloseAll();

        private static Point TopLeft(Visual visual, Visual relativeTo) => visual.TranslatePoint(new Point(0, 0), relativeTo)!.Value;

        private static void AssertNear(double expected, double actual) => Assert.InRange(actual, expected - 1.5, expected + 1.5);

        private static (SheetFrame Frame, Border Panel, Scrim Scrim) Open(Window window, RenameGraphSheet sheet) {
            SheetHost host = SheetHost.For(window);
            _ = host.ShowAsync(sheet);
            Dispatcher.UIThread.RunJobs();
            AnimationClock.UntilSheetOpen(sheet);
            AnimationClock.Settle();
            SheetFrame frame = SheetFixture.FrameOf(host, sheet);
            return (frame, SheetFixture.PanelOf(host, sheet), frame.GetVisualDescendants().OfType<Scrim>().Single());
        }

        [AvaloniaFact]
        public void UnderKdeTheCardSitsCentredBelowTheToolbarAndTheScrimSkipsTheMenuBarRow() {
            var rig = LinuxFrameRig.Open(UiChrome.Kde);
            using (rig) {
                MainWindow window = rig.Window;
                Dispatcher.UIThread.RunJobs();
                (SheetFrame frame, Border panel, Scrim scrim) = Open(window, new RenameGraphSheet("Green"));

                double toolbarBottom = TopLeft(window.TitleBarRowControl, window).Y + window.TitleBarRowControl.Bounds.Height;
                double menuBottom = TopLeft(window.MenuBarRowControl!, window).Y + window.MenuBarRowControl!.Bounds.Height;
                Assert.True(window.MenuBarRowControl.IsEffectivelyVisible);
                double inset = Math.Max(toolbarBottom, menuBottom);

                AssertNear(inset, TopLeft(scrim, window).Y);
                AssertNear(window.Bounds.Height, TopLeft(scrim, window).Y + scrim.Bounds.Height);
                Point centre = panel.TranslatePoint(new Point(panel.Bounds.Width / 2, panel.Bounds.Height / 2), window)!.Value;
                AssertNear(window.Bounds.Width / 2, centre.X);
                AssertNear(inset + ((window.Bounds.Height - inset) / 2), centre.Y);
                Assert.True(TopLeft(panel, window).Y >= inset);
                Assert.DoesNotContain(window.GetVisualsAt(new Point(20, menuBottom / 2)), v => v is Scrim);
                Assert.NotNull(frame);
            }
        }

        [AvaloniaFact]
        public void UnderGnomeTheCardSitsCentredBelowTheHeaderBarAndTheScrimSkipsIt() {
            var rig = LinuxFrameRig.Open(UiChrome.Gnome);
            using (rig) {
                MainWindow window = rig.Window;
                Dispatcher.UIThread.RunJobs();
                (_, Border panel, Scrim scrim) = Open(window, new RenameGraphSheet("Green"));

                HeaderBar bar = window.MainHeaderBar!;
                double inset = TopLeft(bar, window).Y + bar.Bounds.Height;

                AssertNear(inset, TopLeft(scrim, window).Y);
                Point centre = panel.TranslatePoint(new Point(panel.Bounds.Width / 2, panel.Bounds.Height / 2), window)!.Value;
                AssertNear(inset + ((window.Bounds.Height - inset) / 2), centre.Y);
                Assert.DoesNotContain(window.GetVisualsAt(new Point(20, inset / 2)), v => v is Scrim);
                Assert.True(bar.GetVisualDescendants().OfType<Button>().Single(b => b.Name == "PART_Close").IsHitTestVisible);
            }
        }

        [AvaloniaFact]
        public async Task UnderGnomeASecondaryWindowKeepsItsHeaderBarOutOfTheScrim() {
            using var gnome = Chrome.UseOverride(UiChrome.Gnome, hostIsMac: false);
            using var layout = Foreman.Kit.Platform.Linux.ButtonLayout.UseCurrent(Foreman.Kit.Platform.Linux.ButtonLayout.Fallback);
            var tokens = ((App)Application.Current!).MergeChromeTokens(UiChrome.Gnome);
            try {
                WelcomeWindow window = MacPins.OpenWelcome("Green");
                Task delete = window.DeleteRowAsync(window.ViewModel.Rows.Single());
                Dispatcher.UIThread.RunJobs();
                AnimationClock.Settle();
                HeaderBar bar = window.GetVisualDescendants().OfType<HeaderBar>().Single();
                Scrim scrim = SheetHost.For(window).GetVisualDescendants().OfType<Scrim>().First();
                double inset = TopLeft(bar, window).Y + bar.Bounds.Height;

                AssertNear(inset, TopLeft(scrim, window).Y);
                Assert.True(bar.GetVisualDescendants().OfType<Button>().Single(b => b.Name == "PART_Close").IsHitTestVisible);

                SheetHost.For(window).GetVisualDescendants().OfType<AlertSheet>().Single().NoButtonControl.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
                await delete;
            } finally {
                Application.Current!.Resources.MergedDictionaries.Remove(tokens!);
            }
        }

        [AvaloniaFact]
        public void OnTheMacTheCardStillHangsFromTheTop() {
            using var mac = PlatformModifiers.UseIsMacOs(true);
            var window = MacPins.Track(new Window { Width = 900, Height = 700, Content = new Panel() });
            window.Show();
            (_, Border panel, _) = Open(window, new RenameGraphSheet("Green"));
            Assert.Equal(0, panel.CornerRadius.TopLeft);
            Assert.Equal(0, panel.BorderThickness.Top);
            Assert.Equal(VerticalAlignmentTop, panel.VerticalAlignment);
        }

        private const Avalonia.Layout.VerticalAlignment VerticalAlignmentTop = Avalonia.Layout.VerticalAlignment.Top;
    }
}
