using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Foreman.Kit.Controls;
using Foreman.Kit.Platform;
using Foreman.Kit.Tests.support;
using System;
using System.Linq;
using Xunit;

namespace Foreman.Kit.Tests.Controls {
    public sealed class PopUpLinuxTests {
        private sealed class Rig : IDisposable {
            private readonly KitFixture fixture = new();
            private readonly LinuxTokenScope tokens = new();
            private readonly IDisposable chrome;

            public Rig(UiChrome chromeKind) {
                chrome = Chrome.UseOverride(chromeKind, hostIsMac: false);
                ChromeClasses.Apply(fixture.Window);
            }

            public KitFixture Fixture => fixture;

            public PopUp Show(bool pullDown = false, bool icon = false) {
                Application.Current!.TryGetResource("Kit.PopUp", null, out object? theme);
                var popup = new PopUp { Theme = (ControlTheme)theme!, IsPullDown = pullDown };
                popup.Items.Add("Items / s");
                popup.SelectedItem = "Items / s";
                if (icon)
                    popup.Icon = new RenderTargetBitmap(new PixelSize(16, 16));
                fixture.Window.Content = popup;
                Dispatcher.UIThread.RunJobs();
                return popup;
            }

            public void Dispose() {
                chrome.Dispose();
                tokens.Dispose();
                fixture.Dispose();
            }
        }

        private static Border Indicator(PopUp popup) => popup.GetVisualDescendants().OfType<Border>().Single(b => b.Name == "PART_Indicator");
        private static Path IndicatorPath(PopUp popup) => Indicator(popup).GetVisualDescendants().OfType<Path>().Single();
        private static Path PulldownChevron(PopUp popup) => popup.GetVisualDescendants().OfType<Path>().Single(p => p.Name == "PART_PulldownChevron");

        private static Geometry Glyph(string key) {
            Assert.True(Application.Current!.TryGetResource(key, null, out object? value));
            return Assert.IsAssignableFrom<Geometry>(value);
        }

        [AvaloniaTheory]
        [InlineData(UiChrome.Kde, false)]
        [InlineData(UiChrome.Gnome, false)]
        [InlineData(UiChrome.Kde, true)]
        [InlineData(UiChrome.Gnome, true)]
        public void Linux_IndicatorIsTransparentWithASingleTenPointChevronInTextSecondary(UiChrome chrome, bool icon) {
            using var rig = new Rig(chrome);
            PopUp popup = rig.Show(icon: icon);

            Assert.Equal(Colors.Transparent, Assert.IsAssignableFrom<ISolidColorBrush>(Indicator(popup).Background).Color);
            Path path = IndicatorPath(popup);
            Assert.Equal(Glyph("Kit.Glyph.Chevron.10").ToString(), path.Data!.ToString());
            Assert.Equal(10, path.Width);
            Assert.Equal(10, path.Height);
            Assert.Equal(Assert.IsAssignableFrom<ISolidColorBrush>(rig.Fixture.Brush("Foreman.Color.TextSecondary")).Color, Assert.IsAssignableFrom<ISolidColorBrush>(path.Fill).Color);
            Viewbox box = Assert.IsType<Viewbox>(Indicator(popup).GetVisualDescendants().Single(v => v is Viewbox));
            Assert.Equal(10, box.Width);
            Assert.Equal(10, box.Height);
        }

        [AvaloniaFact]
        public void NoClasses_KeepsTheAccentFilled16BoxWithPairedChevrons() {
            using var fixture = new KitFixture();
            Application.Current!.TryGetResource("Kit.PopUp", null, out object? theme);
            var popup = new PopUp { Theme = (ControlTheme)theme! };
            popup.Items.Add("Items / s");
            fixture.Window.Content = popup;
            Dispatcher.UIThread.RunJobs();

            Border indicator = Indicator(popup);
            Assert.Equal(16, indicator.Width);
            Assert.Equal(Assert.IsAssignableFrom<ISolidColorBrush>(fixture.Brush("Foreman.Color.Accent")).Color, Assert.IsAssignableFrom<ISolidColorBrush>(indicator.Background).Color);
            Assert.Equal(Glyph("Kit.Glyph.PopUpChevrons.16").ToString(), IndicatorPath(popup).Data!.ToString());
        }

        [AvaloniaTheory]
        [InlineData(UiChrome.Kde)]
        [InlineData(UiChrome.Gnome)]
        public void Linux_PullDownKeepsItsOwnChevronAndHidesTheIndicator(UiChrome chrome) {
            using var rig = new Rig(chrome);
            PopUp popup = rig.Show(pullDown: true);

            Assert.False(Indicator(popup).IsVisible);
            Path chevron = PulldownChevron(popup);
            Assert.Equal(Glyph("Kit.Glyph.Chevron.10").ToString(), chevron.Data!.ToString());
            Assert.Equal(Assert.IsAssignableFrom<ISolidColorBrush>(rig.Fixture.Brush("Foreman.Color.TextTertiary")).Color, Assert.IsAssignableFrom<ISolidColorBrush>(chevron.Fill).Color);
        }

        [AvaloniaTheory]
        [InlineData(UiChrome.Kde)]
        [InlineData(UiChrome.Gnome)]
        public void Linux_MenuButtonKeepsItsTertiaryChevron(UiChrome chrome) {
            using var rig = new Rig(chrome);
            Application.Current!.TryGetResource("Kit.MenuButton", null, out object? theme);
            var button = new MenuButton { Theme = (ControlTheme)theme!, Label = "Add" };
            rig.Fixture.Window.Content = button;
            Dispatcher.UIThread.RunJobs();

            Path chevron = button.GetVisualDescendants().OfType<Path>().Single(p => p.Name == "PART_Chevron");
            Assert.Equal(Glyph("Kit.Glyph.Chevron.10").ToString(), chevron.Data!.ToString());
            Assert.Equal(Assert.IsAssignableFrom<ISolidColorBrush>(rig.Fixture.Brush("Foreman.Color.TextTertiary")).Color, Assert.IsAssignableFrom<ISolidColorBrush>(chevron.Fill).Color);
            Assert.Equal(10, chevron.FindAncestorOfType<Viewbox>()!.Width);
        }
    }
}
