using Avalonia.Controls;
using Foreman.App.Menus;
using Foreman.App.Platform.Linux;
using Foreman.Kit.Platform;
using System.Linq;
using Xunit;

namespace Foreman.App.Tests.Platform {
    public class GnomeMenuModelTests {
        private const UiChrome Gnome = UiChrome.Gnome;

        private static string[] NoSeparators(NativeMenu menu) => [.. MenuText.Lines(menu, Gnome).Where(l => l != "—")];

        [Fact]
        public void MainMenuHoldsTenItems() => Assert.Equal([
            "Welcome to Foreman|Shift+Ctrl+1", "Preset Comparator|", "[x] Show Inspector|F9", "[x] Pin Inspector|Shift+F9", "[x] Show Toolbar|",
            "Fullscreen|F11", "Preferences|Ctrl+,", "Keyboard Shortcuts|Ctrl+?", "Help|F1", "About Foreman 2|"], NoSeparators(GnomeMenuModel.BuildMainMenu(StubCommands.Resolve)));

        [Fact]
        public void MainMenuSections() => Assert.Equal(
            ["Welcome to Foreman|Shift+Ctrl+1", "Preset Comparator|", "—", "[x] Show Inspector|F9", "[x] Pin Inspector|Shift+F9", "[x] Show Toolbar|", "Fullscreen|F11", "—",
             "Preferences|Ctrl+,", "Keyboard Shortcuts|Ctrl+?", "Help|F1", "About Foreman 2|"], MenuText.Lines(GnomeMenuModel.BuildMainMenu(StubCommands.Resolve), Gnome));

        [Fact]
        public void GraphMenuHoldsTenItems() => Assert.Equal([
            "Rename…|", "Duplicate|Shift+Ctrl+S", "Revert To ▸|", "Sync Research|Ctrl+R", "Sync Research From Another Save…|Shift+Ctrl+R", "Research|Shift+Ctrl+T",
            "Show Networks|Shift+Ctrl+N", "Import Graph…|", "Export as .fjson…|", "Export Image…|Shift+Ctrl+E"], NoSeparators(GnomeMenuModel.BuildGraphMenu(StubCommands.Resolve)));

        [Fact]
        public void RevertToHoldsTwoItems() {
            NativeMenu graph = GnomeMenuModel.BuildGraphMenu(StubCommands.Resolve);
            NativeMenu revert = graph.Items.OfType<NativeMenuItem>().Single(i => i.Header == "Revert To").Menu!;
            Assert.Equal(["Last Saved Version", "Browse Versions…"], revert.Items.OfType<NativeMenuItem>().Select(i => i.Header));
        }

        [Fact]
        public void LoadMenuHoldsOpenThenTheRecentGraphs() {
            var recent = new NativeMenu {
                Items = { new NativeMenuItem("iron gears"), new NativeMenuItem("copper"), new NativeMenuItemSeparator(), new NativeMenuItem("Clear Recent Graphs") },
            };
            NativeMenu load = GnomeMenuModel.BuildLoadMenu(StubCommands.Resolve, recent);
            Assert.Equal(["Open…|Ctrl+O", "—", "iron gears|", "copper|", "—", "Clear Recent Graphs|"], MenuText.Lines(load, Gnome));
            Assert.Empty(recent.Items);
        }

        [Fact]
        public void ReplacingTheRecentGraphsKeepsOpen() {
            NativeMenu load = GnomeMenuModel.BuildLoadMenu(StubCommands.Resolve, new NativeMenu { Items = { new NativeMenuItem("old") } });
            GnomeMenuModel.ReplaceRecent(load, new NativeMenu { Items = { new NativeMenuItem("new") } });
            Assert.Equal(["Open…|Ctrl+O", "—", "new|"], MenuText.Lines(load, Gnome));
        }

        [Fact]
        public void NoItemHasAnIcon() =>
            Assert.All(MenuText.All(GnomeMenuModel.BuildMainMenu(StubCommands.Resolve)).Concat(MenuText.All(GnomeMenuModel.BuildGraphMenu(StubCommands.Resolve))), i => Assert.Null(i.Icon));
    }
}
