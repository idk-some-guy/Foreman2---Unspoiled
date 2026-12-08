using Foreman.App.Menus;
using Foreman.Kit.Platform;
using Avalonia.Controls;
using System;
using System.Linq;
using Xunit;

namespace Foreman.App.Tests.Platform {
    public class WelcomeMenuTests {
        [Fact]
        public void GnomeWelcomeMenu() {
            NativeMenu menu = MenuModel.BuildWelcomeMenu(UiChrome.Gnome, StubCommands.Resolve);
            Assert.Equal(["Preferences|Ctrl+,", "Keyboard Shortcuts|Ctrl+?", "Help|F1", "About Foreman 2|"], MenuText.Lines(menu, UiChrome.Gnome));
            Assert.Equal([MenuCommand.Settings, MenuCommand.KeyboardShortcuts, MenuCommand.Help, MenuCommand.About], Commands(menu));
        }

        [Fact]
        public void KdeWelcomeMenu() {
            NativeMenu menu = MenuModel.BuildWelcomeMenu(UiChrome.Kde, StubCommands.Resolve);
            Assert.Equal(["_Configure Foreman 2…|Ctrl+Shift+,", "Foreman 2 _Handbook|F1", "_Report Bug…|", "_About Foreman 2|", "_Quit|Ctrl+Q"], MenuText.Lines(menu, UiChrome.Kde));
            Assert.Equal([MenuCommand.Settings, MenuCommand.Help, MenuCommand.ReportBug, MenuCommand.About, MenuCommand.Quit], Commands(menu));
        }

        [Fact]
        public void EachItemCommandIsTheStubForItsMenuCommand() {
            foreach (UiChrome chrome in new[] { UiChrome.Kde, UiChrome.Gnome })
                foreach (CommandMenuItem item in MenuModel.BuildWelcomeMenu(chrome, StubCommands.Resolve).Items.OfType<CommandMenuItem>())
                    Assert.Same(StubCommands.For(item.Id), item.Command);
        }

        [Fact]
        public void MacHasNoWelcomeMenu() =>
            Assert.Throws<ArgumentOutOfRangeException>(() => MenuModel.BuildWelcomeMenu(UiChrome.Mac, StubCommands.Resolve));

        private static MenuCommand[] Commands(NativeMenu menu) => [.. menu.Items.OfType<CommandMenuItem>().Select(i => i.Id)];
    }
}
