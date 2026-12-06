using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using Foreman.DataCaching;
using Foreman.Mac.Services;
using Foreman.Mac.UiTests.support;
using Foreman.Mac.Views;
using Foreman.Mac.Views.Sheets;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Xunit;

namespace Foreman.Mac.UiTests.Services {
    public class PresetUpdateFlowTests {
        private static readonly Preset Old = new("Old Modpack", false, false);
        private static readonly Preset Other = new("Other Modpack", false, false);

        [AvaloniaFact]
        public async Task Run_OpensTheSheetInUpdateModeForThatPreset_AndReportsSuccess() {
            var owner = new Window();
            owner.Show();
            string? title = null;
            string? name = null;

            bool updated = await PresetUpdateFlow.RunAsync(owner, Old, sheet => {
                title = sheet.Title;
                name = (sheet.PresetNameRowControl.Content as TextBlock)?.Text;
                sheet.SimulateImportSuccess("Old Modpack");
                return Task.CompletedTask;
            });

            Assert.True(updated);
            Assert.Equal("Update a preset", title);
            Assert.Equal("Old Modpack", name);
            owner.Close();
        }

        [AvaloniaFact]
        public async Task Run_CancelledSheet_ReportsFailure() {
            var owner = new Window();
            owner.Show();

            bool updated = await PresetUpdateFlow.RunAsync(owner, Old, _ => Task.CompletedTask);

            Assert.False(updated);
            owner.Close();
        }

        private sealed class Rig : IDisposable {
            public LibraryFixture Library { get; } = new();
            public AppSettings Settings { get; } = new() { CurrentPresetName = "Old Modpack" };
            public ShellContext Context { get; }
            public List<string> Loads { get; } = [];
            public WelcomeWindow Welcome { get; }

            public Rig(bool sheetSucceeds) {
                Context = new ShellContext(Library.Service, Settings, new DataCache(false), null, null) { CacheLoaded = false };
                WelcomeLauncher.CacheLoaderOverride = preset => {
                    Loads.Add(preset.Name);
                    return Task.FromResult<DataCache?>(CacheVersions.Create(PresetExportFormat.CurrentVersion, new FactorioGameVersion(2, 0, 28)));
                };
                PresetUpdateFlow.SheetStub = sheet => {
                    if (sheetSucceeds)
                        sheet.SimulateImportSuccess("Old Modpack");
                    return Task.CompletedTask;
                };
                ShellHost.Context = Context;
                Welcome = WelcomeLauncher.Show(Context, Old)!;
            }

            public async Task SettleAsync() {
                await Welcome.ViewModel.LoadTask;
                Dispatcher.UIThread.RunJobs();
            }

            public void Dispose() {
                WelcomeLauncher.Current?.Close();
                WelcomeLauncher.CacheLoaderOverride = null;
                PresetUpdateFlow.SheetStub = null;
                ShellHost.Context = null;
                ShellHost.ResetQueue();
                WelcomeWindow.ForgetSize();
                Library.Dispose();
            }
        }

        [AvaloniaFact]
        public async Task LauncherUpdate_OfTheCurrentPreset_ReloadsItThroughTheWelcomeLoad() {
            using var rig = new Rig(sheetSucceeds: true);
            await rig.SettleAsync();
            Assert.Equal(["Old Modpack"], rig.Loads);

            bool updated = await WelcomeLauncher.UpdatePresetAsync(rig.Context, rig.Welcome, Old);
            await rig.SettleAsync();

            Assert.True(updated);
            Assert.Equal(["Old Modpack", "Old Modpack"], rig.Loads);
        }

        [AvaloniaFact]
        public async Task LauncherUpdate_OfAnotherPreset_DoesNotReload() {
            using var rig = new Rig(sheetSucceeds: true);
            await rig.SettleAsync();

            bool updated = await WelcomeLauncher.UpdatePresetAsync(rig.Context, rig.Welcome, Other);
            await rig.SettleAsync();

            Assert.True(updated);
            Assert.Equal(["Old Modpack"], rig.Loads);
        }

        [AvaloniaFact]
        public async Task LauncherUpdate_Cancelled_DoesNotReload() {
            using var rig = new Rig(sheetSucceeds: false);
            await rig.SettleAsync();

            bool updated = await WelcomeLauncher.UpdatePresetAsync(rig.Context, rig.Welcome, Old);
            await rig.SettleAsync();

            Assert.False(updated);
            Assert.Equal(["Old Modpack"], rig.Loads);
        }

        [AvaloniaFact]
        public async Task WelcomeHostUpdatePreset_RunsTheLauncherUpdateOnTheWelcomeWindow() {
            using var rig = new Rig(sheetSucceeds: true);
            await rig.SettleAsync();

            bool updated = await WelcomeLauncher.BuildHost(rig.Context, () => rig.Welcome).UpdatePreset(Old);
            await rig.SettleAsync();

            Assert.True(updated);
            Assert.Equal(2, rig.Loads.Count);
        }
    }
}
