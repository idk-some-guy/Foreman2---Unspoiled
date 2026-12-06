using Avalonia.Input;
using Foreman.App.Menus;
using Foreman.Kit.Platform;
using System.Linq;
using Xunit;

namespace Foreman.App.Tests.Platform {
    public class LocalChordsTests {
        [Theory]
        [InlineData(UiChrome.Mac, KeyModifiers.Meta, KeyModifiers.Meta | KeyModifiers.Alt)]
        [InlineData(UiChrome.Kde, KeyModifiers.Alt, KeyModifiers.Control)]
        [InlineData(UiChrome.Gnome, KeyModifiers.Alt, KeyModifiers.Control)]
        public void Digits(UiChrome chrome, KeyModifiers pane, KeyModifiers subPane) {
            Assert.Equal(pane, LocalChords.PaneDigit(chrome));
            Assert.Equal(subPane, LocalChords.SubPaneDigit(chrome));
        }

        [Theory]
        [InlineData(UiChrome.Mac, "Alt+Tab", "Alt+Shift+Tab")]
        [InlineData(UiChrome.Kde, "Ctrl+]", "Ctrl+[")]
        [InlineData(UiChrome.Gnome, "Ctrl+]", "Ctrl+[")]
        public void StepLink(UiChrome chrome, string forward, string back) {
            Assert.Equal([forward], LocalChords.StepLinkForward(chrome).Select(g => Text(g, chrome)));
            Assert.Equal([back], LocalChords.StepLinkBack(chrome).Select(g => Text(g, chrome)));
        }

        [Theory]
        [InlineData(UiChrome.Mac, "Meta+Down", "Meta+Up")]
        [InlineData(UiChrome.Kde, "Control+Down", "Control+Up|Alt+Left|Escape")]
        [InlineData(UiChrome.Gnome, "Control+Down", "Control+Up|Alt+Left|Escape")]
        public void Networks(UiChrome chrome, string open, string back) {
            Assert.Equal(open.Split('|'), LocalChords.OpenNetwork(chrome).Select(Raw));
            Assert.Equal(back.Split('|'), LocalChords.BackToNetworks(chrome).Select(Raw));
        }

        [Fact]
        public void RevertRowIsMacOnly() {
            Assert.Equal(new KeyGesture(Key.Back, KeyModifiers.Meta), LocalChords.RevertRow(UiChrome.Mac));
            Assert.Null(LocalChords.RevertRow(UiChrome.Kde));
            Assert.Null(LocalChords.RevertRow(UiChrome.Gnome));
        }

        private static string Raw(KeyGesture g) => g.KeyModifiers == KeyModifiers.None ? g.Key.ToString() : $"{g.KeyModifiers}+{g.Key}";

        private static string Text(KeyGesture g, UiChrome chrome) =>
            (g.KeyModifiers.HasFlag(KeyModifiers.Control) ? "Ctrl+" : "") + (g.KeyModifiers.HasFlag(KeyModifiers.Alt) ? "Alt+" : "")
            + (g.KeyModifiers.HasFlag(KeyModifiers.Shift) ? "Shift+" : "") + (g.Key switch { Key.OemCloseBrackets => "]", Key.OemOpenBrackets => "[", _ => g.Key.ToString() });
    }
}
