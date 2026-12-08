using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Foreman.Kit.Composites;
using Foreman.Kit.Platform;
using Xunit;

namespace Foreman.Kit.Tests.Composites {
    public sealed class PopoverCancelChordTests {
        private static bool Cancels(UiChrome chrome, Key key, KeyModifiers modifiers = KeyModifiers.None) {
            using var _ = Chrome.UseOverride(chrome, hostIsMac: chrome == UiChrome.Mac);
            return PopoverFrame.IsCancelKey(new KeyEventArgs { Key = key, KeyModifiers = modifiers });
        }

        [AvaloniaTheory]
        [InlineData(UiChrome.Mac)]
        [InlineData(UiChrome.Kde)]
        [InlineData(UiChrome.Gnome)]
        public void Escape_CancelsUnderEveryChrome(UiChrome chrome) => Assert.True(Cancels(chrome, Key.Escape));

        [AvaloniaTheory]
        [InlineData(UiChrome.Kde)]
        [InlineData(UiChrome.Gnome)]
        public void Linux_ControlPeriodCancels_MetaPeriodDoesNot(UiChrome chrome) {
            Assert.True(Cancels(chrome, Key.OemPeriod, KeyModifiers.Control));
            Assert.False(Cancels(chrome, Key.OemPeriod, KeyModifiers.Meta));
        }

        [AvaloniaFact]
        public void Mac_MetaPeriodCancels_ControlPeriodDoesNot() {
            Assert.True(Cancels(UiChrome.Mac, Key.OemPeriod, KeyModifiers.Meta));
            Assert.False(Cancels(UiChrome.Mac, Key.OemPeriod, KeyModifiers.Control));
        }
    }
}
