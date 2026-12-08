using Avalonia.Input;
using Foreman.App.Menus;
using Foreman.Kit.Platform;
using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;

namespace Foreman.App.Tests.Platform {
    public class AcceleratorMapTests {
        [Theory]
        [InlineData(MenuCommand.NewGraph, UiChrome.Kde, "Ctrl+N")]
        [InlineData(MenuCommand.Open, UiChrome.Gnome, "Ctrl+O")]
        [InlineData(MenuCommand.Save, UiChrome.Kde, "Ctrl+S")]
        [InlineData(MenuCommand.Duplicate, UiChrome.Kde, "Ctrl+Shift+S")]
        [InlineData(MenuCommand.Duplicate, UiChrome.Gnome, "Shift+Ctrl+S")]
        [InlineData(MenuCommand.Close, UiChrome.Gnome, "Ctrl+W")]
        [InlineData(MenuCommand.Quit, UiChrome.Kde, "Ctrl+Q")]
        [InlineData(MenuCommand.ExportImage, UiChrome.Kde, "Ctrl+Shift+E")]
        [InlineData(MenuCommand.ZoomIn, UiChrome.Kde, "Ctrl++")]
        [InlineData(MenuCommand.ZoomOut, UiChrome.Gnome, "Ctrl+-")]
        [InlineData(MenuCommand.ActualSize, UiChrome.Kde, "Ctrl+0")]
        [InlineData(MenuCommand.FitToGraph, UiChrome.Gnome, "Shift+Ctrl+0")]
        [InlineData(MenuCommand.SelectAll, UiChrome.Kde, "Ctrl+A")]
        [InlineData(MenuCommand.DeselectAll, UiChrome.Gnome, "Shift+Ctrl+A")]
        [InlineData(MenuCommand.FindNode, UiChrome.Kde, "Ctrl+F")]
        [InlineData(MenuCommand.Welcome, UiChrome.Kde, "Ctrl+Shift+1")]
        [InlineData(MenuCommand.Welcome, UiChrome.Gnome, "Shift+Ctrl+1")]
        [InlineData(MenuCommand.SyncResearch, UiChrome.Kde, "Ctrl+R", "F5")]
        [InlineData(MenuCommand.SyncResearch, UiChrome.Gnome, "Ctrl+R")]
        [InlineData(MenuCommand.SyncResearchFromAnotherSave, UiChrome.Kde, "Ctrl+Shift+R")]
        [InlineData(MenuCommand.SyncResearchFromAnotherSave, UiChrome.Gnome, "Shift+Ctrl+R")]
        [InlineData(MenuCommand.Research, UiChrome.Kde, "Ctrl+Shift+T")]
        [InlineData(MenuCommand.Research, UiChrome.Gnome, "Shift+Ctrl+T")]
        [InlineData(MenuCommand.ShowGridlines, UiChrome.Kde, "Ctrl+Shift+L")]
        [InlineData(MenuCommand.ShowGridlines, UiChrome.Gnome, "Shift+Ctrl+L")]
        [InlineData(MenuCommand.ShowLogistics, UiChrome.Kde, "Ctrl+Shift+B")]
        [InlineData(MenuCommand.ShowLogistics, UiChrome.Gnome, "Shift+Ctrl+B")]
        [InlineData(MenuCommand.PauseAllCalculations, UiChrome.Kde, "Ctrl+Shift+P")]
        [InlineData(MenuCommand.PauseAllCalculations, UiChrome.Gnome, "Shift+Ctrl+P")]
        [InlineData(MenuCommand.ShowInspector, UiChrome.Kde, "F9")]
        [InlineData(MenuCommand.ShowInspector, UiChrome.Gnome, "F9")]
        [InlineData(MenuCommand.PinInspector, UiChrome.Kde, "Shift+F9")]
        [InlineData(MenuCommand.PinInspector, UiChrome.Gnome, "Shift+F9")]
        [InlineData(MenuCommand.ShowNetworks, UiChrome.Kde, "Ctrl+Shift+N")]
        [InlineData(MenuCommand.ShowNetworks, UiChrome.Gnome, "Shift+Ctrl+N")]
        [InlineData(MenuCommand.ShowToolbar, UiChrome.Kde)]
        [InlineData(MenuCommand.ShowToolbar, UiChrome.Gnome)]
        [InlineData(MenuCommand.FullScreen, UiChrome.Kde, "Ctrl+Shift+F", "F11")]
        [InlineData(MenuCommand.FullScreen, UiChrome.Gnome, "F11")]
        [InlineData(MenuCommand.Settings, UiChrome.Kde, "Ctrl+Shift+,", "Ctrl+,")]
        [InlineData(MenuCommand.Settings, UiChrome.Gnome, "Ctrl+,")]
        [InlineData(MenuCommand.Help, UiChrome.Kde, "F1")]
        [InlineData(MenuCommand.Help, UiChrome.Gnome, "F1")]
        [InlineData(MenuCommand.KeyboardShortcuts, UiChrome.Kde)]
        [InlineData(MenuCommand.KeyboardShortcuts, UiChrome.Gnome, "Ctrl+?")]
        [InlineData(MenuCommand.FindNext, UiChrome.Kde, "F3", "Ctrl+G")]
        [InlineData(MenuCommand.FindNext, UiChrome.Gnome, "Ctrl+G")]
        [InlineData(MenuCommand.FindPrevious, UiChrome.Kde, "Shift+F3", "Ctrl+Shift+G")]
        [InlineData(MenuCommand.FindPrevious, UiChrome.Gnome, "Shift+Ctrl+G")]
        [InlineData(MenuCommand.Hide, UiChrome.Kde)]
        [InlineData(MenuCommand.HideOthers, UiChrome.Gnome)]
        [InlineData(MenuCommand.Minimize, UiChrome.Kde)]
        [InlineData(MenuCommand.MainMenu, UiChrome.Kde, "F10")]
        [InlineData(MenuCommand.MainMenu, UiChrome.Gnome, "F10")]
        [InlineData(MenuCommand.ShowMenubar, UiChrome.Kde, "Ctrl+M")]
        [InlineData(MenuCommand.ShowMenubar, UiChrome.Gnome)]
        [InlineData(MenuCommand.CancelInFlight, UiChrome.Kde, "Ctrl+.")]
        [InlineData(MenuCommand.CancelInFlight, UiChrome.Gnome, "Ctrl+.")]
        [InlineData(MenuCommand.SelectNextNode, UiChrome.Kde, "Tab")]
        [InlineData(MenuCommand.SelectPreviousNode, UiChrome.Gnome, "Shift+Tab")]
        [InlineData(MenuCommand.Cut, UiChrome.Kde)]
        public void Row(MenuCommand command, UiChrome chrome, params string[] expected) =>
            Assert.Equal(expected, Accelerators.For(command, chrome).Select(g => ShortcutText.Format(g, chrome)));

        [Theory]
        [InlineData(UiChrome.Kde)]
        [InlineData(UiChrome.Gnome)]
        public void LinuxRules(UiChrome chrome) {
            List<KeyGesture> all = [.. Enum.GetValues<MenuCommand>().SelectMany(c => Accelerators.For(c, chrome))];
            Assert.DoesNotContain(all, g => g.KeyModifiers.HasFlag(KeyModifiers.Control) && g.KeyModifiers.HasFlag(KeyModifiers.Alt));
            Assert.DoesNotContain(all, g => g.KeyModifiers.HasFlag(KeyModifiers.Meta));
            Assert.DoesNotContain(all, g => g.KeyModifiers == KeyModifiers.Alt && (g.Key is Key.Tab or Key.F4));
            Assert.DoesNotContain(all, g => g.KeyModifiers == KeyModifiers.Alt && g.Key is >= Key.A and <= Key.Z);
            Assert.Equal(all.Count, all.Distinct().Count());
            IReadOnlyList<KeyBinding> bindings = Accelerators.Bindings(chrome, StubCommands.Resolve);
            Assert.NotEmpty(bindings);
            Assert.All(bindings, b => Assert.Same(StubCommands.For(Assert.IsType<MenuCommand>(b.CommandParameter)), b.Command));
            Assert.DoesNotContain(bindings, b => b.Gesture.Key == Key.Tab);
            Assert.DoesNotContain(bindings, b => b.CommandParameter is MenuCommand.Undo or MenuCommand.Redo or MenuCommand.Cut or MenuCommand.Copy
                or MenuCommand.Paste or MenuCommand.Delete or MenuCommand.SelectNextNode or MenuCommand.SelectPreviousNode);
        }

        [Fact]
        public void BothSyncChordsOnKdeReachTheSameCommand() {
            IReadOnlyList<KeyBinding> bindings = Accelerators.Bindings(UiChrome.Kde, StubCommands.Resolve);
            Assert.Equal(2, bindings.Count(b => b.CommandParameter is MenuCommand.SyncResearch));
        }

        [Fact]
        public void CommandsWithNoCommandGetNoBinding() =>
            Assert.DoesNotContain(Accelerators.Bindings(UiChrome.Kde, c => c == MenuCommand.Save ? null : StubCommands.For(c)),
                b => b.CommandParameter is MenuCommand.Save);

        [Fact]
        public void MacHasNoWindowBindings() => Assert.Empty(Accelerators.Bindings(UiChrome.Mac, StubCommands.Resolve));
    }
}
