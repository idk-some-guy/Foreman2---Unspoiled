using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Foreman.App.Tests.support;
using Foreman.App.Views.Research;
using Foreman.Kit.Composites;
using Foreman.Kit.Controls;
using Foreman.Kit.Platform;
using Foreman.Kit.Platform.Linux;
using System.Linq;
using Xunit;

namespace Foreman.App.Tests.Views.Research {
    public sealed class ResearchWindowFrameTests {
        private static HeaderBar? Bar(Window window) => window.GetVisualDescendants().OfType<HeaderBar>().SingleOrDefault();

        private static ResearchWindow Shown() {
            var window = new ResearchWindow();
            window.Show();
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();
            return window;
        }

        private static string[] Tips(Segmented segmented) =>
            [.. segmented.GetVisualDescendants().OfType<Border>().Where(b => b.Classes.Contains("segment")).Select(b => (string)ToolTip.GetTip(b)!)];

        [AvaloniaFact]
        public void KdeKeepsThe38RowWithTheCenteredSegmentedControlAboveTheSourceBar() {
            using var scope = ChromeScope.Open(UiChrome.Kde);
            ResearchWindow window = Shown();

            Assert.Equal(new Size(620, 600), window.ClientSize);
            Assert.Equal(new Size(520, 460), new Size(window.MinWidth, window.MinHeight));
            Assert.Null(Bar(window));
            Assert.False(window.ExtendClientAreaToDecorationsHint);
            Assert.Equal(WindowDecorations.Full, window.WindowDecorations);
            Assert.Equal(38, window.ToolbarRowControl.Bounds.Height);
            Assert.Same(window.ToolbarRowControl, window.SegmentControl.GetVisualParent());
            Assert.Equal(38, window.SourceBar.TranslatePoint(default, window)!.Value.Y, 0.5);
        }

        [AvaloniaFact]
        public void GnomePutsTheSegmentedControlInTheHeaderBarAndDropsThe38Row() {
            using var scope = ChromeScope.Open(UiChrome.Gnome);
            ResearchWindow window = Shown();

            Assert.Equal(new Size(620, 600), window.ClientSize);
            Assert.Equal(new Size(520, 460), new Size(window.MinWidth, window.MinHeight));
            HeaderBar bar = Assert.IsType<HeaderBar>(Bar(window));
            Assert.Equal(HeaderBarKind.Secondary, bar.Kind);
            Assert.Equal(46, bar.Bounds.Height);
            Assert.Same(window.SegmentControl, bar.CenterContent);
            Assert.True(string.IsNullOrEmpty(bar.Title));
            Assert.Equal([WindowButtonKind.Close], bar.Layout.Trailing);
            Assert.DoesNotContain(window.GetVisualDescendants().OfType<Border>(), b => b.Name == "ToolbarRow");
            Assert.Equal(46, window.SourceBar.TranslatePoint(default, window)!.Value.Y, 0.5);
            Assert.True(window.ExtendClientAreaToDecorationsHint);
            Assert.Equal(WindowDecorations.BorderOnly, window.WindowDecorations);
        }

        [AvaloniaFact]
        public void TheTitleIsTheMiddleTruncatedGraphNameAndFollowsRenames() {
            foreach (UiChrome chrome in new[] { UiChrome.Kde, UiChrome.Gnome }) {
                using var scope = ChromeScope.Open(chrome);
                ResearchWindow window = Shown();

                window.SetTitle("Megabase");
                Assert.Equal("Research — Megabase — Foreman 2", window.Title);
                window.SetTitle("Gigabase");
                Assert.Equal("Research — Gigabase — Foreman 2", window.Title);
                window.SetTitle(new string('a', 30) + new string('b', 30));
                Assert.Equal($"Research — {new string('a', 20)}…{new string('b', 19)} — Foreman 2", window.Title);
                window.Close();
            }
        }

        [AvaloniaFact]
        public void TheMacKeepsItsTitleForm() {
            using var scope = ChromeScope.Open(UiChrome.Mac, hostIsMac: true);
            ResearchWindow window = Shown();

            window.SetTitle("Megabase");

            Assert.Equal("Research — Megabase", window.Title);
        }

        [AvaloniaFact]
        public void AltDigitsSwitchSegmentsAndTheTooltipsNameTheChords() {
            foreach (UiChrome chrome in new[] { UiChrome.Kde, UiChrome.Gnome }) {
                using var scope = ChromeScope.Open(chrome);
                ResearchWindow window = Shown();

                Assert.Equal(["Bonuses (Alt+1)", "Recipes (Alt+2)", "Technologies (Alt+3)"], Tips(window.SegmentControl));
                WindowKeys.Press(window, Key.D2, KeyModifiers.Alt);
                Assert.Equal(1, window.SegmentControl.SelectedIndex);
                WindowKeys.Press(window, Key.D3, KeyModifiers.Alt);
                Assert.Equal(2, window.SegmentControl.SelectedIndex);
                WindowKeys.Press(window, Key.D1, KeyModifiers.Alt);
                Assert.Equal(0, window.SegmentControl.SelectedIndex);
                window.Close();
            }
        }

        [AvaloniaFact]
        public void ControlWClosesOnLinuxAndTheMacKeepsCommandDigits() {
            using (ChromeScope.Open(UiChrome.Kde)) {
                ResearchWindow window = Shown();
                bool closed = false;
                window.Closed += (_, _) => closed = true;
                window.KeyPress(Key.W, (RawInputModifiers)KeyModifiers.Control, PhysicalKey.None, null);
                Assert.True(closed);
            }
            using (ChromeScope.Open(UiChrome.Mac, hostIsMac: true)) {
                ResearchWindow window = Shown();
                WindowKeys.Press(window, Key.D3, KeyModifiers.Meta);
                Assert.Equal(2, window.SegmentControl.SelectedIndex);
                Assert.All(Tips(window.SegmentControl), Assert.Null);
                window.Close();
            }
        }
    }
}
