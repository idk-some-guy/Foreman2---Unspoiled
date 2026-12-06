using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Foreman.DataCaching;
using Foreman.Mac.Services;
using Foreman.Mac.UiTests.support;
using Foreman.Mac.Views;
using Foreman.Mac.Views.Sheets;
using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Xunit;

namespace Foreman.Mac.UiTests.Views.Settings {
    public class PresetUpdateMenuTests {
        private const string Label = "Update From Factorio…";
        private const string BuiltInHelp = "Built-in presets update with Foreman.";
        private static readonly string[] Bundled = ["Factorio 2.0 Vanilla", "Factorio 2.0 Space Age", "Factorio 2.1 Vanilla", "Factorio 2.1 Space Age"];

        private static SettingsWindow Open(params Preset[] presets) {
            var options = new SettingsWindow.SettingsWindowOptions(new DataCache(false)) {
                Presets = [new Preset("Current Preset", true, false), .. presets],
                SelectedPreset = null,
            };
            var window = new SettingsWindow(options);
            window.Show();
            Dispatcher.UIThread.RunJobs();
            return window;
        }

        private static ListBoxItem RowFor(SettingsWindow window, string name) =>
            window.PresetsTabControl.PresetListBoxControl.GetVisualDescendants().OfType<ListBoxItem>().Single(i => i.DataContext is Preset p && p.Name == name);

        [AvaloniaFact]
        public void ContextMenu_ListsUsePresetUpdateSeparatorDelete_InThatOrder() {
            var window = Open(new Preset("Old Modpack", false, false));

            object[] items = [.. window.PresetsTabControl.PresetListBoxControl.ContextMenu!.Items.Cast<object>()];

            Assert.Equal(4, items.Length);
            Assert.Equal("Use Preset", Assert.IsType<MenuItem>(items[0]).Header);
            Assert.Equal(Label, Assert.IsType<MenuItem>(items[1]).Header);
            Assert.IsType<Separator>(items[2]);
            Assert.Equal("Delete Preset", Assert.IsType<MenuItem>(items[3]).Header);
            Assert.Same(window.PresetsTabControl.UpdatePresetMenuItemControl, items[1]);
            window.Close();
        }

        [AvaloniaFact]
        public void UpdateItem_IsDisabledForEveryBundledPreset_WithTheHelpText_AndNoTooltip() {
            var window = Open();
            MenuItem update = window.PresetsTabControl.UpdatePresetMenuItemControl;

            foreach (string name in Bundled) {
                window.UpdatePresetMenuCaptionsFor(new Preset(name, false, false));

                Assert.False(update.IsEnabled, name);
                Assert.Equal(BuiltInHelp, AutomationProperties.GetHelpText(update));
                Assert.Null(ToolTip.GetTip(update));
            }
            window.Close();
        }

        [AvaloniaFact]
        public void UpdateItem_IsEnabledForAUserPreset_EvenWithABundledLookingDefaultFlag() {
            var window = Open();
            MenuItem update = window.PresetsTabControl.UpdatePresetMenuItemControl;

            window.UpdatePresetMenuCaptionsFor(new Preset("Old Modpack", false, true));

            Assert.True(update.IsEnabled);
            Assert.True(string.IsNullOrEmpty(AutomationProperties.GetHelpText(update)));
            Assert.Equal(Label, update.Header);
            window.Close();
        }

        [AvaloniaFact]
        public void PresetList_HelpText_MentionsDoubleClickAndShiftF10() {
            var window = Open();

            Assert.Equal("Double-click a preset to make it the current one. Shift F10 opens the context menu.",
                AutomationProperties.GetHelpText(window.PresetsTabControl.PresetListBoxControl));
            window.Close();
        }

        [AvaloniaFact]
        public void ShiftF10_OnAFocusedRow_OpensTheMenu() {
            var window = Open(new Preset("Old Modpack", false, false));
            ListBoxItem row = RowFor(window, "Old Modpack");
            row.Focus();
            Dispatcher.UIThread.RunJobs();

            CanvasKeys.KeyDownOn(row, Key.F10, KeyModifiers.Shift);
            row.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyUpEvent, Key = Key.F10, KeyModifiers = KeyModifiers.Shift });
            Dispatcher.UIThread.RunJobs();

            Assert.True(window.PresetsTabControl.PresetListBoxControl.ContextMenu!.IsOpen);
            window.Close();
        }

        [AvaloniaFact]
        public void MenuKey_OnAFocusedRow_OpensTheMenu() {
            var window = Open(new Preset("Old Modpack", false, false));
            ListBoxItem row = RowFor(window, "Old Modpack");
            row.Focus();
            Dispatcher.UIThread.RunJobs();

            CanvasKeys.KeyDownOn(row, Key.Apps);
            row.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyUpEvent, Key = Key.Apps });
            Dispatcher.UIThread.RunJobs();

            Assert.True(window.PresetsTabControl.PresetListBoxControl.ContextMenu!.IsOpen);
            window.Close();
        }

        [AvaloniaFact]
        public async Task UpdateItem_Click_OpensTheUpdateSheetForThatPreset() {
            var window = Open(new Preset("Old Modpack", false, false));
            Preset old = window.Options.Presets!.Single(p => p.Name == "Old Modpack");
            string? title = null;
            string? lockedName = null;
            window.ImportPresetDialogStub = sheet => {
                title = sheet.Title;
                lockedName = (sheet.PresetNameRowControl.Content as TextBlock)?.Text;
                return Task.CompletedTask;
            };

            await window.SimulateUpdatePresetMenuItemClickAsync(old);

            Assert.Equal("Update a preset", title);
            Assert.Equal("Old Modpack", lockedName);
            window.Close();
        }

        [AvaloniaFact]
        public async Task UpdateItem_Succeeded_RefreshesTheCaptionAndModList_AndKeepsTheSelection() {
            Preset old = WriteUserPreset("Old Modpack", "{\"mods\":[{\"name\":\"base\",\"version\":\"2.0.28\"}]}", stamp: 1);
            try {
                await PresetHeaders.GetAsync(old);
                var window = Open(old);
                int reads = 0;
                window.PresetInfoReaderStub = _ => { reads++; return Task.FromResult(new PresetInfo()); };
                window.PresetsTabControl.PresetListBoxControl.SelectedItem = old;
                int readsBefore = reads;
                ListBoxItem row = RowFor(window, "Old Modpack");
                Assert.Equal("2.0.28 · Outdated", row.GetVisualDescendants().OfType<TextBlock>().Single(t => t.Name == "PresetVersionText").Text);
                window.ImportPresetDialogStub = sheet => {
                    WriteUserPreset("Old Modpack", $"{{\"{PresetExportFormat.VersionPropertyName}\":{PresetExportFormat.CurrentVersion},\"mods\":[{{\"name\":\"base\",\"version\":\"2.0.28\"}}]}}", stamp: 2);
                    sheet.SimulateImportSuccess("Old Modpack");
                    return Task.CompletedTask;
                };

                await window.SimulateUpdatePresetMenuItemClickAsync(old);
                await Task.Delay(200);
                Dispatcher.UIThread.RunJobs();

                Assert.Equal("2.0.28", row.GetVisualDescendants().OfType<TextBlock>().Single(t => t.Name == "PresetVersionText").Text);
                Assert.Same(old, window.PresetsTabControl.PresetListBoxControl.SelectedItem);
                Assert.True(reads > readsBefore);
                window.Close();
            } finally {
                File.Delete(PresetProcessor.GetUserPresetPath("Old Modpack", ".pjson"));
            }
        }

        [AvaloniaFact]
        public async Task UpdateItem_Cancelled_ChangesNothing() {
            var old = new Preset("Old Modpack", false, false);
            var window = Open(old);
            int reloads = 0;
            window.ReloadRequested += () => reloads++;
            window.ImportPresetDialogStub = _ => Task.CompletedTask;

            await window.SimulateUpdatePresetMenuItemClickAsync(window.Options.Presets!.Single(p => p.Name == "Old Modpack"));

            Assert.Equal(0, reloads);
            window.Close();
        }

        private static Preset WriteUserPreset(string name, string json, int stamp) {
            string path = PresetProcessor.GetUserPresetPath(name, ".pjson");
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, json);
            File.SetLastWriteTimeUtc(path, new DateTime(2026, 1, 1, 0, 0, stamp, DateTimeKind.Utc));
            return new Preset(name, false, false);
        }
    }
}
