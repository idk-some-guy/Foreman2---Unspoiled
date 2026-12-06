using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using Foreman.DataCaching;
using Foreman.Mac.Kit.Composites;
using Foreman.Mac.Kit.Controls;
using Foreman.Mac.UiTests.support;
using Foreman.Mac.Views.Sheets;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.Versioning;
using System.Threading;
using System.Threading.Tasks;
using Xunit;

namespace Foreman.Mac.UiTests.Sheets {
    [UnsupportedOSPlatform("windows")]
    public class PresetUpdateSheetTests {
        private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);
        private static readonly Preset Existing = new("Old Modpack", false, false);

        private static string NewTempDir() {
            string dir = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
            Directory.CreateDirectory(dir);
            return dir;
        }

        private static string NewValidatingFactorioInstall() {
            string macOsDir = Path.Combine(NewTempDir(), "factorio.app", "Contents", "MacOS");
            Directory.CreateDirectory(macOsDir);
            string exePath = Path.Combine(macOsDir, "factorio");
            File.WriteAllText(exePath, "#!/bin/sh\nprintf 'Version: 2.0.28 (build 1, mac64, headless)\\n'\nexit 0\n");
            File.SetUnixFileMode(exePath,
                UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute |
                UnixFileMode.GroupRead | UnixFileMode.GroupExecute | UnixFileMode.OtherRead | UnixFileMode.OtherExecute);
            return Path.GetDirectoryName(macOsDir)!;
        }

        private static string WriteModsFolder() {
            string dir = NewTempDir();
            File.WriteAllText(Path.Combine(dir, "mod-list.json"), "{\"mods\":[]}");
            return dir;
        }

        private static PresetImportSheet Updating(Preset? preset = null) {
            var sheet = PresetImportSheet.ForUpdate(preset ?? Existing, []);
            sheet.FactorioLocationTextBoxControl.Text = NewValidatingFactorioInstall();
            sheet.ModsLocationTextBoxControl.Text = WriteModsFolder();
            return sheet;
        }

        private static FormRow NameRow(PresetImportSheet sheet) => sheet.PresetNameRowControl;

        [AvaloniaFact]
        public void UpdateSheet_TitleWidthAndButtons_FollowTheRulings() {
            var sheet = Updating();

            Assert.Equal("Update a preset", sheet.Title);
            Assert.Equal(SheetWidthClass.Wide, sheet.WidthClass);
            Assert.Equal(["Show Log…", "Cancel", "Update"], sheet.Buttons!.Items.OfType<Button>().Select(b => (string)b.Content!));
            Assert.Same(sheet.OKButtonControl, sheet.DefaultButton);
            Assert.False(sheet.ShowLogButtonControl.IsVisible);
        }

        [AvaloniaFact]
        public void UpdateSheet_NameRow_ShowsTheLockedNameAsStaticText() {
            var sheet = Updating();

            FormRow row = NameRow(sheet);
            Assert.Equal("Preset", row.Label);
            ValueText value = Assert.IsType<ValueText>(row.Content);
            Assert.Equal("Old Modpack", value.Text);
            Assert.False(value.Focusable);
            Assert.Equal("Preset", AutomationProperties.GetName(value));
            Assert.Equal("Updating replaces its items, recipes, and icons. If the update fails, the preset stays as it is.", row.Note);
            Assert.True(string.IsNullOrEmpty(row.Error));
        }

        [AvaloniaFact]
        public void UpdateSheet_RowOrder_IsInstallPresetMods() {
            var sheet = Updating();
            SheetFixture.Present(sheet);

            var labels = sheet.GetVisualDescendants().OfType<FormRow>().Select(r => r.Label).ToList();
            Assert.Equal(["Factorio install", "Preset", "Mods folder"], labels);
        }

        [AvaloniaFact]
        public async Task UpdateSheet_BundledName_StillShowsNoNameProblem() {
            var sheet = Updating(new Preset("Factorio 2.0 Vanilla", false, false));

            await sheet.RunImportAsync().WaitAsync(Timeout);

            Assert.True(string.IsNullOrEmpty(NameRow(sheet).Error));
        }

        [AvaloniaFact]
        public async Task UpdateSheet_Run_SkipsTheReplaceConfirmation_AndKeepsTheName() {
            var sheet = PresetImportSheet.ForUpdate(Existing, []);
            sheet.FactorioLocationTextBoxControl.Text = NewValidatingFactorioInstall();
            sheet.ModsLocationTextBoxControl.Text = WriteModsFolder();
            bool confirmed = false;
            string? processedName = null;
            sheet.ConfirmDialogStub = (_, _) => { confirmed = true; return Task.FromResult(true); };
            sheet.ProcessPresetStub = (_, _, _, name, _, _, _, _) => {
                processedName = name;
                return Task.FromResult(new PresetImporter.Result { Outcome = PresetImportOutcome.Ok, NewPresetName = name });
            };

            await sheet.RunImportAsync().WaitAsync(Timeout);

            Assert.False(confirmed);
            Assert.Equal("Old Modpack", processedName);
            Assert.Equal(true, sheet.DialogResultValue);
            Assert.Equal("Old Modpack", sheet.NewPresetName);
        }

        [AvaloniaFact]
        public async Task UpdateSheet_Progress_SaysUpdating() {
            var sheet = Updating();
            var sentences = new List<string>();
            sheet.ActivityChanged += (_, _) => {
                if (sheet.Activity is { Kind: SheetActivityKind.InProgress } activity && (sentences.Count == 0 || sentences[^1] != activity.Sentence))
                    sentences.Add(activity.Sentence);
            };
            var reported = new TaskCompletionSource();
            var gate = new TaskCompletionSource();
            sheet.ProcessPresetStub = async (_, _, _, name, _, progress, _, _) => {
                progress.Report(new(20, ""));
                reported.TrySetResult();
                await gate.Task;
                return new PresetImporter.Result { Outcome = PresetImportOutcome.Ok, NewPresetName = name };
            };

            Task run = sheet.RunImportAsync();
            await reported.Task.WaitAsync(Timeout);
            AnimationClock.Settle(300);
            gate.TrySetResult();
            await run.WaitAsync(Timeout);

            Assert.Contains("Updating “Old Modpack” — reading recipes and items from Factorio (2 of 4).", sentences);
            Assert.DoesNotContain(sentences, s => s.Contains("Importing", StringComparison.Ordinal));
        }

        [AvaloniaFact]
        public async Task UpdateSheet_Failure_NamesTheUnchangedPreset() {
            var sheet = Updating();
            (_, SheetHost host, Task<bool?> _) = SheetFixture.Present(sheet);
            sheet.ProcessPresetStub = (_, _, _, _, _, _, _, _) => Task.FromResult(new PresetImporter.Result {
                Outcome = PresetImportOutcome.Failed,
                Failure = FactorioRunFailure.AnotherInstanceRunning,
                WarningMessage = "running",
            });

            await sheet.RunImportAsync().WaitAsync(Timeout);
            AnimationClock.Settle();

            StatePanel strip = SheetFixture.StripOf(host);
            Assert.Equal("Couldn’t update “Old Modpack”. Factorio is already running. Quit Factorio, then try again. The preset is unchanged.", strip.Sentence);
            Assert.True(sheet.ShowLogButtonControl.IsEffectivelyVisible);
            Assert.Null(sheet.DialogResultValue);
        }

        [AvaloniaFact]
        public async Task UpdateSheet_MissingIcons_AsksToContinueUpdating() {
            var sheet = Updating();
            string? title = null;
            sheet.ConfirmDialogStub = (t, _) => { title = t; return Task.FromResult(true); };
            sheet.ProcessPresetStub = async (_, _, _, name, _, _, confirm, _) => {
                await confirm(3, 400);
                return new PresetImporter.Result { Outcome = PresetImportOutcome.Ok, NewPresetName = name };
            };

            await sheet.RunImportAsync().WaitAsync(Timeout);

            Assert.Equal("Continue updating with missing icons?", title);
        }

        [AvaloniaFact]
        public async Task UpdateSheet_RealPipelineFailing_LeavesTheExistingPresetFilesUntouched() {
            string macOsDir = Path.Combine(NewTempDir(), "factorio.app", "Contents", "MacOS");
            Directory.CreateDirectory(macOsDir);
            string exePath = Path.Combine(macOsDir, "factorio");
            File.WriteAllText(exePath, "#!/bin/sh\ncase \"$1\" in\n--version) printf 'Version: 2.0.76 (build 1, mac64, headless)\\n';;\n*) touch ./temp-save.zip; printf 'nothing useful\\n';;\nesac\nexit 0\n");
            File.SetUnixFileMode(exePath, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute | UnixFileMode.GroupRead | UnixFileMode.GroupExecute | UnixFileMode.OtherRead | UnixFileMode.OtherExecute);
            string presets = NewTempDir();
            var originals = new Dictionary<string, string>();
            foreach (string extension in new[] { ".pjson", ".json", ".dat" }) {
                originals[extension] = "original" + extension;
                File.WriteAllText(Path.Combine(presets, "Old Modpack" + extension), originals[extension]);
            }
            var sheet = PresetImportSheet.ForUpdate(Existing, []);
            sheet.PresetsDirectoryOverride = presets;
            sheet.ScratchDirectoryOverride = NewTempDir();
            sheet.FactorioLocationTextBoxControl.Text = Path.GetDirectoryName(macOsDir);
            sheet.ModsLocationTextBoxControl.Text = WriteModsFolder();
            (_, SheetHost host, Task<bool?> _) = SheetFixture.Present(sheet);

            await sheet.RunImportAsync().WaitAsync(Timeout);
            AnimationClock.Settle();

            Assert.Equal(StatePanelShape.Error, SheetFixture.StripOf(host).Shape);
            Assert.Null(sheet.DialogResultValue);
            foreach ((string extension, string content) in originals)
                Assert.Equal(content, File.ReadAllText(Path.Combine(presets, "Old Modpack" + extension)));
            Assert.Equal(3, Directory.GetFiles(presets).Length);
        }
    }
}
