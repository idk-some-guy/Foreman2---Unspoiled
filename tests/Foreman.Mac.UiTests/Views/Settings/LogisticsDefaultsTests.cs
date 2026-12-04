using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Media.Imaging;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Foreman.DataCaching;
using Foreman.Graph;
using Foreman.Mac.Kit.Composites;
using Foreman.Mac.Services;
using Foreman.Mac.UiTests.Inspector;
using Foreman.Mac.UiTests.support;
using Foreman.Mac.ViewModels;
using Foreman.Mac.Views;
using Foreman.Mac.Views.Settings;
using Foreman.Models;
using Foreman.Models.Logistics;
using Foreman.Models.Nodes;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json.Nodes;
using System.Threading.Tasks;
using Xunit;
using DrawingPoint = System.Drawing.Point;
using PopUp = Foreman.Mac.Kit.Controls.PopUp;
using Segmented = Foreman.Mac.Kit.Controls.Segmented;

namespace Foreman.Mac.UiTests.Views.Settings {
    public class LogisticsDefaultsTests : IDisposable {
        private readonly List<string> tempDirs = [];

        private const string VanillaPresetName = "Factorio 2.0 Vanilla";
        private const string OldPresetName = "Vanilla Old";
        private const string NoDataSentence = "“Vanilla Old” was made by an older version of Foreman. Import it again from Factorio in Settings > Presets to count belts, inserters and pumps.";

        private string NewTempDir() {
            string dir = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
            Directory.CreateDirectory(dir);
            tempDirs.Add(dir);
            return dir;
        }

        public void Dispose() {
            foreach (string dir in tempDirs)
                Directory.Delete(dir, true);
            GC.SuppressFinalize(this);
        }

        private static async Task<DataCache> VanillaAsync() => await InspectorTestSupport.GetCacheAsync();

        private static SettingsWindow NewSettingsWindow(DataCache cache, string presetName, AppSettings? settings = null) {
            var preset = new Preset(presetName, true, true);
            var window = new SettingsWindow(new SettingsWindow.SettingsWindowOptions(cache) { Presets = [preset], SelectedPreset = preset });
            window.ViewModel.LoadFrom(settings ?? new AppSettings());
            window.Show();
            window.SimulateTabClick(2);
            AnimationClock.UntilReflowsSettled(window);
            return window;
        }

        private MainWindow NewMainWindow(DataCache cache, AppSettings settings) {
            var window = new MainWindow();
            window.Show();
            window.DataCache = cache;
            window.Settings = settings;
            window.PresetResolver = new PresetResolver(NewTempDir());
            window.SettingsService = new SettingsService(NewTempDir());
            window.ApplyLoadedSettings();
            Dispatcher.UIThread.RunJobs();
            return window;
        }

        private static SettingsWindow OpenSettings(MainWindow window) {
            SettingsWindow? captured = null;
            window.SettingsDialogStub = w => captured = w;
            window.ShowSettings();
            return captured!;
        }

        private static ProductionGraph GraphOf(MainWindow window) => window.GraphCanvas.Viewer.Graph;

        private static (LinkId Id, NodeLink Link) LinkOf(MainWindow window, string item, double ratePerSec) {
            var viewer = window.GraphCanvas.Viewer;
            DataCache cache = window.DataCache!;
            var pair = new ItemQualityPair(cache.Items[item], cache.DefaultQuality!);
            NodeId supplier = viewer.Session.Editor.CreateSupplierNode(pair, new DrawingPoint(0, 0));
            NodeId consumer = viewer.Session.Editor.CreateConsumerNode(pair, new DrawingPoint(300, 0));
            LinkId id = viewer.Session.Editor.CreateLink(supplier, consumer, pair);
            viewer.Session.TryGetDomainLink(id, out NodeLink? link);
            link!.ThroughputPerSec = ratePerSec;
            link.SupplierNode.SolveState = NodeSolveState.Current;
            link.ConsumerNode.SolveState = NodeSolveState.Current;
            GraphOf(window).RecomputeLogistics();
            return (id, link);
        }

        [AvaloniaFact]
        public async Task Defaults_Group() {
            SettingsWindow window = NewSettingsWindow(await VanillaAsync(), VanillaPresetName);
            GeneralTab tab = window.GeneralTabControl;

            FormGroup[] groups = [.. tab.GetVisualDescendants().OfType<FormGroup>()];
            Assert.Equal(["New nodes", "Logistics", "Counts"], groups.Select(g => g.Title));
            FormGroup group = groups[1];
            FormRow[] rows = [.. group.Items.Cast<FormRow>()];
            Assert.Equal(["Default belt", "Default inserter", "Default fluid link", "Default pump"], rows.Select(r => r.Label));
            Assert.Equal([
                "Chooses the belt every link uses unless you pick another.",
                "Chooses the inserter every recipe input uses unless you pick another.",
                "Chooses whether fluid links run as plain pipe or with pumps.",
                "Chooses the pump a pumped link uses unless you pick another.",
            ], rows.Select(r => r.Note));
            Assert.All(rows, r => Assert.Equal(FormRowLabelColumn.Window, r.LabelColumn));

            PopUp belt = tab.DefaultBeltPopUpControl;
            Assert.Same(belt, rows[0].Content);
            Assert.Equal(170, belt.Width);
            Assert.Same(tab.DefaultInserterPopUpControl, rows[1].Content);
            Assert.Same(tab.DefaultFluidLinkSegmentedControl, rows[2].Content);
            Assert.Same(tab.DefaultPumpPopUpControl, rows[3].Content);

            DataCache cache = await VanillaAsync();
            Assert.Equal(LogisticsMath.BySpeed(cache.Belts.Values).Select(b => b.FriendlyName), belt.Items);
            Assert.Equal(belt.Items.Count, belt.ItemIcons.Count);
            Assert.NotNull(belt.Icon);
            Assert.IsType<Bitmap>(belt.Icon);
            Border frame = belt.GetVisualDescendants().OfType<Border>().Single(b => b.Name == "PART_IconFrame");
            Assert.True(frame.IsVisible);
            Assert.Equal(16, frame.Bounds.Width, 0.5);
            Assert.Equal(["Pipeline", "Pumped"], tab.DefaultFluidLinkSegmentedControl.Items.Cast<string>());
            Assert.Equal(0, tab.DefaultFluidLinkSegmentedControl.SelectedIndex);
            Assert.False(tab.LogisticsWarningBlockControl.IsVisible);
        }

        [AvaloniaFact]
        public async Task Defaults_PopUpsWriteEntityNamesToTheViewModel_AndSlowestIsStoredAsNull() {
            DataCache cache = await VanillaAsync();
            SettingsWindow window = NewSettingsWindow(cache, VanillaPresetName);
            GeneralTab tab = window.GeneralTabControl;

            tab.DefaultBeltPopUpControl.SelectedItem = cache.Belts["fast-transport-belt"].FriendlyName;
            tab.DefaultInserterPopUpControl.SelectedItem = cache.Inserters["fast-inserter"].FriendlyName;
            tab.DefaultFluidLinkSegmentedControl.SelectedIndex = 1;

            Assert.Equal("fast-transport-belt", window.ViewModel.DefaultBelt);
            Assert.Equal("fast-inserter", window.ViewModel.DefaultInserter);
            Assert.Equal(1, window.ViewModel.DefaultFluidTransportIndex);

            tab.DefaultBeltPopUpControl.SelectedItem = cache.Belts["transport-belt"].FriendlyName;
            Assert.Null(window.ViewModel.DefaultBelt);
        }

        [AvaloniaFact]
        public async Task Defaults_ChangeRecolorsAutoLinks() {
            DataCache cache = await VanillaAsync();
            MainWindow window = NewMainWindow(cache, new AppSettings());
            ProductionGraph graph = GraphOf(window);
            (_, NodeLink auto) = LinkOf(window, "iron-plate", 30);
            (LinkId overriddenId, NodeLink overridden) = LinkOf(window, "copper-plate", 30);
            window.GraphCanvas.Viewer.Session.Editor.SetLinkBelt(overriddenId, "express-transport-belt");
            Assert.Equal("transport-belt", graph.Logistics.For(auto)!.Belt!.Name);

            int solves = 0, recomputes = 0;
            graph.NodeValuesUpdated += (_, _) => solves++;
            graph.LogisticsUpdated += (_, _) => recomputes++;
            SettingsWindow settings = OpenSettings(window);
            settings.ViewModel.DefaultBelt = "fast-transport-belt";

            Assert.Equal("fast-transport-belt", graph.Logistics.For(auto)!.Belt!.Name);
            Assert.Equal("express-transport-belt", graph.Logistics.For(overridden)!.Belt!.Name);
            Assert.Equal("fast-transport-belt", graph.DefaultBelt!.Name);
            Assert.Equal("fast-transport-belt", window.Settings!.DefaultBelt);
            Assert.Equal(0, solves);
            Assert.True(recomputes > 0);

            settings.ViewModel.DefaultBelt = "express-transport-belt";
            Assert.Equal("express-transport-belt", graph.Logistics.For(auto)!.Belt!.Name);
            Assert.Equal("express-transport-belt", graph.Logistics.For(overridden)!.Belt!.Name);
            Assert.NotNull(overridden.Belt);
            Assert.Null(auto.Belt);
        }

        [AvaloniaFact]
        public async Task Defaults_ChangeFollowsInserterAndPumpAndFluidLink() {
            DataCache cache = await VanillaAsync();
            MainWindow window = NewMainWindow(cache, new AppSettings());
            ProductionGraph graph = GraphOf(window);
            SettingsWindow settings = OpenSettings(window);

            settings.ViewModel.DefaultInserter = "fast-inserter";
            settings.ViewModel.DefaultPump = "pump";
            settings.ViewModel.DefaultFluidTransportIndex = 1;

            Assert.Equal("fast-inserter", graph.DefaultInserter!.Name);
            Assert.Equal(TransportKind.Pumped, graph.DefaultFluidTransport);
            Assert.Equal(TransportKind.Pumped, window.Settings!.DefaultFluidTransport);
            Assert.Equal("fast-inserter", window.Settings.DefaultInserter);
        }

        [AvaloniaFact]
        public async Task Defaults_PumpEnabledWithPipeline() {
            SettingsWindow window = NewSettingsWindow(await VanillaAsync(), VanillaPresetName);
            GeneralTab tab = window.GeneralTabControl;

            Assert.Equal(0, window.ViewModel.DefaultFluidTransportIndex);
            Assert.True(tab.DefaultPumpPopUpControl.IsEnabled);
            Assert.True(tab.DefaultFluidLinkSegmentedControl.IsEnabled);
            tab.DefaultFluidLinkSegmentedControl.SelectedIndex = 1;
            Assert.True(tab.DefaultPumpPopUpControl.IsEnabled);
        }

        [AvaloniaFact]
        public async Task Defaults_StoredMissing_ShowsSlowest() {
            DataCache cache = await VanillaAsync();
            var stored = new AppSettings { DefaultBelt = "turbo-transport-belt", DefaultInserter = "no-such-inserter", DefaultPump = "no-such-pump" };
            SettingsWindow window = NewSettingsWindow(cache, VanillaPresetName, stored);
            GeneralTab tab = window.GeneralTabControl;

            Assert.Equal("Transport belt", tab.DefaultBeltPopUpControl.SelectedItem);
            Assert.Equal(LogisticsMath.Slowest(cache.Inserters.Values)!.FriendlyName, tab.DefaultInserterPopUpControl.SelectedItem);
            Assert.Equal(LogisticsMath.Slowest(cache.Pumps.Values)!.FriendlyName, tab.DefaultPumpPopUpControl.SelectedItem);
        }

        [AvaloniaFact]
        public async Task Defaults_NoDataPreset() {
            await VanillaAsync();
            DataCache old = CacheVersions.Create(1);
            SettingsWindow window = NewSettingsWindow(old, OldPresetName);
            GeneralTab tab = window.GeneralTabControl;

            Assert.All([tab.DefaultBeltPopUpControl, tab.DefaultInserterPopUpControl, tab.DefaultPumpPopUpControl], p => {
                Assert.False(p.IsEnabled);
                Assert.Equal("None", p.DisplayText);
            });
            Assert.False(tab.DefaultFluidLinkSegmentedControl.IsEnabled);
            Assert.True(window.ViewModel.LogisticsDisabled);
            Assert.Equal(NoDataSentence, window.ViewModel.LogisticsWarning);
            NoticeBlock block = tab.LogisticsWarningBlockControl;
            Assert.True(block.IsVisible);
            Assert.Equal(NoticeTone.Warning, block.Tone);
            Assert.Equal(NoDataSentence, block.Text);
            Assert.Single(tab.GetVisualDescendants().OfType<NoticeBlock>(), b => b.IsVisible);
        }

        [AvaloniaFact]
        public async Task Defaults_StoredMissing_SurvivesOpeningAGraph() {
            DataCache cache = await VanillaAsync();
            MainWindow window = NewMainWindow(cache, new AppSettings { CurrentPresetName = VanillaPresetName, DefaultBelt = "turbo-transport-belt" });
            string path = Path.Combine(NewTempDir(), "vanilla.fjson");
            await window.ExportGraphAsync(path);

            await window.LoadGraphJsonAsync(await File.ReadAllTextAsync(path), "Vanilla");

            Assert.Equal("turbo-transport-belt", window.Settings!.DefaultBelt);
            Assert.Equal("transport-belt", GraphOf(window).DefaultBelt!.Name);
        }

        [AvaloniaFact]
        public void Defaults_PresetWithoutAnEntity_ShowsNone() {
            DataCache current = CacheVersions.Create(2);
            Assert.Empty(current.Pumps);
            SettingsWindow window = NewSettingsWindow(current, VanillaPresetName);
            GeneralTab tab = window.GeneralTabControl;

            Assert.Equal("None", tab.DefaultPumpPopUpControl.DisplayText);
            Assert.Equal("None", tab.DefaultBeltPopUpControl.DisplayText);
            Assert.False(tab.DefaultPumpPopUpControl.IsEnabled);
            Assert.False(window.ViewModel.LogisticsDisabled);
            Assert.False(tab.LogisticsWarningBlockControl.IsVisible);
        }

        [AvaloniaFact]
        public async Task Defaults_RestoreDefaults() {
            DataCache cache = await VanillaAsync();
            var stored = new AppSettings { DefaultBelt = "fast-transport-belt", DefaultInserter = "fast-inserter", DefaultPump = "pump", DefaultFluidTransport = TransportKind.Pumped };
            SettingsWindow window = NewSettingsWindow(cache, VanillaPresetName, stored);
            GeneralTab tab = window.GeneralTabControl;
            Assert.False(window.ViewModel.IsAtDefaults(SettingsPane.General));

            window.ViewModel.RestoreDefaults(SettingsPane.General);

            Assert.Null(window.ViewModel.DefaultBelt);
            Assert.Null(window.ViewModel.DefaultInserter);
            Assert.Null(window.ViewModel.DefaultPump);
            Assert.Equal(0, window.ViewModel.DefaultFluidTransportIndex);
            Assert.Equal("Transport belt", tab.DefaultBeltPopUpControl.SelectedItem);
            Assert.Equal(LogisticsMath.Slowest(cache.Inserters.Values)!.FriendlyName, tab.DefaultInserterPopUpControl.SelectedItem);
            Assert.Equal(0, tab.DefaultFluidLinkSegmentedControl.SelectedIndex);
            Assert.True(window.ViewModel.IsAtDefaults(SettingsPane.General));
        }

        [AvaloniaFact]
        public void Defaults_Persist() {
            string home = NewTempDir();
            var written = new AppSettings { DefaultBelt = "express-transport-belt", DefaultInserter = "bulk-inserter", DefaultPump = "pump", DefaultFluidTransport = TransportKind.Pumped };
            var viewModel = new SettingsViewModel();
            viewModel.LoadFrom(written);
            var applied = new AppSettings();
            viewModel.ApplyTo(applied);
            new SettingsService(home).Save(applied);

            AppSettings read = new SettingsService(home).Load();

            Assert.Equal("express-transport-belt", read.DefaultBelt);
            Assert.Equal("bulk-inserter", read.DefaultInserter);
            Assert.Equal("pump", read.DefaultPump);
            Assert.Equal(TransportKind.Pumped, read.DefaultFluidTransport);
        }

        [AvaloniaFact]
        public async Task Defaults_NewGraphSeeded() {
            DataCache cache = await VanillaAsync();
            var settings = new AppSettings { DefaultBelt = "fast-transport-belt", DefaultInserter = "fast-inserter", DefaultFluidTransport = TransportKind.Pumped };
            MainWindow window = NewMainWindow(cache, settings);
            ProductionGraph graph = GraphOf(window);
            Assert.Equal("fast-transport-belt", graph.DefaultBelt!.Name);
            Assert.Equal(TransportKind.Pumped, graph.DefaultFluidTransport);

            graph.DefaultBelt = cache.Belts["express-transport-belt"];
            await window.NewGraphAsync();

            Assert.Equal("fast-transport-belt", graph.DefaultBelt!.Name);
            Assert.Equal("fast-inserter", graph.DefaultInserter!.Name);
            Assert.Equal(TransportKind.Pumped, graph.DefaultFluidTransport);
        }

        [AvaloniaFact]
        public async Task Defaults_NewGraphAfterASettingsChange_UsesTheChangedDefault() {
            DataCache cache = await VanillaAsync();
            MainWindow window = NewMainWindow(cache, new AppSettings());
            SettingsWindow settings = OpenSettings(window);
            settings.ViewModel.DefaultBelt = "express-transport-belt";

            await window.NewGraphAsync();

            Assert.Equal("express-transport-belt", GraphOf(window).DefaultBelt!.Name);
        }

        [AvaloniaFact]
        public async Task Defaults_LoadedGraph_KeepsItsOwnDefaults_AndSeedsOneWithout() {
            DataCache cache = await VanillaAsync();
            string home = NewTempDir();
            MainWindow window = NewMainWindow(cache, new AppSettings { CurrentPresetName = VanillaPresetName, DefaultBelt = "fast-transport-belt" });
            GraphOf(window).DefaultBelt = cache.Belts["express-transport-belt"];
            string path = Path.Combine(home, "own.fjson");
            await window.ExportGraphAsync(path);
            string own = await File.ReadAllTextAsync(path);

            window.Settings!.DefaultBelt = "fast-transport-belt";
            await window.LoadGraphJsonAsync(own, "Own");
            Assert.Equal("express-transport-belt", GraphOf(window).DefaultBelt!.Name);

            JsonNode root = JsonNode.Parse(own)!;
            StripLogisticsDefaults(root);
            window.Settings.DefaultBelt = "fast-transport-belt";
            await window.LoadGraphJsonAsync(root.ToJsonString(), "Bare");
            Assert.Equal("fast-transport-belt", GraphOf(window).DefaultBelt!.Name);
        }

        [AvaloniaFact]
        public async Task VoiceOver_Defaults() {
            DataCache cache = await VanillaAsync();
            var stored = new AppSettings { DefaultBelt = "fast-transport-belt" };
            SettingsWindow window = NewSettingsWindow(cache, VanillaPresetName, stored);

            Assert.Equal("Default belt", AutomationProperties.GetName(window.GeneralTabControl.DefaultBeltPopUpControl));
            Assert.Equal("Fast transport belt", window.GeneralTabControl.DefaultBeltPopUpControl.DisplayText);
            Assert.Equal("Default fluid link", AutomationProperties.GetName(window.GeneralTabControl.DefaultFluidLinkSegmentedControl));
            Assert.Equal("Default inserter", AutomationProperties.GetName(window.GeneralTabControl.DefaultInserterPopUpControl));
            Assert.Equal("Default pump", AutomationProperties.GetName(window.GeneralTabControl.DefaultPumpPopUpControl));
        }

        private static void StripLogisticsDefaults(JsonNode node) {
            if (node is JsonObject obj) {
                foreach (string key in new[] { "DefaultBelt", "DefaultInserter", "DefaultPump", "DefaultFluidTransport" })
                    obj.Remove(key);
                foreach (JsonNode? child in obj.Select(p => p.Value).ToList())
                    if (child is not null)
                        StripLogisticsDefaults(child);
            } else if (node is JsonArray array) {
                foreach (JsonNode? child in array)
                    if (child is not null)
                        StripLogisticsDefaults(child);
            }
        }
    }
}
