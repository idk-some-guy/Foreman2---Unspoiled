using Avalonia.Headless.XUnit;
using Foreman.App.Tests.support;
using Foreman.App.Views.Sheets;
using Foreman.DataCaching;
using Foreman.Kit.Platform;
using Foreman.Models.Research;
using System;
using System.Threading.Tasks;
using Xunit;

namespace Foreman.App.Tests.Sheets {
    public sealed class ResearchSyncSheetLinuxTests {
        private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);

        private static async Task<string> NewerGameNote() {
            using var shell = ShellFixture.Open();
            DataCache preset = CacheVersions.Create(0, new FactorioGameVersion(2, 1, 24));
            typeof(DataCache).GetProperty(nameof(DataCache.PresetName))!.SetValue(preset, "Vanilla 2.1");
            var info = new SaveFileInfo { TicksPlayed = 100 };
            info.Mods["base"] = "2.1.30";
            var sheet = new ResearchSyncSheet(shell.Graph, preset, "/tmp/saves/Megabase.zip") {
                LoadPipelineStub = (_, _) => new SaveFileReader.Result { Outcome = SaveFileLoadOutcome.Ok, SaveFileInfo = info },
            };

            await sheet.RunAsync().WaitAsync(Timeout);

            return sheet.VersionNoteText;
        }

        private const string Note = "“Megabase” comes from Factorio 2.1.30; the preset “Vanilla 2.1” is from 2.1.24. To match them, import the preset again in ";

        [AvaloniaFact]
        public async Task TheNewerGameNoteNamesSettingsUnderKde() {
            using var scope = ChromeScope.Open(UiChrome.Kde);

            Assert.Equal(Note + "Settings > Presets.", await NewerGameNote());
        }

        [AvaloniaFact]
        public async Task TheNewerGameNoteNamesPreferencesUnderGnome() {
            using var scope = ChromeScope.Open(UiChrome.Gnome);

            Assert.Equal(Note + "Preferences > Presets.", await NewerGameNote());
        }

        [AvaloniaFact]
        public async Task TheNewerGameNoteKeepsSettingsOnTheMac() {
            using var scope = ChromeScope.Open(UiChrome.Mac, hostIsMac: true);

            Assert.Equal(Note + "Settings > Presets.", await NewerGameNote());
        }
    }
}
