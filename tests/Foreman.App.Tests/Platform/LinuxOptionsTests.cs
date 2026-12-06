using Avalonia;
using Avalonia.Headless.XUnit;
using Foreman.Kit.Platform;
using Xunit;

#pragma warning disable AVALONIA_X11_CSD, AVALONIA_X11_FORCE_CSD
namespace Foreman.App.Tests.Platform {
    public class LinuxOptionsTests {
        [Theory]
        [InlineData(UiChrome.Kde, false)]
        [InlineData(UiChrome.Gnome, true)]
        public void LinuxOptions(UiChrome chrome, bool drawn) {
            X11PlatformOptions o = Program.LinuxOptions(chrome);
            Assert.Equal(drawn, o.EnableDrawnDecorations);
            Assert.False(o.ForceDrawnDecorations);
            Assert.Equal("io.idksome.foreman2.unspoilt", o.WmClass);
            Assert.True(o.EnableSessionManagement);
            Assert.True(o.UseDBusMenu);
            Assert.True(o.UseDBusFilePicker);
        }

        [Fact]
        public void PrimaryFollowsTheChrome() {
            using (Chrome.UseOverride(UiChrome.Mac, true))
                Assert.Equal(Avalonia.Input.KeyModifiers.Meta, PlatformModifiers.Primary);
            using (Chrome.UseOverride(UiChrome.Kde, true))
                Assert.Equal(Avalonia.Input.KeyModifiers.Control, PlatformModifiers.Primary);
            using (Chrome.UseOverride(UiChrome.Gnome, false))
                Assert.Equal(Avalonia.Input.KeyModifiers.Control, PlatformModifiers.Primary);
        }

        [AvaloniaFact]
        public void LinuxTokensMergeOnlyWhenTheChromeIsNotMac() {
            var app = (App)Avalonia.Application.Current!;
            Assert.Null(app.MergeChromeTokens(UiChrome.Mac));
            var merged = app.MergeChromeTokens(UiChrome.Kde);
            try {
                Assert.NotNull(merged);
                Assert.True(app.TryGetResource("Foreman.Size.HeaderBar", null, out object? value));
                Assert.Equal(46.0, value);
            }
            finally {
                app.Resources.MergedDictionaries.Remove(merged!);
            }
            Assert.False(app.TryGetResource("Foreman.Size.HeaderBar", null, out _));
        }
    }
}
