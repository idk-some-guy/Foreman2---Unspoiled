using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Foreman.App.Services;
using Foreman.App.Tests.Inspector;
using Foreman.App.Tests.support;
using Foreman.App.Views;
using Foreman.DataCaching;
using Foreman.Kit.Composites;
using Foreman.Kit.Controls;
using Foreman.Kit.Platform;
using Foreman.Models;
using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using Xunit;

namespace Foreman.App.Tests.Views.Settings {
    public sealed class SettingsWindowLinuxTests : IDisposable {
        private static readonly string[] Panes = ["Presets", "Enabled Objects", "General", "Advanced", "Annotations", "Appearance"];
        private readonly string tempDir = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());

        public void Dispose() {
            if (Directory.Exists(tempDir))
                Directory.Delete(tempDir, true);
        }

        private static SettingsWindow Shown(AppSettings? settings = null) {
            var window = new SettingsWindow { Settings = settings };
            window.Show();
            Dispatcher.UIThread.RunJobs();
            return window;
        }

        private static Color ResourceColor(Control host, string key) =>
            host.TryFindResource(key, host.ActualThemeVariant, out object? value) ? (Color)value! : throw new InvalidOperationException(key);

        [AvaloniaFact]
        public void KdeTitlesTheWindowConfigureAndSizesItFromTheLinuxBounds() {
            using var scope = ChromeScope.Open(UiChrome.Kde);
            SettingsWindow window = Shown();

            Assert.Equal("Configure — Foreman 2", window.Title);
            Assert.True(window.CanResize);
            Assert.Equal((688d, 480d, 1068d, 760d), (window.MinWidth, window.MinHeight, window.MaxWidth, window.MaxHeight));
            Assert.Equal((688d, 480d), (window.Width, window.Height));
            Assert.Null(window.FrameBarControl);
        }

        [AvaloniaFact]
        public void KdeBuildsTheSidebarInPlaceOfTheToolbarTabStrip() {
            using var scope = ChromeScope.Open(UiChrome.Kde);
            SettingsWindow window = Shown();

            Assert.False(window.PaneStripControl.IsEffectivelyVisible);
            Border sidebar = window.PaneSidebarControl;
            Assert.True(sidebar.IsEffectivelyVisible);
            Assert.Equal(168, sidebar.Bounds.Width, 0.5);
            Assert.Equal(new Thickness(0, 0, 1, 0), sidebar.BorderThickness);
            Assert.Equal(ResourceColor(window, "Foreman.Color.SidebarBackground"), ((ISolidColorBrush)sidebar.Background!).Color);
            Assert.Equal(Panes, window.SidebarRows.Select(r => r.Label));
            Assert.All(window.SidebarRows, r => Assert.Equal(28, r.Bounds.Height, 0.5));
            Assert.All(window.SidebarRows, r => Assert.NotNull(r.Glyph));
        }

        [AvaloniaFact]
        public void SidebarRowsCaptionTheirChordAndTooltipIt() {
            using var scope = ChromeScope.Open(UiChrome.Kde);
            SettingsWindow window = Shown();

            Assert.Equal(["Alt+1", "Alt+2", "Alt+3", "Alt+4", "Alt+5", "Alt+6"], window.SidebarCaptions.Select(c => c.Text));
            Assert.All(window.SidebarCaptions, c => Assert.Equal(ResourceColor(window, "Foreman.Color.TextTertiary"), ((ISolidColorBrush)c.Foreground!).Color));
            Assert.Equal(Panes.Select((p, i) => $"{p} (Alt+{i + 1})"), window.SidebarRows.Select(r => ToolTip.GetTip(r)));
        }

        [AvaloniaFact]
        public void TheSidebarIsOneTabStopAndUpAndDownMoveTheSelection() {
            using var scope = ChromeScope.Open(UiChrome.Kde);
            SettingsWindow window = Shown();
            var rows = window.SidebarRows;

            Assert.Equal([true, false, false, false, false, false], rows.Select(r => KeyboardNavigation.GetIsTabStop(r)));
            rows[0].Focus(NavigationMethod.Tab);
            WindowKeys.Press(window, Key.Down);

            Assert.Equal(1, window.ActiveTabIndex);
            Assert.Same(rows[1], window.FocusManager!.GetFocusedElement());
            Assert.Equal([false, true, false, false, false, false], rows.Select(r => KeyboardNavigation.GetIsTabStop(r)));
            Assert.Equal([false, true, false, false, false, false], rows.Select(r => r.IsSelected));
            WindowKeys.Press(window, Key.Up);
            Assert.Equal(0, window.ActiveTabIndex);
            WindowKeys.Press(window, Key.Up);
            Assert.Equal(0, window.ActiveTabIndex);
        }

        [AvaloniaFact]
        public void TabLeavesTheSidebarForThePaneInsteadOfTheNextRow() {
            using var scope = ChromeScope.Open(UiChrome.Kde);
            SettingsWindow window = Shown();
            window.SidebarRows[0].Focus(NavigationMethod.Tab);

            WindowKeys.Press(window, Key.Tab);

            var focused = Assert.IsAssignableFrom<Visual>(window.FocusManager!.GetFocusedElement());
            Assert.DoesNotContain(focused, window.SidebarRows);
            Assert.True(window.TabBodyControl.IsVisualAncestorOf(focused));
            Assert.Equal(0, window.ActiveTabIndex);
        }

        [AvaloniaFact]
        public void AltDigitStillSwitchesPanesWhileATextBoxHoldsFocus() {
            using var scope = ChromeScope.Open(UiChrome.Kde);
            SettingsWindow window = Shown();
            window.SimulateTabClick(1);
            Dispatcher.UIThread.RunJobs();
            TextBox box = window.EnabledObjectsTabControl.GetVisualDescendants().OfType<TextBox>().First();
            box.Focus();
            Assert.Same(box, window.FocusManager!.GetFocusedElement());

            WindowKeys.Press(window, Key.D3, KeyModifiers.Alt);

            Assert.Equal(2, window.ActiveTabIndex);
            Assert.Same(window.GeneralTabControl, window.TabBodyControl.Content);
        }

        [AvaloniaTheory]
        [InlineData(1.0)]
        [InlineData(1.5)]
        public void EveryRowKeepsItsLabelClearOfTheChordCaption(double scale) {
            using var scope = ChromeScope.Open(UiChrome.Kde);
            SettingsWindow window = Shown();
            try {
                WindowScaler.SetScale(scale);
                Dispatcher.UIThread.RunJobs();
                Dispatcher.UIThread.RunJobs();

                for (int i = 0; i < Panes.Length; i++) {
                    SidebarRow row = window.SidebarRows[i];
                    TextBlock caption = window.SidebarCaptions[i];
                    TextBlock label = row.GetVisualDescendants().OfType<TextBlock>().Single(t => t.Name == "PART_Label");
                    Rect labelBounds = new(label.TranslatePoint(default, window)!.Value, label.Bounds.Size);
                    Rect captionBounds = new(caption.TranslatePoint(default, window)!.Value, caption.Bounds.Size);
                    Rect rowBounds = new(row.TranslatePoint(default, window)!.Value, row.Bounds.Size);
                    Assert.True(labelBounds.Right <= captionBounds.Left, $"{Panes[i]}: label ends {labelBounds.Right}, caption starts {captionBounds.Left}");
                    Assert.True(captionBounds.Right <= rowBounds.Right, $"{Panes[i]}: caption ends {captionBounds.Right}, row ends {rowBounds.Right}");
                }
            } finally {
                WindowScaler.SetScale(1.0);
            }
        }

        [AvaloniaFact]
        public void ReapplyingARowTemplateDoesNotStackCaptionHandlers() {
            using var scope = ChromeScope.Open(UiChrome.Kde);
            SettingsWindow window = Shown();
            SidebarRow row = window.SidebarRows[0];
            TextBlock caption = window.SidebarCaptions[0];
            FieldInfo field = typeof(AvaloniaObject).GetFields(BindingFlags.Instance | BindingFlags.NonPublic)
                .Single(f => f.FieldType == typeof(EventHandler<AvaloniaPropertyChangedEventArgs>));
            int Handlers() => ((Delegate?)field.GetValue(caption))?.GetInvocationList().Length ?? 0;
            int before = Handlers();

            for (int i = 0; i < 3; i++) {
                ControlTheme? theme = row.Theme;
                row.Theme = null;
                Dispatcher.UIThread.RunJobs();
                row.Theme = theme;
                Dispatcher.UIThread.RunJobs();
            }

            Assert.Equal(before, Handlers());
        }

        [AvaloniaFact]
        public void FocusingARowSelectsItsPane() {
            using var scope = ChromeScope.Open(UiChrome.Kde);
            SettingsWindow window = Shown();

            window.SidebarRows[4].Focus(NavigationMethod.Pointer);

            Assert.Equal(4, window.ActiveTabIndex);
            Assert.Same(window.AnnotationsTabControl, window.TabBodyControl.Content);
        }

        [AvaloniaTheory]
        [InlineData(UiChrome.Kde)]
        [InlineData(UiChrome.Gnome)]
        public void AltDigitsSelectThePanes(UiChrome chrome) {
            using var scope = ChromeScope.Open(chrome);
            SettingsWindow window = Shown();

            WindowKeys.Press(window, Key.D3, KeyModifiers.Alt);
            Assert.Same(window.GeneralTabControl, window.TabBodyControl.Content);
            WindowKeys.Press(window, Key.D6, KeyModifiers.Alt);
            Assert.Same(window.AppearanceTabControl, window.TabBodyControl.Content);
            WindowKeys.Press(window, Key.D1, KeyModifiers.Alt);
            Assert.Same(window.PresetsTabControl, window.TabBodyControl.Content);
            WindowKeys.Press(window, Key.D2, KeyModifiers.Control);
            Assert.Equal(0, window.ActiveTabIndex);
            Assert.True(window.SidebarRows[0].IsSelected);
        }

        [AvaloniaFact]
        public void GnomePutsTheSidebarInASplitHeaderBarThatTitlesThePane() {
            using var scope = ChromeScope.Open(UiChrome.Gnome);
            SettingsWindow window = Shown();

            HeaderBar bar = Assert.IsType<HeaderBar>(window.FrameBarControl);
            Assert.Equal(HeaderBarKind.Secondary, bar.Kind);
            Assert.Equal(168, bar.SidebarWidth);
            Assert.Equal("Preferences", bar.SidebarTitle);
            Assert.Equal("Presets", bar.Title);
            Assert.True(bar.ShowWindowButtons);
            Assert.Equal(window.PaneSidebarControl.Bounds.Width, bar.SidebarWidth, 0.5);
            WindowKeys.Press(window, Key.D3, KeyModifiers.Alt);
            Assert.Equal("General", bar.Title);
            window.SidebarRows[4].Focus(NavigationMethod.Tab);
            Assert.Equal("Annotations", bar.Title);
            Assert.Equal("Preferences — Foreman 2", window.Title);
        }

        [AvaloniaFact]
        public void GnomeSidebarWidthFollowsTheScale() {
            using var scope = ChromeScope.Open(UiChrome.Gnome);
            SettingsWindow window = Shown();
            try {
                WindowScaler.SetScale(1.5);
                Dispatcher.UIThread.RunJobs();

                Assert.Equal(252, window.FrameBarControl!.SidebarWidth, 0.5);
                Assert.Equal(252, window.PaneSidebarControl.Bounds.Width, 0.5);
                Assert.Equal((1032d, 789d), (window.MinWidth, window.MinHeight));
            } finally {
                WindowScaler.SetScale(1.0);
            }
        }

        [AvaloniaFact]
        public void GnomeMinimumHeightKeepsTheHeaderBarOutsideTheContent() {
            using var scope = ChromeScope.Open(UiChrome.Gnome);
            SettingsWindow window = Shown();

            Assert.Equal((688d, 480d + 46, 1068d, 760d + 46), (window.MinWidth, window.MinHeight, window.MaxWidth, window.MaxHeight));
            Assert.Equal((688d, 480d + 46), (window.ClientSize.Width, window.ClientSize.Height));
        }

        [AvaloniaFact]
        public void OneResizePersistsForEveryPaneAndTheNextOpenRestoresIt() {
            using var scope = ChromeScope.Open(UiChrome.Kde);
            var service = new SettingsService(tempDir, isMacOsOverride: false);
            AppSettings settings = service.Load();
            SettingsWindow window = Shown(settings);
            window.Session = new SettingsSession(settings, service, (App)Application.Current!, () => Task.CompletedTask, _ => Task.CompletedTask, _ => { });
            window.Width = 800;
            window.Height = 600;
            Dispatcher.UIThread.RunJobs();
            window.SimulateTabClick(3);
            Dispatcher.UIThread.RunJobs();
            Assert.Equal((800d, 600d), (window.ClientSize.Width, window.ClientSize.Height));

            window.Close();
            AppSettings saved = new SettingsService(tempDir, isMacOsOverride: false).Load();
            for (DateTime deadline = DateTime.UtcNow.AddSeconds(5); DateTime.UtcNow < deadline && (saved.LinuxSettingsWidth, saved.LinuxSettingsHeight) != (800d, 600d);) {
                Dispatcher.UIThread.RunJobs();
                saved = new SettingsService(tempDir, isMacOsOverride: false).Load();
            }
            Assert.Equal((800d, 600d), (saved.LinuxSettingsWidth, saved.LinuxSettingsHeight));
            SettingsWindow reopened = Shown(saved);
            Assert.Equal((800d, 600d), (reopened.Width, reopened.Height));
            reopened.SimulateTabClick(5);
            Dispatcher.UIThread.RunJobs();
            Assert.Equal((800d, 600d), (reopened.ClientSize.Width, reopened.ClientSize.Height));
        }

        [AvaloniaFact]
        public void ARememberedSizeBeyondTheBoundsIsClamped() {
            using var scope = ChromeScope.Open(UiChrome.Kde);
            SettingsWindow window = Shown(new AppSettings { LinuxSettingsWidth = 4000, LinuxSettingsHeight = 100 });

            Assert.Equal((1068d, 480d), (window.Width, window.Height));
        }

        [AvaloniaFact]
        public void OpenPresetsSelectsTheFirstSidebarRow() {
            using var scope = ChromeScope.Open(UiChrome.Kde);
            SettingsWindow window = Shown();
            WindowKeys.Press(window, Key.D4, KeyModifiers.Alt);

            window.SelectPresetsPane();

            Assert.Equal(0, window.ActiveTabIndex);
            Assert.True(window.SidebarRows[0].IsSelected);
        }

        [AvaloniaTheory]
        [InlineData(UiChrome.Kde, "Settings")]
        [InlineData(UiChrome.Gnome, "Preferences")]
        public async Task TheOlderPresetWarningSaysImportAgainAndNamesTheSettingsWord(UiChrome chrome, string word) {
            using var scope = ChromeScope.Open(chrome);
            await InspectorTestSupport.GetCacheAsync();
            DataCache old = CacheVersions.Create(1);
            var preset = new Preset("Vanilla Old", true, true);
            var window = new SettingsWindow(new SettingsWindow.SettingsWindowOptions(old) { Presets = [preset], SelectedPreset = preset });
            window.Show();
            Dispatcher.UIThread.RunJobs();

            string expected = $"“Vanilla Old” was made by an older version of Foreman. Import it again from Factorio in {word} > Presets to count belts, inserters and pumps.";
            Assert.Equal(expected, window.GeneralTabControl.LogisticsWarningBlockControl.Text);
            Assert.Equal(expected, window.ViewModel.LogisticsWarning);
        }

        [AvaloniaFact]
        public void TheLogisticsGroupStaysInsideGeneralUnderTheSidebar() {
            using var scope = ChromeScope.Open(UiChrome.Gnome);
            SettingsWindow window = Shown();
            WindowKeys.Press(window, Key.D3, KeyModifiers.Alt);

            Assert.Equal(["New nodes", "Logistics", "Counts"], window.GeneralTabControl.GetVisualDescendants().OfType<FormGroup>().Select(g => g.Title));
        }

        [AvaloniaFact]
        public void TheMacKeepsItsToolbarTabStripAndFixedSize() {
            using var scope = ChromeScope.Open(UiChrome.Mac, hostIsMac: true);
            SettingsWindow window = Shown();

            Assert.True(window.PaneStripControl.IsEffectivelyVisible);
            Assert.False(window.PaneSidebarControl.IsVisible);
            Assert.False(window.CanResize);
            Assert.Equal((520d, 480d), (window.Width, window.Height));
            Assert.Equal("Presets", window.Title);
        }
    }
}
