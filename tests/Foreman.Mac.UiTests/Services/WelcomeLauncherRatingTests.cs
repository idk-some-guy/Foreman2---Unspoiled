using Avalonia.Headless.XUnit;
using Foreman.Mac.Services;
using Foreman.DataCaching;
using Foreman.DataCaching.Storage;
using Foreman.Mac.UiTests.support;
using Foreman.Graph;
using Foreman.Serialization;
using System.Collections.Generic;
using System.Threading.Tasks;
using Xunit;

namespace Foreman.Mac.UiTests.Services {
    public class WelcomeLauncherRatingTests {
        [AvaloniaFact]
        public async Task RatePresets_ForAListedGraph_RatesEveryInstalledPreset() {
            using var library = new LibraryFixture();
            var settings = new AppSettings { CurrentPresetName = "Factorio 2.1 Vanilla" };
            var resolver = new PresetResolver(userPresetsDirectoryOverride: library.NewTempDir());
            var context = new ShellContext(library.Service, settings, new DataCache(false), null, resolver);
            var document = new GraphViewerSaveDocument {
                Version = GraphSaveFormat.SaveFormatVersion,
                SavedPresetName = "Factorio 2.0 Vanilla",
                IncludedMods = new Dictionary<string, string>(),
                ProductionGraph = GraphSaveCodec.BuildProductionGraph(new ProductionGraph()),
            };
            library.Service.Create("turbo", "Factorio 2.0 Vanilla", GraphSaveCodec.WriteViewerDocumentToString(document), 0, null);
            GraphRow row = Assert.Single(library.Service.All());

            List<PresetErrorPackage> ratings = await WelcomeLauncher.BuildHost(context, () => null).RatePresets(row);

            Assert.Equal(resolver.BuildPresetList(settings.CurrentPresetName).Count, ratings.Count);
        }

        [AvaloniaFact]
        public void GraphDataFor_ForAListedGraph_ReturnsTheStoredData() {
            using var library = new LibraryFixture();
            var context = new ShellContext(library.Service, new AppSettings(), new DataCache(false), null, null);
            library.Service.Create("turbo", "Factorio 2.0 Vanilla", "{\"stored\":true}", 0, null);
            GraphRow row = Assert.Single(library.Service.All());

            Assert.Equal("{\"stored\":true}", WelcomeLauncher.GraphDataFor(context, row));
        }
    }
}
