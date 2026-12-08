using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Styling;
using Avalonia.Threading;
using Foreman.Kit.Composites;
using Foreman.Kit.Platform;
using Foreman.Kit.Tests.support;
using Xunit;

namespace Foreman.Kit.Tests.Composites {
    public sealed class RecentRowChordTests {
        private sealed class Counts {
            public int Opened;
            public int Removed;
        }

        private static Counts Press(UiChrome chrome, bool hostIsMac, Key key, KeyModifiers modifiers = KeyModifiers.None) {
            using var fixture = new KitFixture();
            using var _ = Chrome.UseOverride(chrome, hostIsMac);
            Application.Current!.TryGetResource("Kit.RecentRow", null, out object? theme);
            var row = new RecentRow { Theme = (ControlTheme)theme!, Label = "Blue science", NodeCount = 3 };
            var counts = new Counts();
            row.OpenRequested += (_, _) => counts.Opened++;
            row.RemoveRequested += (_, _) => counts.Removed++;
            var window = new Window { Width = 340, Height = 80, Content = row };
            window.Show();
            Dispatcher.UIThread.RunJobs();
            fixture.StateOf(row).KeyDown(key, modifiers);
            return counts;
        }

        [AvaloniaTheory]
        [InlineData(UiChrome.Kde)]
        [InlineData(UiChrome.Gnome)]
        public void Linux_EnterAndControlDownOpen_MetaDownDoesNot(UiChrome chrome) {
            Assert.Equal(1, Press(chrome, false, Key.Enter).Opened);
            Assert.Equal(1, Press(chrome, false, Key.Return).Opened);
            Assert.Equal(1, Press(chrome, false, Key.Down, KeyModifiers.Control).Opened);
            Assert.Equal(0, Press(chrome, false, Key.Down, KeyModifiers.Meta).Opened);
        }

        [AvaloniaTheory]
        [InlineData(UiChrome.Kde)]
        [InlineData(UiChrome.Gnome)]
        public void Linux_DeleteAndBackspaceRemove(UiChrome chrome) {
            Assert.Equal(1, Press(chrome, false, Key.Delete).Removed);
            Assert.Equal(1, Press(chrome, false, Key.Back).Removed);
        }

        [AvaloniaFact]
        public void Mac_MetaDownAndReturnOpen_BackspaceRemoves_DeleteAndControlDownDoNothing() {
            Assert.Equal(1, Press(UiChrome.Mac, true, Key.Down, KeyModifiers.Meta).Opened);
            Assert.Equal(1, Press(UiChrome.Mac, true, Key.Return).Opened);
            Assert.Equal(1, Press(UiChrome.Mac, true, Key.Back).Removed);
            Counts delete = Press(UiChrome.Mac, true, Key.Delete);
            Assert.Equal(0, delete.Removed);
            Assert.Equal(0, delete.Opened);
            Assert.Equal(0, Press(UiChrome.Mac, true, Key.Down, KeyModifiers.Control).Opened);
        }
    }
}
