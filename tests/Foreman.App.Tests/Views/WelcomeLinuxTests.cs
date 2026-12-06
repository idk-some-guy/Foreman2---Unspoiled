using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Foreman.App.Menus;
using Foreman.App.Platform.Linux;
using Foreman.App.Services;
using Foreman.App.Tests.support;
using Foreman.App.Views;
using Foreman.App.Views.Sheets;
using Foreman.DataCaching;
using Foreman.Kit.Composites;
using Foreman.Kit.Controls;
using Foreman.Kit.Platform;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Xunit;

namespace Foreman.App.Tests.Views {
    public sealed class WelcomeLinuxTests {
        private static readonly Preset Vanilla = new("Factorio 2.0 Vanilla", false, false);

        private sealed class RecordingLauncher : ILauncher {
            public List<Uri> Launched { get; } = [];
            public Task<bool> LaunchUriAsync(Uri uri) { Launched.Add(uri); return Task.FromResult(true); }
            public Task<bool> LaunchFileAsync(IStorageItem storageItem) => Task.FromResult(false);
        }

        private sealed class Env : IDisposable {
            public LibraryFixture Library { get; } = new();
            public List<string> Calls { get; } = [];
            public WelcomeWindow Window { get; private set; } = null!;

            public WelcomeWindow Open() {
                var host = new WelcomeHost {
                    Library = Library.Service,
                    Settings = new AppSettings { CurrentPresetName = Vanilla.Name },
                    InstalledPresets = () => [Vanilla],
                    NewGraph = () => { Calls.Add("new"); return Task.FromResult(true); },
                    OpenFile = () => { Calls.Add("open"); return Task.FromResult(false); },
                    OpenGraph = (row, _) => { Calls.Add("open:" + row.Name); return Task.FromResult(true); },
                };
                Window = new WelcomeWindow(host);
                Window.Show();
                Dispatcher.UIThread.RunJobs();
                AnimationClock.Settle();
                return Window;
            }

            public void Dispose() {
                Window?.Close();
                WelcomeWindow.ForgetSize();
                Library.Dispose();
            }
        }

        private static HeaderBar? Bar(Window window) => window.GetVisualDescendants().OfType<HeaderBar>().SingleOrDefault();

        private static string[] Headers(NativeMenu menu) =>
            [.. menu.Items.OfType<NativeMenuItem>().Select(i => i.Header!.Replace("_", ""))];

        private static MenuCommand[] Ids(NativeMenu menu) => [.. menu.Items.OfType<CommandMenuItem>().Select(i => i.Id)];

        private static CommandMenuItem Item(NativeMenu menu, MenuCommand id) => menu.Items.OfType<CommandMenuItem>().Single(i => i.Id == id);

        private static IEnumerable<string> Strings(Visual root) => root.GetVisualDescendants().OfType<TextBlock>().Select(t => t.Text ?? "");

        [AvaloniaFact]
        public void KdeHasAMainMenuItemAtTheEndOfTheRecentGraphsHeaderRow() {
            using var scope = ChromeScope.Open(UiChrome.Kde);
            using var env = new Env();
            env.Library.Store.Create("Green", Vanilla.Name, "{}", 3, null, env.Library.Clock.GetUtcNow().UtcDateTime);
            WelcomeWindow window = env.Open();

            Assert.Equal("Foreman 2", window.Title);
            Assert.Null(Bar(window));
            Assert.False(window.ExtendClientAreaToDecorationsHint);
            Assert.Equal(WindowDecorations.Full, window.WindowDecorations);
            Grid row = window.GetVisualDescendants().OfType<Grid>().Single(g => g.Name == "HeaderRow");
            ToolbarItem item = Assert.IsType<ToolbarItem>(window.MainMenuItem);
            Assert.Same(row, item.GetVisualParent());
            Assert.Equal(row.ColumnDefinitions.Count - 1, Grid.GetColumn(item));
            Assert.True(item.Bounds.Right > window.FilterField.Bounds.Right);
            Assert.Equal("Main Menu (F10)", item.Tooltip);
            Assert.Equal("Main Menu", Avalonia.Automation.AutomationProperties.GetName(item));
        }

        [AvaloniaFact]
        public void KdeMainMenuHoldsSettingsHelpReportBugAboutAndQuit() {
            using var scope = ChromeScope.Open(UiChrome.Kde);
            using var env = new Env();
            WelcomeWindow window = env.Open();

            Assert.Equal(["Configure Foreman 2…", "Foreman 2 Handbook", "Report Bug…", "About Foreman 2", "Quit"], Headers(window.MainMenu!));
            Assert.Equal([MenuCommand.Settings, MenuCommand.Help, MenuCommand.ReportBug, MenuCommand.About, MenuCommand.Quit], Ids(window.MainMenu!));
            Assert.Null(NativeMenu.GetMenu(window));
        }

        [AvaloniaFact]
        public void KdeCaptionsReadControlLetters() {
            using var scope = ChromeScope.Open(UiChrome.Kde);
            using var env = new Env();
            WelcomeWindow window = env.Open();

            Assert.Contains("Ctrl+N", Strings(window.NewGraphButton));
            Assert.Contains("Ctrl+O", Strings(window.OpenButton));
        }

        [AvaloniaFact]
        public void KdeSizesTheClientTo660By392() {
            using var scope = ChromeScope.Open(UiChrome.Kde);
            using var env = new Env();
            WelcomeWindow window = env.Open();

            Assert.Equal(new Size(660, 392), window.ClientSize);
            Assert.Equal(660, window.MinWidth);
            Assert.Equal(392, window.MinHeight);
        }

        [AvaloniaFact]
        public void GnomeHeaderBarCarriesTheTitleTheMainMenuAndTheWindowButtons() {
            using var scope = ChromeScope.Open(UiChrome.Gnome);
            using var env = new Env();
            WelcomeWindow window = env.Open();

            Assert.Equal("Foreman 2", window.Title);
            Assert.True(window.ExtendClientAreaToDecorationsHint);
            Assert.Equal(WindowDecorations.BorderOnly, window.WindowDecorations);
            HeaderBar bar = Assert.IsType<HeaderBar>(Bar(window));
            Assert.Equal(HeaderBarKind.Secondary, bar.Kind);
            Assert.Equal("Foreman 2", bar.Title);
            Assert.Equal(46, bar.Bounds.Height);
            Assert.Same(window.MainMenuItem, bar.EndContent);
            Assert.Equal([Foreman.Kit.Platform.Linux.WindowButtonKind.Close], bar.Layout.Trailing);
            Assert.True(bar.ShowWindowButtons);
            Assert.Equal(["Preferences", "Keyboard Shortcuts", "Help", "About Foreman 2"], Headers(window.MainMenu!));
            Assert.Equal([MenuCommand.Settings, MenuCommand.KeyboardShortcuts, MenuCommand.Help, MenuCommand.About], Ids(window.MainMenu!));
        }

        [AvaloniaFact]
        public void GnomeAddsTheHeaderBarOnTopOfTheMacContentSize() {
            using var scope = ChromeScope.Open(UiChrome.Gnome);
            using var env = new Env();
            WelcomeWindow window = env.Open();

            Assert.Equal(new Size(660, 438), window.ClientSize);
            Assert.Equal(438, window.MinHeight);
            Assert.True(window.LeftPane.TranslatePoint(default, window)!.Value.Y >= 46);
        }

        [AvaloniaFact]
        public void TheMacKeepsItsSizeTitleAndMenu() {
            using var scope = ChromeScope.Open(UiChrome.Mac, hostIsMac: true);
            using var env = new Env();
            WelcomeWindow window = env.Open();

            Assert.Equal(new Size(660, 420), window.ClientSize);
            Assert.Equal(420, window.MinHeight);
            Assert.Null(window.MainMenuItem);
            Assert.Null(Bar(window));
            Assert.NotNull(NativeMenu.GetMenu(window));
            Assert.Contains("⌘N", Strings(window.NewGraphButton));
        }

        [AvaloniaFact]
        public void TheMainMenuItemOpensThePopupAndF10OpensItToo() {
            foreach (UiChrome chrome in new[] { UiChrome.Kde, UiChrome.Gnome }) {
                using var scope = ChromeScope.Open(chrome);
                using var env = new Env();
                WelcomeWindow window = env.Open();

                window.MainMenuItem!.RaiseEvent(new RoutedEventArgs(ToolbarItem.ClickEvent));
                Dispatcher.UIThread.RunJobs();
                Assert.NotNull(window.OpenMenuPopup);
                Assert.True(window.OpenMenuPopup!.Menu.IsOpen);
                window.OpenMenuPopup.Menu.Close();
                Dispatcher.UIThread.RunJobs();

                WindowKeys.Press(window, Key.F10);
                Assert.True(window.OpenMenuPopup!.Menu.IsOpen);
            }
        }

        [AvaloniaFact]
        public void HelpReportBugAndKeyboardShortcutsLaunchTheirPages() {
            using var scope = ChromeScope.Open(UiChrome.Gnome);
            using var env = new Env();
            WelcomeWindow window = env.Open();
            var launcher = new RecordingLauncher();
            window.LauncherOverride = launcher;

            Item(window.MainMenu!, MenuCommand.Help).Command!.Execute(null);
            Item(window.MainMenu!, MenuCommand.KeyboardShortcuts).Command!.Execute(null);
            Dispatcher.UIThread.RunJobs();

            Assert.Equal(
                ["https://github.com/idk-some-guy/Foreman2---Unspoiled#readme", "https://github.com/idk-some-guy/Foreman2---Unspoiled/blob/main/docs/keyboard-shortcuts.md"],
                launcher.Launched.Select(u => u.AbsoluteUri));
        }

        [AvaloniaFact]
        public void KdeReportBugOpensTheIssueFormWithTheLinuxDescription() {
            using var scope = ChromeScope.Open(UiChrome.Kde);
            using var sources = LinuxIssueInfo.UseSources(k => k == "XDG_SESSION_TYPE" ? "wayland" : null, () => "PRETTY_NAME=\"Test Linux\"\n");
            using var env = new Env();
            WelcomeWindow window = env.Open();
            var launcher = new RecordingLauncher();
            window.LauncherOverride = launcher;

            Item(window.MainMenu!, MenuCommand.ReportBug).Command!.Execute(null);
            Dispatcher.UIThread.RunJobs();

            Uri issue = Assert.Single(launcher.Launched);
            Assert.Equal("/idk-some-guy/Foreman2---Unspoiled/issues/new", issue.AbsolutePath);
            string body = Uri.UnescapeDataString(issue.Query["?body=".Length..]);
            Assert.StartsWith("Foreman 2 ", body);
            Assert.Contains(" · Linux Test Linux · unknown · wayland · ", body);
            Assert.EndsWith(" · chrome kde\n\n", body);
        }

        [AvaloniaFact]
        public void ControlDigitsAndLettersMatchTheCaptions() {
            using var scope = ChromeScope.Open(UiChrome.Kde);
            using var env = new Env();
            WelcomeWindow window = env.Open();

            WindowKeys.Press(window, Key.O, KeyModifiers.Control);
            Assert.Equal(["open"], env.Calls);

            window.KeyPress(Key.N, (RawInputModifiers)KeyModifiers.Control, PhysicalKey.None, null);
            Dispatcher.UIThread.RunJobs();

            Assert.Equal(["open", "new"], env.Calls);
        }

        [AvaloniaFact]
        public void ControlDownOpensTheSelectedRowAndDeleteAsksToDeleteIt() {
            using var scope = ChromeScope.Open(UiChrome.Kde);
            using var env = new Env();
            env.Library.Store.Create("Green", Vanilla.Name, "{}", 3, null, env.Library.Clock.GetUtcNow().UtcDateTime);
            WelcomeWindow window = env.Open();
            window.RecentList.SelectedIndex = 0;
            Dispatcher.UIThread.RunJobs();

            CanvasKeys.KeyDownOn(window.RecentList, Key.Down, KeyModifiers.Control);
            Dispatcher.UIThread.RunJobs();
            Assert.Equal(["open:Green"], env.Calls);

            CanvasKeys.KeyDownOn(window.RecentList, Key.Delete);
            Dispatcher.UIThread.RunJobs();
            AlertSheet alert = SheetHost.For(window).GetVisualDescendants().OfType<AlertSheet>().Single();
            Assert.Equal("Delete “Green”?", alert.Title);
        }

        [AvaloniaFact]
        public void RowMenuDeleteGraphShowsTheDeleteCaptionOnLinuxOnly() {
            foreach ((UiChrome chrome, bool host, string? caption) in new[] { (UiChrome.Kde, false, "Delete"), (UiChrome.Gnome, false, "Delete"), (UiChrome.Mac, true, (string?)null) }) {
                using var scope = ChromeScope.Open(chrome, host);
                using var env = new Env();
                env.Library.Store.Create("Green", Vanilla.Name, "{}", 3, null, env.Library.Clock.GetUtcNow().UtcDateTime);
                WelcomeWindow window = env.Open();

                IReadOnlyList<MenuRow> rows = window.BuildRowMenu(window.ViewModel.Rows.Single());

                Assert.Equal(caption, rows.Single(r => r.Text == "Delete Graph…").Shortcut);
                Assert.All(rows.Where(r => r.Text != "Delete Graph…"), r => Assert.Null(r.Shortcut));
            }
        }

        [AvaloniaFact]
        public void TheShownMainMenuChordsReachTheirCommands() {
            foreach (UiChrome chrome in new[] { UiChrome.Kde, UiChrome.Gnome }) {
                using var scope = ChromeScope.Open(chrome);
                using var env = new Env();
                WelcomeWindow window = env.Open();
                var launcher = new RecordingLauncher();
                int settings = 0, quits = 0;
                window.LauncherOverride = launcher;
                window.SettingsStub = () => { settings++; return Task.CompletedTask; };
                window.QuitStub = () => quits++;

                void Press(MenuCommand command) {
                    KeyGesture gesture = Accelerators.For(command, chrome)[0];
                    WindowKeys.Press(window, gesture.Key, gesture.KeyModifiers);
                }

                Press(MenuCommand.Help);
                Press(MenuCommand.Settings);
                Assert.Single(launcher.Launched);
                Assert.Equal(1, settings);
                if (chrome == UiChrome.Kde) {
                    Press(MenuCommand.Quit);
                    Assert.Equal(1, quits);
                } else {
                    Press(MenuCommand.KeyboardShortcuts);
                    Assert.Equal(2, launcher.Launched.Count);
                    Assert.EndsWith("keyboard-shortcuts.md", launcher.Launched[1].AbsoluteUri);
                }
            }
        }

        [AvaloniaFact]
        public void TheMacWindowRegistersNoLinuxChords() {
            using var scope = ChromeScope.Open(UiChrome.Mac, hostIsMac: true);
            using var env = new Env();
            WelcomeWindow window = env.Open();

            Assert.Empty(window.KeyBindings);
        }
    }
}
