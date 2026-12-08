using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Controls.Shapes;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Foreman.Kit.Composites;
using Foreman.Kit.Platform;
using Foreman.Kit.Tests.support;
using System;
using System.Linq;
using Xunit;

namespace Foreman.Kit.Tests.Composites {
    public sealed class AlertFrameLinuxTests {
        private sealed class Rig : IDisposable {
            private readonly KitFixture fixture = new();
            private readonly LinuxTokenScope tokens = new();
            private readonly IDisposable chrome;

            public Rig(UiChrome chromeKind) {
                chrome = Chrome.UseOverride(chromeKind, hostIsMac: false);
                ChromeClasses.Apply(fixture.Window);
                fixture.Window.Width = 900;
                fixture.Window.Height = 600;
            }

            public KitFixture Fixture => fixture;

            public AlertFrame Show(AlertKind kind, SheetWidthClass width = SheetWidthClass.Alert, params Button[] buttons) {
                Application.Current!.TryGetResource("Kit.AlertFrame", null, out object? theme);
                Application.Current.TryGetResource("Kit.ButtonRow", null, out object? rowTheme);
                var row = new ButtonRow { Theme = (ControlTheme)rowTheme! };
                foreach (Button button in buttons.Length > 0 ? buttons : [Btn("Cancel", ButtonRowRole.Cancel), Btn("Delete", ButtonRowRole.Destructive)])
                    row.Items.Add(button);
                var alert = new AlertFrame {
                    Theme = (ControlTheme)theme!,
                    Icon = new RenderTargetBitmap(new PixelSize(1, 1)),
                    Headline = "Delete this graph?",
                    InformativeText = "You can’t undo this action.",
                    Kind = kind,
                    WidthClass = width,
                    Buttons = row,
                };
                fixture.Window.Content = alert;
                Dispatcher.UIThread.RunJobs();
                alert.IsOpen = true;
                AnimationClock.Settle();
                return alert;
            }

            public void Dispose() {
                chrome.Dispose();
                tokens.Dispose();
                fixture.Dispose();
            }
        }

        private static Button Btn(string text, ButtonRowRole role) {
            Application.Current!.TryGetResource("Kit.Button", null, out object? theme);
            var button = new Button { Theme = (ControlTheme)theme!, Content = text };
            ButtonRow.SetRole(button, role);
            return button;
        }

        private static T Part<T>(AlertFrame alert, string name) where T : Visual =>
            alert.GetVisualDescendants().OfType<T>().Single(v => (v as StyledElement)?.Name == name);

        private static Point Origin(Visual visual, Visual relativeTo) => visual.TranslatePoint(new Point(0, 0), relativeTo)!.Value;

        private static void AssertNear(double expected, double actual) => Assert.InRange(actual, expected - 1, expected + 1);

        [AvaloniaTheory]
        [InlineData(AlertKind.Warning, "Foreman.Color.Warning")]
        [InlineData(AlertKind.Error, "Foreman.Color.Error")]
        public void KdeShowsTheAlertGlyphAt32OnTheLeadingSide(AlertKind kind, string colourKey) {
            using var rig = new Rig(UiChrome.Kde);
            AlertFrame alert = rig.Show(kind);
            Path glyph = Part<Path>(alert, "PART_Glyph");
            Assert.True(glyph.IsVisible);
            Assert.Equal(32, glyph.Bounds.Width);
            Assert.Equal(32, glyph.Bounds.Height);
            Application.Current!.TryGetResource("Kit.Glyph.Alert.32", null, out object? geometry);
            Assert.Equal(((Geometry)geometry!).ToString(), glyph.Data!.ToString());
            Assert.Equal(((ISolidColorBrush)rig.Fixture.Brush(colourKey)).Color, ((ISolidColorBrush)glyph.Stroke!).Color);
            Assert.False(Part<Image>(alert, "PART_Icon").IsVisible);
        }

        [AvaloniaFact]
        public void KdeShowsNoGlyphForInformation() {
            using var rig = new Rig(UiChrome.Kde);
            AlertFrame alert = rig.Show(AlertKind.Information);
            Assert.False(Part<Path>(alert, "PART_Glyph").IsVisible);
            TextBlock headline = Part<TextBlock>(alert, "PART_Headline");
            Assert.Equal(TextAlignment.Start, headline.TextAlignment);
        }

        [AvaloniaFact]
        public void KdeTextIsLeftAlignedTwelveAfterTheGlyphAndButtonsTrail() {
            using var rig = new Rig(UiChrome.Kde);
            AlertFrame alert = rig.Show(AlertKind.Warning);
            Path glyph = Part<Path>(alert, "PART_Glyph");
            TextBlock headline = Part<TextBlock>(alert, "PART_Headline");
            Assert.Equal(TextAlignment.Start, headline.TextAlignment);
            AssertNear(Origin(glyph, alert).X + 32 + 12, Origin(headline, alert).X);

            ButtonRow row = alert.GetVisualDescendants().OfType<ButtonRow>().Single();
            Button[] buttons = [.. row.Items.OfType<Button>().OrderBy(b => b.Bounds.X)];
            Assert.Equal(["Delete", "Cancel"], buttons.Select(b => (string)b.Content!));
            Border panel = alert.GetVisualDescendants().OfType<Border>().First(b => b.Name == "PART_Panel");
            AssertNear(Origin(panel, alert).X + panel.Bounds.Width - 1 - 20, Origin(buttons[^1], alert).X + buttons[^1].Bounds.Width);
        }

        [AvaloniaFact]
        public void GnomeShowsNoIconAndCentresTheTextFourApart() {
            using var rig = new Rig(UiChrome.Gnome);
            AlertFrame alert = rig.Show(AlertKind.Warning);
            Assert.False(Part<Path>(alert, "PART_Glyph").IsVisible);
            Assert.False(Part<Image>(alert, "PART_Icon").IsVisible);

            TextBlock headline = Part<TextBlock>(alert, "PART_Headline");
            TextBlock informative = Part<TextBlock>(alert, "PART_Informative");
            Assert.Equal(13, headline.FontSize);
            Assert.Equal(FontWeight.SemiBold, headline.FontWeight);
            Assert.Equal(TextAlignment.Center, headline.TextAlignment);
            Assert.Equal(TextAlignment.Center, informative.TextAlignment);
            Assert.Equal(rig.Fixture.Brush("Foreman.Color.TextSecondary").ToString(), informative.Foreground!.ToString());
            AssertNear(4, Origin(informative, alert).Y - (Origin(headline, alert).Y + headline.Bounds.Height));
        }

        [AvaloniaFact]
        public void GnomeButtonsSitSixteenBelowFillTheCardAndAreEqualWidthEightApart() {
            using var rig = new Rig(UiChrome.Gnome);
            AlertFrame alert = rig.Show(AlertKind.Warning);
            TextBlock informative = Part<TextBlock>(alert, "PART_Informative");
            ButtonRow row = alert.GetVisualDescendants().OfType<ButtonRow>().Single();
            Button[] buttons = [.. row.Items.OfType<Button>().OrderBy(b => b.Bounds.X)];
            Assert.Equal(["Cancel", "Delete"], buttons.Select(b => (string)b.Content!));
            AssertNear(16, Origin(row, alert).Y - (Origin(informative, alert).Y + informative.Bounds.Height));
            Assert.Equal(buttons[0].Bounds.Width, buttons[1].Bounds.Width, 0.5);
            AssertNear(8, buttons[1].Bounds.X - buttons[0].Bounds.Right);
            AssertNear(row.Bounds.Width, buttons[1].Bounds.Right - buttons[0].Bounds.X);
        }

        [AvaloniaFact]
        public void GnomeStacksReversedWhenTheButtonsDoNotFitAtTheMinimumWidth() {
            using var rig = new Rig(UiChrome.Gnome);
            AlertFrame alert = rig.Show(AlertKind.Warning, SheetWidthClass.Alert,
                Btn("Show Log…", ButtonRowRole.Helper), Btn("Other", ButtonRowRole.Other), Btn("Cancel", ButtonRowRole.Cancel), Btn("Try Again", ButtonRowRole.Default));
            ButtonRow row = alert.GetVisualDescendants().OfType<ButtonRow>().Single();
            Button[] buttons = [.. row.Items.OfType<Button>().OrderBy(b => b.Bounds.Y)];
            Assert.Equal(["Try Again", "Cancel", "Other", "Show Log…"], buttons.Select(b => (string)b.Content!));
            Assert.All(buttons, b => Assert.Equal(row.Bounds.Width, b.Bounds.Width, 0.5));
        }

        [AvaloniaFact]
        public void ThreeButtonsFitSideBySideInTheStandardCard() {
            using var rig = new Rig(UiChrome.Gnome);
            AlertFrame alert = rig.Show(AlertKind.Warning, SheetWidthClass.Standard,
                Btn("Keep Them", ButtonRowRole.Other), Btn("Cancel", ButtonRowRole.Cancel), Btn("Clear Them", ButtonRowRole.Default));
            ButtonRow row = alert.GetVisualDescendants().OfType<ButtonRow>().Single();
            Button[] buttons = [.. row.Items.OfType<Button>()];
            Assert.Single(buttons.Select(b => b.Bounds.Y).Distinct());
            Assert.Equal(["Keep Them", "Cancel", "Clear Them"], buttons.OrderBy(b => b.Bounds.X).Select(b => (string)b.Content!));
            Assert.All(buttons, b => Assert.True(b.Bounds.Width >= 64));
        }

        [AvaloniaFact]
        public void AMacChromeStillShowsTheAppIconAndNoGlyph() {
            using var fixture = new KitFixture();
            using var chrome = Chrome.UseOverride(UiChrome.Mac, hostIsMac: true);
            Application.Current!.TryGetResource("Kit.AlertFrame", null, out object? theme);
            var alert = new AlertFrame { Theme = (ControlTheme)theme!, Icon = new RenderTargetBitmap(new PixelSize(1, 1)), Headline = "h", Kind = AlertKind.Error };
            fixture.Window.Content = alert;
            Dispatcher.UIThread.RunJobs();
            Assert.True(Part<Image>(alert, "PART_Icon").IsVisible);
            Assert.False(Part<Path>(alert, "PART_Glyph").IsVisible);
        }
    }
}
