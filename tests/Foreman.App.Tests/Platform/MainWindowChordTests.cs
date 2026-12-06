using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Foreman.App.Menus;
using Foreman.App.Tests.support;
using Foreman.Kit.Composites;
using Foreman.Kit.Platform;
using System;
using System.Linq;
using System.Windows.Input;
using Xunit;

namespace Foreman.App.Tests.Platform {
    public sealed class MainWindowChordTests : IDisposable {
        private readonly ShellFixture shell;
        private readonly IDisposable chrome;

        public MainWindowChordTests() : this(UiChrome.Kde) { }

        private MainWindowChordTests(UiChrome which) {
            chrome = Chrome.UseOverride(which, false);
            shell = ShellFixture.Open();
        }

        public void Dispose() {
            shell.Dispose();
            chrome.Dispose();
            MacPins.CloseAll();
        }

        private MainWindow Window => shell.Window;

        private sealed class Counter : ICommand {
            public int Executed { get; private set; }
            public event EventHandler? CanExecuteChanged { add { } remove { } }
            public bool CanExecute(object? parameter) => true;
            public void Execute(object? parameter) => Executed++;
        }

        private Counter Intercept(MenuCommand command, KeyGesture gesture) {
            KeyBinding binding = Window.KeyBindings.Single(b => b.CommandParameter is MenuCommand c && c == command && b.Gesture.Equals(gesture));
            var counter = new Counter();
            binding.Command = counter;
            return counter;
        }

        [AvaloniaFact]
        public void CtrlSAndBothSyncChordsReachTheirBindings() {
            Counter save = Intercept(MenuCommand.Save, new KeyGesture(Key.S, KeyModifiers.Control));
            Counter ctrlR = Intercept(MenuCommand.SyncResearch, new KeyGesture(Key.R, KeyModifiers.Control));
            Counter f5 = Intercept(MenuCommand.SyncResearch, new KeyGesture(Key.F5));

            WindowKeys.Press(Window, Key.S, KeyModifiers.Control);
            WindowKeys.Press(Window, Key.R, KeyModifiers.Control);
            WindowKeys.Press(Window, Key.F5);

            Assert.Equal((1, 1, 1), (save.Executed, ctrlR.Executed, f5.Executed));
        }

        [AvaloniaFact]
        public void CtrlShiftLTogglesTheGridlines() {
            bool before = Window.GraphCanvas.Grid.ShowGrid;
            WindowKeys.Press(Window, Key.L, KeyModifiers.Control | KeyModifiers.Shift);
            Assert.NotEqual(before, Window.GraphCanvas.Grid.ShowGrid);
            Assert.Equal(Window.GraphCanvas.Grid.ShowGrid, ((CommandMenuItem)Flat().Single(i => i.Id == MenuCommand.ShowGridlines)).IsChecked);
        }

        [AvaloniaFact]
        public void F9TogglesTheInspector() {
            bool before = Window.ViewModel.Inspector.ShowOverride;
            WindowKeys.Press(Window, Key.F9);
            Assert.NotEqual(before, Window.ViewModel.Inspector.ShowOverride);
        }

        [AvaloniaFact]
        public void CtrlMHidesAndRestoresTheMenuBar() {
            MenuBarRow row = Window.FindControl<MenuBarRow>("MenuBar")!;
            Assert.True(row.IsVisible);
            WindowKeys.Press(Window, Key.M, KeyModifiers.Control);
            Assert.False(row.IsVisible);
            WindowKeys.Press(Window, Key.M, KeyModifiers.Control);
            Assert.True(row.IsVisible);
        }

        [AvaloniaFact]
        public void CtrlAInsideTheFindFieldSelectsTheFieldText() {
            var pair = new Foreman.Models.ItemQualityPair(Window.DataCache!.Items["iron-plate"], Window.DataCache.DefaultQuality!);
            Window.GraphCanvas.Viewer.Session.Editor.CreateSupplierNode(pair, new System.Drawing.Point(0, 0));
            Window.GraphCanvas.Viewer.ClearSelection();
            Window.Toolbar.SearchField.Text = "zzzz";
            Window.Toolbar.SearchField.Focus();
            Dispatcher.UIThread.RunJobs();

            WindowKeys.Press(Window, Key.A, KeyModifiers.Control);

            Assert.Equal(4, Math.Abs(Window.Toolbar.SearchField.SelectionEnd - Window.Toolbar.SearchField.SelectionStart));
            Assert.Empty(Window.GraphCanvas.Viewer.SelectedNodes);
        }

        [AvaloniaFact]
        public void F10OpensTheFileMenu() {
            MenuBarRow row = Window.FindControl<MenuBarRow>("MenuBar")!;
            WindowKeys.Press(Window, Key.F10);
            MenuItem file = row.GetVisualDescendants().OfType<Menu>().Single().Items.OfType<MenuItem>().First();
            Assert.True(file.IsSubMenuOpen);
        }

        [AvaloniaFact]
        public void KdeWindowHasABarAndNoMainMenuEventSource() {
            Assert.NotNull(Window.Menus.MenuBar);
            Assert.NotNull(Window.Menus.MainMenu);
            Assert.Null(Window.Menus.GraphMenu);
            Assert.Null(Window.Menus.LoadMenu);
        }

        [AvaloniaFact]
        public void TheToolbarMainMenuMirrorsTheMenuBarChecks() {
            CommandMenuItem bar = Flat().Single(i => i.Id == MenuCommand.ShowInspector);
            CommandMenuItem main = Flat(Window.Menus.MainMenu!).Single(i => i.Id == MenuCommand.ShowInspector);
            WindowKeys.Press(Window, Key.F9);
            Assert.Equal(bar.IsChecked, main.IsChecked);
            Assert.Equal(Window.ViewModel.Inspector.ShowOverride, main.IsChecked);
        }

        [AvaloniaFact]
        public void NoDocumentDisablesTheDocumentItems() {
            Window.IsDocumentOpen = false;
            Assert.False(Flat().Single(i => i.Id == MenuCommand.Save).IsEnabled);
            Assert.False(Flat(Window.Menus.MainMenu!).Single(i => i.Id == MenuCommand.Save).IsEnabled);
            Window.IsDocumentOpen = true;
            Assert.True(Flat().Single(i => i.Id == MenuCommand.Save).IsEnabled);
        }

        private System.Collections.Generic.IEnumerable<CommandMenuItem> Flat() => Flat(Window.Menus.MenuBar!);

        private static System.Collections.Generic.IEnumerable<CommandMenuItem> Flat(NativeMenu menu) => MenuText.All(menu).OfType<CommandMenuItem>();
    }

    public sealed class MainWindowGnomeChordTests : IDisposable {
        private readonly IDisposable chrome = Chrome.UseOverride(UiChrome.Gnome, false);
        private readonly ShellFixture shell;

        public MainWindowGnomeChordTests() => shell = ShellFixture.Open();

        public void Dispose() {
            shell.Dispose();
            chrome.Dispose();
            MacPins.CloseAll();
        }

        [AvaloniaFact]
        public void F10RequestsTheMainMenu() {
            int requested = 0;
            shell.Window.MainMenuRequested += (_, _) => requested++;
            WindowKeys.Press(shell.Window, Key.F10);
            Assert.Equal(1, requested);
        }

        [AvaloniaFact]
        public void GnomeHasNoMenuBarAndExposesTheThreeMenus() {
            MenuSet set = shell.Window.Menus;
            Assert.Null(set.MenuBar);
            Assert.NotNull(set.MainMenu);
            Assert.NotNull(set.GraphMenu);
            Assert.NotNull(set.LoadMenu);
            Assert.Null(NativeMenu.GetMenu(shell.Window));
        }

        [AvaloniaFact]
        public void ShiftCtrlLTogglesTheGridlinesWithoutAMenuItemForIt() {
            bool before = shell.Window.GraphCanvas.Grid.ShowGrid;
            WindowKeys.Press(shell.Window, Key.L, KeyModifiers.Control | KeyModifiers.Shift);
            Assert.NotEqual(before, shell.Window.GraphCanvas.Grid.ShowGrid);
        }
    }

    public sealed class MainWindowMacChordTests : IDisposable {
        public void Dispose() => MacPins.CloseAll();

        [AvaloniaFact]
        public void MacWindowCarriesNoKeyBindingsAndOneNativeMenu() {
            using var mac = PlatformModifiers.UseIsMacOs(true);
            MainWindow window = MacPins.OpenMainWindow();
            Assert.Empty(window.KeyBindings);
            Assert.NotNull(NativeMenu.GetMenu(window));
            Assert.Null(window.Menus.MainMenu);
        }
    }
}
