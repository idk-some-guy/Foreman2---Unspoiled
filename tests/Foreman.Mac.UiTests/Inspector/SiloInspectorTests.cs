using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Foreman.DataCaching;
using Foreman.DataCaching.DataTypes;
using Foreman.Graph;
using Foreman.Mac.Canvas;
using Foreman.Mac.Kit.Composites;
using Foreman.Mac.Kit.Controls;
using Foreman.Mac.UiTests.support;
using Foreman.Mac.Views.Inspector;
using Foreman.Mac.Views.Networks;
using Foreman.Models;
using Foreman.Models.Logistics;
using Foreman.Models.Networks;
using Foreman.Models.Nodes;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using Xunit;

namespace Foreman.Mac.UiTests.Inspector {
    public class SiloInspectorTests {
        private const string EmptyCaption = "No cargo. The silo makes rocket parts for other nodes. Link a launchable item into it to launch that item instead.";
        private const string OverlapNote = "The silo crafts the next rocket’s parts during a launch, so a cycle is the longer of the two.";
        private const string NoOverlapNote = "The silo can’t craft during a launch, so a cycle adds the two.";

        private sealed class Rig : IDisposable {
            private readonly ShellFixture shell;
            private int nextRow;

            private Rig(ShellFixture shell) => this.shell = shell;

            public MainWindow Window => shell.Window;
            public GraphViewer Viewer => shell.Window.GraphCanvas.Viewer;
            public ProductionGraph Graph => shell.Graph;
            public DataCache Cache => shell.Window.DataCache!;
            public IProductionGraphEditor Editor => Viewer.Session.Editor;
            public RecipeSegmentView View => Window.Inspector.FindControl<RecipeSegmentView>("RecipeSegment")!;
            public SiloGroups Silo => View.SiloSections;
            public NodeId Id { get; private set; }
            public RocketSiloNode Domain { get; private set; } = null!;

            public static Rig Open(bool hasData = true, bool lift = true) {
                ShellFixture shell = ShellFixture.Open();
                shell.Graph.SeedLogisticsDefaults(shell.Window.DataCache!, "transport-belt", "inserter", "pump", TransportKind.Pipeline);
                ManualTaskScheduler.Defer(shell.Graph);
                shell.Graph.NetworkFigures = new NetworkFigures(null, null, null, null, lift ? 1_000_000d : null, hasData);
                var rig = new Rig(shell);
                IRocketSilo silo = rig.Cache.RocketSilos.Values.First();
                rig.Id = rig.Editor.CreateRocketSiloNode(new RecipeQualityPair(rig.Cache.Recipes[silo.FixedRecipe!], rig.Cache.DefaultQuality!), new Point(0, 0));
                rig.Viewer.Session.TryGetDomainNode(rig.Id, out BaseNode? node);
                rig.Domain = (RocketSiloNode)node!;
                return rig;
            }

            public ItemQualityPair Cargo(int index) =>
                Cache.Items.Values.OrderBy(i => i.Name).Select(i => new ItemQualityPair(i, Cache.DefaultQuality!))
                    .Where(pair => !Domain.Inputs.Contains(pair) && Domain.CanTakeInput(pair)).ElementAt(index);

            public NodeLink Load(ItemQualityPair item, double ratePerSec) {
                NodeId supplier = Editor.CreateSupplierNode(item, new Point(-400, 300 * nextRow++));
                LinkId id = Editor.CreateLink(supplier, Id, item);
                Viewer.Session.TryGetDomainLink(id, out NodeLink? link);
                link!.ThroughputPerSec = ratePerSec;
                return link;
            }

            public void LoadTwo() {
                ItemQualityPair first = Cargo(0), second = Cargo(1);
                Load(first, Domain.ItemsPerRocket(first) * 0.005);
                Load(second, Domain.ItemsPerRocket(second) * 0.005);
            }

            public void Select() {
                Window.ViewModel.Inspector.IsPinned = true;
                Viewer.SetSelection([Viewer.NodeElementDictionary[Id]]);
                Pump();
            }

            public void Settle() {
                foreach (BaseNode node in Graph.Nodes)
                    node.SolveState = NodeSolveState.Current;
                Graph.RecomputeLogistics();
                Pump();
            }

            public void Pump() {
                Dispatcher.UIThread.RunJobs();
                Window.UpdateLayout();
                Dispatcher.UIThread.RunJobs();
            }

            public IDisposable StorageCap(int? cap) {
                var silo = (RocketSiloPrototype)Domain.Silo;
                int? original = silo.PartsStorageCap;
                silo.PartsStorageCap = cap;
                return new Restore(() => silo.PartsStorageCap = original);
            }

            private sealed class Restore(Action action) : IDisposable {
                public void Dispose() => action();
            }

            public SiloCount Count => Graph.NetworkCounts.For(Domain)!;

            public string[] Groups() => [.. View.GetVisualDescendants().OfType<InspectorGroup>().Where(g => g.IsEffectivelyVisible).Select(g => g.Header?.ToString() ?? "")];

            public void Dispose() => shell.Dispose();
        }

        private static Button OpenPresets(StatePanel panel) => (Button)panel.Buttons!.Items.Cast<object>().Single();

        private static string Num(double value) => Math.Round(value, 1).ToString("0.#", System.Globalization.CultureInfo.InvariantCulture);

        [AvaloniaFact]
        public void SiloInspector_Groups_WithoutCargoTheOrderIsRecipeCargoRateAssembler() {
            using var rig = Rig.Open();
            rig.Settle();
            rig.Select();

            string[] groups = rig.Groups();
            Assert.Equal(["Recipe", "Cargo", "Rate", "Assembler"], groups.Take(4));
            Assert.DoesNotContain("Launch", groups);
            Assert.DoesNotContain("Silos", groups);
            Assert.Equal("Rocket silo · no cargo", rig.Window.Inspector.FindControl<TextBlock>("IdentitySubtitle")!.Text);
            Assert.Equal(EmptyCaption, rig.Silo.EmptyCaption.Text);
            Assert.True(rig.Silo.EmptyCaption.IsEffectivelyVisible);
            Assert.Empty(rig.Silo.CargoBlocks);
            Assert.Equal("Silos", rig.View.BuildingsRow.Label);
            Assert.False(rig.View.RecipePickButton.IsEffectivelyVisible);
        }

        [AvaloniaFact]
        public void SiloInspector_Groups_WithCargoTheOrderIsRecipeCargoLaunchSilosAssembler() {
            using var rig = Rig.Open();
            rig.LoadTwo();
            rig.Settle();
            rig.Select();

            string[] groups = rig.Groups();
            Assert.Equal(["Recipe", "Cargo", "Launch", "Silos", "Assembler"], groups.Take(5));
            Assert.DoesNotContain("Rate", groups);
            Assert.Equal("Rocket silo · 2 cargo items", rig.Window.Inspector.FindControl<TextBlock>("IdentitySubtitle")!.Text);
            Assert.False(rig.Silo.EmptyCaption.IsEffectivelyVisible);
            Assert.Equal(2, rig.Silo.CargoBlocks.Count);
            Assert.Equal("Silos", rig.Groups().First(g => g == "Silos"));
        }

        [AvaloniaFact]
        public void SiloInspector_Copy_PinsTheVanillaFigures() {
            using var rig = Rig.Open();
            rig.LoadTwo();
            rig.Settle();
            rig.Select();
            SiloGroups silo = rig.Silo;
            SiloCargoBlock fish = silo.CargoBlocks.Single(b => b.NameText.Text == "Raw fish"), satellite = silo.CargoBlocks.Single(b => b.NameText.Text == "Satellite");

            Assert.Equal(("1.5/s in", "300", "3.33 kg each. A rocket lifts 1 t."), (fish.TrailingText.Text, fish.PerRocketValue.Text, fish.PerRocketRow.Note));
            Assert.Equal("Per rocket, 300. 3.33 kilograms each. A rocket lifts 1000 kilograms.", fish.PerRocketRow.SpokenLabel);
            Assert.Equal(("0.005/s in", "1", "1 t each. A rocket lifts 1 t."), (satellite.TrailingText.Text, satellite.PerRocketValue.Text, satellite.PerRocketRow.Note));
            Assert.Equal("Per rocket, 1. 1000 kilograms each. A rocket lifts 1000 kilograms.", satellite.PerRocketRow.SpokenLabel);
            Assert.Equal("0.6/min", silo.RocketsValue.Text);
            Assert.Equal("Rockets, 0.6 per minute", silo.RocketsRow.SpokenLabel);
            Assert.Equal(["Craft parts", "Launch", "Cycle"], silo.Cycle.Rows.Select(r => r.Label.Text));
            Assert.Equal(["100 parts ÷ 1 × 3 s ÷ 1 speed", "From the preset", null], silo.Cycle.Rows.Select(r => r.Sub.Text));
            Assert.Equal(["300 s", "23.5 s", "300 s"], silo.Cycle.Rows.Select(r => r.Value.Text));
            Assert.Equal("Craft parts, 300 seconds", AutomationProperties.GetName(silo.Cycle.Rows[0]));
            Assert.Equal(OverlapNote, silo.CycleNote.Text);
            Assert.Equal("Derived from the preset: 23.5 s.", silo.LaunchTime.Row.Note);
            Assert.Equal("3 silos", silo.NeedsValue.Text);
            Assert.Equal("3 silos’ worth of work: 0.6 rockets/min at one rocket per 300 s each.", silo.NeedsRow.Note);
            Assert.Equal("Needs, 3 silos. 3 silos’ worth of work: 0.6 rockets/min at one rocket per 300 s each.", silo.NeedsRow.SpokenLabel);

            using (rig.StorageCap(1)) {
                rig.Settle();
                Assert.Equal(NoOverlapNote, silo.CycleNote.Text);
                Assert.Equal(["300 s", "23.5 s", "323.5 s"], silo.Cycle.Rows.Select(r => r.Value.Text));
            }
        }

        [AvaloniaFact]
        public void SiloInspector_Copy_PinsTheConflictSentence() {
            using var rig = Rig.Open();
            rig.LoadTwo();
            rig.Settle();
            rig.Select();
            SiloGroups silo = rig.Silo;

            silo.ModeSegmented.SelectedIndex = 1;
            rig.Pump();
            silo.SilosStepper.Value = 1;
            foreach (NodeLink link in rig.Domain.InputLinks)
                link.ThroughputPerSec = rig.Domain.ItemsPerRocket(link.Item) * 5 / 300d;
            rig.Settle();

            Assert.Equal("One silo launches 0.2 rockets/min, but the cargo needs 2. Raise the silos or set them to Auto.", silo.Conflict.Text);
            Assert.Equal("Over by 9 silos.", silo.NeedsRow.Note);
            Assert.Equal("Needs, 10 silos. Over by 9 silos.", silo.NeedsRow.SpokenLabel);

            silo.SilosStepper.Value = 4;
            rig.Settle();
            Assert.Equal("4 silos launch 0.8 rockets/min, but the cargo needs 2. Raise the silos or set them to Auto.", silo.Conflict.Text);
            silo.SilosStepper.Value = 10;
            rig.Settle();
            Assert.False(silo.Conflict.IsVisible);
        }

        [AvaloniaFact]
        public void SiloInspector_Groups_OneCargoItemReadsSingular() {
            using var rig = Rig.Open();
            rig.Load(rig.Cargo(0), rig.Domain.ItemsPerRocket(rig.Cargo(0)) * 0.005);
            rig.Settle();
            rig.Select();

            Assert.Equal("Rocket silo · 1 cargo item", rig.Window.Inspector.FindControl<TextBlock>("IdentitySubtitle")!.Text);
        }

        [AvaloniaFact]
        public void SiloInspector_Cargo_EachItemHasAutoManualRateAndPerRocketFigures() {
            using var rig = Rig.Open();
            rig.LoadTwo();
            rig.Settle();
            rig.Select();
            ItemQualityPair item = rig.Domain.CargoItems[0];
            SiloCargoBlock block = rig.Silo.CargoBlocks[0];
            double lift = rig.Graph.NetworkFigures.RocketLiftWeight!.Value;
            double weight = ((IItem)item.Item!).Weight;

            Assert.Equal(item.FriendlyName, block.NameText.Text);
            Assert.Equal(["Auto", "Manual"], block.RateMode.Items);
            Assert.Equal(0, block.RateMode.SelectedIndex);
            Assert.Equal(84, block.RateMode.Width);
            Assert.Equal(72, block.RateStepper.Width);
            Assert.False(block.RateStepper.IsVisible);
            Assert.Equal("Rate", block.RateRow.Label);
            Assert.Equal("Per rocket", block.PerRocketRow.Label);
            Assert.Equal(rig.Domain.ItemsPerRocket(item).ToString(DisplayCulture.Format), block.PerRocketValue.Text);
            Assert.Equal($"{NetworkText.Weight(weight)} each. A rocket lifts {NetworkText.Weight(lift)}.", block.PerRocketRow.Note);
            Assert.EndsWith(" in", block.TrailingText.Text);
        }

        [AvaloniaFact]
        public void SiloInspector_Cargo_ManualStartsAtTheCurrentRateAndWritesThroughTheEditor() {
            using var rig = Rig.Open();
            rig.LoadTwo();
            rig.Settle();
            rig.Select();
            ItemQualityPair item = rig.Domain.CargoItems[0];
            SiloCargoBlock block = rig.Silo.CargoBlocks[0];
            double current = rig.Domain.InputLinks.Where(l => l.Item == item).Sum(l => l.ThroughputPerSec);

            block.RateMode.SelectedIndex = 1;
            rig.Pump();

            Assert.Equal(new CargoRate(RateType.Manual, current), rig.Domain.RateFor(item));
            Assert.True(block.RateStepper.IsVisible);
            Assert.Equal(current * ProductionGraph.RateMultiplierFor(rig.Graph.SelectedRateUnit), block.RateStepper.Value, 3);

            block.RateStepper.Value = 7;
            rig.Pump();
            Assert.Equal(7 / (double)ProductionGraph.RateMultiplierFor(rig.Graph.SelectedRateUnit), rig.Domain.RateFor(item).DesiredPerSec, 6);

            block.RateMode.SelectedIndex = 0;
            rig.Pump();
            Assert.Equal(CargoRate.Auto, rig.Domain.RateFor(item));
            Assert.False(block.RateStepper.IsVisible);
        }

        [AvaloniaFact]
        public void SiloInspector_Launch_TheCycleTableShowsCraftLaunchAndTheTotal() {
            using var rig = Rig.Open();
            rig.LoadTwo();
            rig.Settle();
            rig.Select();
            SiloGroups silo = rig.Silo;
            SiloCount count = rig.Count;

            Assert.Equal($"{Num(count.RocketsPerMinute)}/min", silo.RocketsValue.Text);
            Assert.Equal("Rockets", silo.RocketsRow.Label);
            Assert.Equal(["Craft parts", "Launch", "Cycle"], silo.Cycle.Rows.Select(r => r.Label.Text));
            Assert.Equal([NetworkText.Seconds(count.CraftSeconds), NetworkText.Seconds(count.LaunchSeconds), NetworkText.Seconds(count.CycleSeconds)], silo.Cycle.Rows.Select(r => r.Value.Text));
            double productivity = rig.Domain.GetProductivityBonus() + 1;
            Assert.Equal($"{rig.Domain.Silo.PartsPerRocket} parts ÷ {Num(productivity)} × {Num(rig.Domain.RecipeDefinition.Time)} s ÷ {Num(rig.Domain.GetAssemblerSpeed())} speed", silo.Cycle.Rows[0].Sub.Text);
            Assert.Equal("From the preset", silo.Cycle.Rows[1].Sub.Text);
            Assert.False(silo.Cycle.Rows[2].Sub.IsVisible);
            Assert.Equal(count.Overlaps ? OverlapNote : NoOverlapNote, silo.CycleNote.Text);
        }

        [AvaloniaFact]
        public void SiloInspector_Launch_BothOverlapNotesAppear() {
            using var rig = Rig.Open();
            rig.LoadTwo();
            rig.Settle();
            rig.Select();
            bool overlaps = rig.Count.Overlaps;
            Assert.Equal(overlaps ? OverlapNote : NoOverlapNote, rig.Silo.CycleNote.Text);

            using (rig.StorageCap(overlaps ? 1 : null)) {
                rig.Settle();
                Assert.Equal(overlaps ? NoOverlapNote : OverlapNote, rig.Silo.CycleNote.Text);
            }
        }

        [AvaloniaFact]
        public void SiloInspector_Launch_LaunchTimeIsTypedWithAMarkAndReverts() {
            using var rig = Rig.Open();
            rig.LoadTwo();
            rig.Settle();
            rig.Select();
            SiloLaunchRow launch = rig.Silo.LaunchTime;
            double derived = rig.Domain.Silo.DerivedLaunchSeconds!.Value;

            Assert.Equal("Launch time", launch.Row.Label);
            Assert.Equal((1d, 600d, 88d, 1, "s"), (launch.Stepper.Minimum, launch.Stepper.Maximum, launch.Stepper.Width, launch.Stepper.Decimals, launch.Stepper.Unit));
            Assert.Equal(derived, launch.Stepper.Value);
            Assert.Equal($"Derived from the preset: {Num(derived)} s.", launch.Row.Note);
            Assert.True(launch.Revert.IsReserved);
            Assert.Equal(0, launch.Dot.Opacity);
            Assert.False(launch.Row.IsEmphasized);

            launch.Stepper.Value = derived + 20;
            rig.Pump();
            AnimationClock.Settle(250);

            Assert.Equal(derived + 20, rig.Domain.TypedLaunchSeconds);
            Assert.True(launch.Row.IsEmphasized);
            Assert.Equal(1, launch.Dot.Opacity);
            Assert.False(launch.Revert.IsReserved);
            Assert.Equal("Typed", rig.Silo.Cycle.Rows[1].Sub.Text);
            Assert.Equal($"Derived from the preset: {Num(derived)} s.", launch.Row.Note);

            CanvasKeys.KeyDownOn(launch.Row, Key.Back, KeyModifiers.Meta);
            rig.Pump();
            Assert.Null(rig.Domain.TypedLaunchSeconds);
            Assert.True(launch.Revert.IsReserved);
            Assert.Equal("From the preset", rig.Silo.Cycle.Rows[1].Sub.Text);

            launch.Stepper.Value = derived + 20;
            rig.Pump();
            launch.Revert.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            rig.Pump();
            Assert.Null(rig.Domain.TypedLaunchSeconds);
        }

        [AvaloniaFact]
        public void SiloInspector_Silos_ModeFixedHoldsTheCountAndNeedsReadsTheAutoCount() {
            using var rig = Rig.Open();
            rig.LoadTwo();
            rig.Settle();
            rig.Select();
            SiloGroups silo = rig.Silo;
            int auto = rig.Count.Silos;

            Assert.Equal(["Auto", "Fixed"], silo.ModeSegmented.Items);
            Assert.Equal(0, silo.ModeSegmented.SelectedIndex);
            Assert.False(silo.SilosRow.IsVisible);
            Assert.Equal(NetworkText.Silos(auto), silo.NeedsValue.Text);
            Assert.Equal($"{NetworkText.RocketsNumber(rig.Count.SilosWorth)} silos’ worth of work: {NetworkText.Rockets(rig.Count.WantedRocketsPerMinute)} at one rocket per {NetworkText.Seconds(rig.Count.CycleSeconds)} each.", silo.NeedsRow.Note);

            silo.ModeSegmented.SelectedIndex = 1;
            rig.Settle();
            Assert.Equal(RateType.Manual, rig.Domain.RateType);
            Assert.True(silo.SilosRow.IsVisible);
            Assert.Equal((1d, 999d, 56d), (silo.SilosStepper.Minimum, silo.SilosStepper.Maximum, silo.SilosStepper.Width));
            Assert.Equal(Math.Max(1, auto), silo.SilosStepper.Value);

            silo.SilosStepper.Value = 3;
            rig.Settle();
            Assert.Equal(3, rig.Domain.DesiredSetValue);
            Assert.Equal(3, rig.Count.FixedSilos);
        }

        [AvaloniaFact]
        public void SiloInspector_Silos_AConflictShowsTheErrorNoticeAndTheOverBy() {
            using var rig = Rig.Open();
            rig.LoadTwo();
            rig.Settle();
            rig.Select();
            SiloGroups silo = rig.Silo;
            Assert.False(silo.Conflict.IsVisible);

            silo.ModeSegmented.SelectedIndex = 1;
            rig.Pump();
            silo.SilosStepper.Value = 1;
            foreach (NodeLink link in rig.Domain.InputLinks)
                link.ThroughputPerSec = rig.Domain.ItemsPerRocket(link.Item) * 5 / rig.Domain.CycleSeconds;
            rig.Settle();

            SiloCount count = rig.Count;
            Assert.True(count.IsOverConstrained);
            Assert.True(silo.Conflict.IsVisible);
            Assert.Equal(NoticeTone.Error, silo.Conflict.Tone);
            double perSilo = 60 / count.CycleSeconds;
            Assert.Equal($"One silo launches {NetworkText.Rockets(perSilo)}, but the cargo needs {Num(count.WantedRocketsPerMinute)}. Raise the silos or set them to Auto.", silo.Conflict.Text);
            Assert.Equal($"Over by {NetworkText.Silos(count.OverBy)}.", silo.NeedsRow.Note);
        }

        [AvaloniaFact]
        public void SiloInspector_Version2_LaunchAndSilosHoldTheNoDataPanels() {
            using var rig = Rig.Open(hasData: false);
            rig.LoadTwo();
            rig.Settle();
            rig.Select();
            SiloGroups silo = rig.Silo;
            string preset = rig.Cache.PresetName!;
            string sentence = $"“{preset}” was made by an older version of Foreman. Update it from Factorio in Settings > Presets to count silos.";

            Assert.True(silo.LaunchNoData.IsEffectivelyVisible);
            Assert.True(silo.SilosNoData.IsEffectivelyVisible);
            Assert.Equal("No rocket data in this preset", silo.LaunchNoData.Headline);
            Assert.Equal(sentence, silo.LaunchNoData.Sentence);
            Assert.Equal("No rocket data in this preset", silo.SilosNoData.Headline);
            Assert.Equal(sentence, silo.SilosNoData.Sentence);
            Assert.True(silo.LaunchNoData.ForceCompact);
            Assert.False(silo.LaunchBody.IsVisible);
            Assert.False(silo.SilosBody.IsVisible);
            Assert.Equal(["Recipe", "Cargo", "Launch", "Silos", "Assembler"], rig.Groups().Take(5));
            Assert.Equal("Open Presets…", OpenPresets(silo.LaunchNoData).Content);

            int opened = 0;
            rig.Window.Inspector.OpenPresetsRequested += (_, _) => opened++;
            OpenPresets(silo.SilosNoData).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Assert.Equal(1, opened);
        }

        [AvaloniaFact]
        public void SiloInspector_Version2_NoCargoKeepsTheRecipeGroups() {
            using var rig = Rig.Open(hasData: false);
            rig.Settle();
            rig.Select();

            Assert.Equal(["Recipe", "Cargo", "Rate", "Assembler"], rig.Groups().Take(4));
            Assert.False(rig.Silo.LaunchNoData.IsEffectivelyVisible);
            Assert.False(rig.Silo.SilosNoData.IsEffectivelyVisible);
        }

        [AvaloniaFact]
        public void SiloInspector_Inserters_CoverOnlyThePartIngredients() {
            using var rig = Rig.Open();
            rig.LoadTwo();
            rig.Settle();
            rig.Select();

            IReadOnlyList<ItemQualityPair> cargo = rig.Domain.CargoItems;
            Assert.All(rig.View.InserterRows, r => Assert.DoesNotContain(r.ViewModel.Item, cargo));
            Assert.NotEmpty(rig.View.InserterRows);
        }

        [AvaloniaFact]
        public void Keyboard_SiloBody_ReturnOnAFocusedSiloFocusesTheFirstCargoControl() {
            using var rig = Rig.Open();
            rig.LoadTwo();
            rig.Settle();
            rig.Window.Activate();
            rig.Window.GraphCanvas.Focus(NavigationMethod.Tab);
            rig.Window.GraphCanvas.FocusNode(rig.Viewer.NodeElementDictionary[rig.Id]);

            CanvasKeys.KeyDownOnCanvas(rig.Window.GraphCanvas, Key.Return);
            rig.Pump();

            Assert.True(rig.Window.Inspector.IsVisible);
            Assert.Same(rig.Silo.CargoBlocks[0].RateMode, rig.Window.FocusManager!.GetFocusedElement());
        }

        [AvaloniaFact]
        public void Keyboard_SiloBody_WithoutCargoReturnFocusesTheInspector() {
            using var rig = Rig.Open();
            rig.Settle();
            rig.Window.Activate();
            rig.Window.GraphCanvas.Focus(NavigationMethod.Tab);
            rig.Window.GraphCanvas.FocusNode(rig.Viewer.NodeElementDictionary[rig.Id]);

            CanvasKeys.KeyDownOnCanvas(rig.Window.GraphCanvas, Key.Return);
            rig.Pump();

            Assert.True(rig.Window.Inspector.IsVisible);
            Assert.NotNull(rig.Window.FocusManager!.GetFocusedElement());
            Assert.True(rig.View.IsVisualAncestorOf((Avalonia.Visual)rig.Window.FocusManager.GetFocusedElement()!) || rig.Window.Inspector.IsVisualAncestorOf((Avalonia.Visual)rig.Window.FocusManager.GetFocusedElement()!));
        }

        [AvaloniaFact]
        public void Keyboard_SiloBody_TabOrderRunsRateStepperLaunchTimeModeSilos() {
            using var rig = Rig.Open();
            rig.LoadTwo();
            rig.Settle();
            rig.Select();
            SiloGroups silo = rig.Silo;
            SiloCargoBlock first = silo.CargoBlocks[0], second = silo.CargoBlocks[1];

            Assert.Equal(["Rate 1", "Rate 2", "Launch time", "Mode"], TabStops(rig, [
                ("Rate 1", first.RateMode), ("Stepper 1", first.RateStepper), ("Rate 2", second.RateMode), ("Stepper 2", second.RateStepper),
                ("Launch time", silo.LaunchTime.Stepper), ("Mode", silo.ModeSegmented), ("Silos", silo.SilosStepper)]));

            first.RateMode.SelectedIndex = 1;
            silo.ModeSegmented.SelectedIndex = 1;
            rig.Pump();
            Assert.Equal(["Rate 1", "Stepper 1", "Rate 2", "Launch time", "Mode", "Silos"], TabStops(rig, [
                ("Rate 1", first.RateMode), ("Stepper 1", first.RateStepper), ("Rate 2", second.RateMode), ("Stepper 2", second.RateStepper),
                ("Launch time", silo.LaunchTime.Stepper), ("Mode", silo.ModeSegmented), ("Silos", silo.SilosStepper)]));
        }

        private static string[] TabStops(Rig rig, (string Name, Control Landmark)[] landmarks) {
            var order = new List<string>();
            foreach (InputElement stop in rig.View.GetVisualDescendants().OfType<InputElement>().Where(c => c.Focusable && KeyboardNavigation.GetIsTabStop(c) && c.IsEffectivelyEnabled && c.IsEffectivelyVisible)) {
                string? name = landmarks.FirstOrDefault(l => ReferenceEquals(l.Landmark, stop) || l.Landmark.IsVisualAncestorOf(stop)).Name;
                if (name is not null && !order.Contains(name))
                    order.Add(name);
            }
            return [.. order];
        }

        [AvaloniaFact]
        public void VoiceOver_SiloBody_NamesTheControlsAndFigures() {
            using var rig = Rig.Open();
            rig.LoadTwo();
            rig.Settle();
            rig.Select();
            SiloGroups silo = rig.Silo;
            SiloCargoBlock block = silo.CargoBlocks[0];
            ItemQualityPair item = rig.Domain.CargoItems[0];
            double lift = rig.Graph.NetworkFigures.RocketLiftWeight!.Value;
            double weight = ((IItem)item.Item!).Weight;
            SiloCount count = rig.Count;

            Assert.Equal($"Cargo, {item.FriendlyName}", AutomationProperties.GetName(block));
            Assert.Equal($"Rate for {item.FriendlyName}", AutomationProperties.GetName(block.RateMode));
            Assert.Equal($"Per rocket, {rig.Domain.ItemsPerRocket(item)}. {NetworkText.SpokenWeight(weight)} each. A rocket lifts {NetworkText.SpokenWeight(lift)}.", block.PerRocketRow.SpokenLabel);
            Assert.Equal($"Rockets, {Num(count.RocketsPerMinute)} per minute", silo.RocketsRow.SpokenLabel);
            Assert.Equal("Cycle", AutomationProperties.GetName(silo.Cycle));
            Assert.Equal($"Craft parts, {NetworkText.SpokenSeconds(count.CraftSeconds)}", AutomationProperties.GetName(silo.Cycle.Rows[0]));
            Assert.Equal("Launch time", AutomationProperties.GetName(silo.LaunchTime.Stepper));
            Assert.Equal("Silo count", AutomationProperties.GetName(silo.ModeSegmented));
        }
    }
}
