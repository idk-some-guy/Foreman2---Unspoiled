using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Foreman.DataCaching;
using Foreman.Mac.Kit.Controls;
using Foreman.Mac.Services;
using Foreman.Mac.UiTests.support;
using Foreman.Mac.Views;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Xunit;

namespace Foreman.Mac.UiTests.Views {
    public class WelcomePresetMenuTests {
        private const string Label = "Update From Factorio…";
        private static readonly Preset Vanilla = new("Factorio 2.0 Vanilla", false, false);
        private static readonly Preset OldModpack = new("Old Modpack", false, false);
        private static readonly Preset MysteryPack = new("Mystery Pack", false, false);

        private sealed class Env : IDisposable {
            public LibraryFixture Library { get; } = new();
            public AppSettings Settings { get; } = new() { CurrentPresetName = Vanilla.Name };
            public List<string> Loads { get; } = [];
            public List<string> Updates { get; } = [];
            public Func<Preset, Task<bool>> Update { get; set; } = _ => Task.FromResult(false);
            public WelcomeWindow Window { get; private set; } = null!;

            public WelcomeWindow Open() {
                var host = new WelcomeHost {
                    Library = Library.Service,
                    Settings = Settings,
                    SaveSettings = () => { },
                    InstalledPresets = () => [Vanilla, OldModpack, MysteryPack],
                    LoadPreset = (preset, _, _) => { Loads.Add(preset.Name); return Task.FromResult(true); },
                    UpdatePreset = preset => { Updates.Add(preset.Name); return Update(preset); },
                };
                Window = new WelcomeWindow(host);
                Window.Show();
                Dispatcher.UIThread.RunJobs();
                AnimationClock.Settle();
                return Window;
            }

            public void Dispose() {
                Window.Close();
                WelcomeWindow.ForgetSize();
                Library.Dispose();
            }
        }

        private static ListBoxItem RowFor(WelcomeWindow window, string name) =>
            window.PresetList.GetVisualDescendants().OfType<ListBoxItem>().Single(i => i.DataContext is Preset p && p.Name == name);

        private static void RightClick(ListBoxItem row) {
            Window window = row.GetVisualAncestors().OfType<Window>().First();
            TextBlock label = row.GetVisualDescendants().OfType<TextBlock>().First();
            Point at = Avalonia.VisualExtensions.TranslatePoint(label, new Point(12, label.Bounds.Height / 2), window) ?? default;
            var pointer = new Pointer(Pointer.GetNextFreeId(), PointerType.Mouse, true);
            var properties = new PointerPointProperties(RawInputModifiers.RightMouseButton, PointerUpdateKind.RightButtonPressed);
            label.RaiseEvent(new PointerPressedEventArgs(label, pointer, window, at, 0, properties, KeyModifiers.None));
            Dispatcher.UIThread.RunJobs();
        }

        private static MenuRow OnlyItem(WelcomeWindow window) => Assert.Single(window.PresetMenu.Items);

        [AvaloniaFact]
        public void RightClick_OnAnotherRow_OpensTheMenu_WithTheOneItem_AndLeavesTheSelection() {
            using var env = new Env();
            WelcomeWindow window = env.Open();
            Preset selectedBefore = Assert.IsType<Preset>(window.PresetList.SelectedItem);

            RightClick(RowFor(window, "Old Modpack"));

            Assert.True(window.PresetMenuPopup.IsOpen);
            MenuRow item = OnlyItem(window);
            Assert.Equal(Label, item.Text);
            Assert.False(item.HasCheckSlot);
            Assert.False(item.IsSeparator);
            Assert.Same(selectedBefore, window.PresetList.SelectedItem);
            Assert.Empty(env.Loads);
        }

        [AvaloniaFact]
        public void RightClick_ShowsTheMenuRing_UntilTheMenuCloses() {
            using var env = new Env();
            WelcomeWindow window = env.Open();
            ListBoxItem row = RowFor(window, "Old Modpack");

            RightClick(row);
            Assert.True(FocusRing.GetShowAlways(row));

            window.PresetMenuPopup.IsOpen = false;
            Dispatcher.UIThread.RunJobs();
            Assert.False(FocusRing.GetShowAlways(row));
        }

        [AvaloniaFact]
        public void Item_IsDisabledForABundledPreset_WithTheHelpText() {
            using var env = new Env();
            WelcomeWindow window = env.Open();

            RightClick(RowFor(window, "Factorio 2.0 Vanilla"));

            MenuRow item = OnlyItem(window);
            Assert.False(item.IsEnabled);
            Assert.Equal("Built-in presets update with Foreman.", item.HelpText);
        }

        [AvaloniaFact]
        public void Item_IsEnabledForAUserPreset_WithNoHelpText() {
            using var env = new Env();
            WelcomeWindow window = env.Open();

            RightClick(RowFor(window, "Mystery Pack"));

            MenuRow item = OnlyItem(window);
            Assert.True(item.IsEnabled);
            Assert.Null(item.HelpText);
        }

        [AvaloniaFact]
        public void Item_Activated_CallsTheHostWithThatPreset_AndClosesTheMenu() {
            using var env = new Env();
            WelcomeWindow window = env.Open();
            RightClick(RowFor(window, "Old Modpack"));

            window.PresetMenu.HighlightedIndex = 0;
            window.PresetMenu.ActivateHighlighted();
            Dispatcher.UIThread.RunJobs();

            Assert.Equal(["Old Modpack"], env.Updates);
            Assert.False(window.PresetMenuPopup.IsOpen);
            Assert.Empty(env.Loads);
        }

        [AvaloniaFact]
        public void DisabledItem_Activated_DoesNothing() {
            using var env = new Env();
            WelcomeWindow window = env.Open();
            RightClick(RowFor(window, "Factorio 2.0 Vanilla"));

            window.PresetMenu.HighlightedIndex = 0;
            window.PresetMenu.ActivateHighlighted();
            Dispatcher.UIThread.RunJobs();

            Assert.Empty(env.Updates);
        }

        [AvaloniaFact]
        public void ShiftF10_OnTheFocusedRow_OpensTheMenuWithoutSelecting() {
            using var env = new Env();
            WelcomeWindow window = env.Open();
            ListBoxItem row = RowFor(window, "Mystery Pack");
            Preset selectedBefore = Assert.IsType<Preset>(window.PresetList.SelectedItem);
            row.Focus();
            Dispatcher.UIThread.RunJobs();

            CanvasKeys.KeyDownOn(row, Key.F10, KeyModifiers.Shift);

            Assert.True(window.PresetMenuPopup.IsOpen);
            Assert.Same(selectedBefore, window.PresetList.SelectedItem);
            Assert.Empty(env.Loads);
        }

        [AvaloniaFact]
        public void MenuKey_OnTheFocusedRow_OpensTheMenu() {
            using var env = new Env();
            WelcomeWindow window = env.Open();
            ListBoxItem row = RowFor(window, "Mystery Pack");
            row.Focus();
            Dispatcher.UIThread.RunJobs();

            CanvasKeys.KeyDownOn(row, Key.Apps);

            Assert.True(window.PresetMenuPopup.IsOpen);
        }

        [AvaloniaFact]
        public void Return_WithTheMenuOpen_ActivatesTheItem_AndEscapeClosesAndRefocusesTheRow() {
            using var env = new Env();
            WelcomeWindow window = env.Open();
            ListBoxItem row = RowFor(window, "Mystery Pack");
            row.Focus();
            CanvasKeys.KeyDownOn(row, Key.F10, KeyModifiers.Shift);

            CanvasKeys.KeyDownOn(row, Key.Escape);

            Assert.False(window.PresetMenuPopup.IsOpen);
            Assert.True(row.IsFocused);
            Assert.Empty(env.Updates);

            CanvasKeys.KeyDownOn(row, Key.F10, KeyModifiers.Shift);
            CanvasKeys.KeyDownOn(row, Key.Enter);

            Assert.Equal(["Mystery Pack"], env.Updates);
            Assert.False(window.PresetMenuPopup.IsOpen);
        }

        [AvaloniaFact]
        public void PresetList_HelpText_MentionsShiftF10() {
            using var env = new Env();
            WelcomeWindow window = env.Open();

            Assert.Equal("Shift F10 opens the context menu.", AutomationProperties.GetHelpText(window.PresetList));
        }

        [AvaloniaFact]
        public async Task Update_Succeeded_RefreshesTheRowCaption_AndKeepsTheSelection() {
            string path = PresetProcessor.GetUserPresetPath("Old Modpack", ".pjson");
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, "{\"mods\":[{\"name\":\"base\",\"version\":\"2.0.28\"}]}");
            File.SetLastWriteTimeUtc(path, new DateTime(2026, 1, 1, 0, 0, 1, DateTimeKind.Utc));
            try {
                await PresetHeaders.GetAsync(OldModpack);
                using var env = new Env();
                env.Update = _ => {
                    File.WriteAllText(path, $"{{\"{PresetExportFormat.VersionPropertyName}\":{PresetExportFormat.CurrentVersion},\"mods\":[{{\"name\":\"base\",\"version\":\"2.0.28\"}}]}}");
                    File.SetLastWriteTimeUtc(path, new DateTime(2026, 1, 1, 0, 0, 2, DateTimeKind.Utc));
                    return Task.FromResult(true);
                };
                WelcomeWindow window = env.Open();
                ListBoxItem row = RowFor(window, "Old Modpack");
                Preset selectedBefore = Assert.IsType<Preset>(window.PresetList.SelectedItem);
                TextBlock Caption() => row.GetVisualDescendants().OfType<TextBlock>().Single(t => t.Name == "PresetVersionText");
                Assert.Equal("2.0.28 · Outdated", Caption().Text);

                await window.UpdatePresetAsync(OldModpack);
                await Task.Delay(200);
                Dispatcher.UIThread.RunJobs();

                Assert.Equal("2.0.28", Caption().Text);
                Assert.Same(selectedBefore, window.PresetList.SelectedItem);
            } finally {
                File.Delete(path);
            }
        }
    }
}
