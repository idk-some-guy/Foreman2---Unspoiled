using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using Foreman.Graph;
using Foreman.Mac.Kit.Composites;
using Foreman.Mac.Kit.Controls;
using Foreman.Mac.ViewModels;
using Foreman.Mac.Views.Networks;
using Foreman.Models;
using Foreman.Models.Networks;
using Foreman.Models.Nodes;
using Foreman.Mac.UiTests.support;
using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;

namespace Foreman.Mac.UiTests.Inspector {
    public class NetworkInspectorTests {
        private static void Press(Control target, Key key, KeyModifiers modifiers = KeyModifiers.None) =>
            target.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = key, KeyModifiers = modifiers });

        private static TextBox ValueBox(Stepper stepper) => stepper.GetVisualDescendants().OfType<TextBox>().Single(t => t.Name == "PART_ValueBox");

        private static string[] Headers(NetworkSegmentView body) => [.. body.GetVisualDescendants().OfType<InspectorGroup>().Where(g => g.IsEffectivelyVisible).Select(g => (string)g.Header!)];

        [AvaloniaFact]
        public void Layout_TrainGroupsFollowTheirOrder_AndStepperRangesMatch() {
            using var rig = NetworkInspectorRig.Open();
            Network network = rig.Train();
            rig.Show(network);

            Assert.Equal(["Network", "Train layout", "Trains", "Nodes"], Headers(rig.Body));
            Assert.Equal(108, rig.Body.NameRow.GetVisualDescendants().OfType<Grid>().First().ColumnDefinitions[0].Width.Value);
            Assert.Equal("Round trip", rig.Body.FigureRow.Label);
            Assert.Equal(1, rig.Body.FigureStepper.Minimum);
            Assert.Equal(3600, rig.Body.FigureStepper.Maximum);
            Assert.Equal(10, rig.Body.FigureStepper.Increment);
            Assert.Equal(1, rig.Body.FigureStepper.Decimals);
            Assert.Equal("s", rig.Body.FigureStepper.Unit);
            Assert.Equal(88, rig.Body.FigureStepper.Width);
            Assert.Equal("Not set", rig.Body.FigureStepper.Placeholder);
            Assert.Equal((1d, 20d, 56d), (rig.Body.LocomotivesStepper.Minimum, rig.Body.LocomotivesStepper.Maximum, rig.Body.LocomotivesStepper.Width));
            Assert.Equal((1d, 50d, 56d), (rig.Body.WagonsStepper.Minimum, rig.Body.WagonsStepper.Maximum, rig.Body.WagonsStepper.Width));
            Assert.Equal(("Train layout", true), ((string)rig.Body.LayoutGroup.Header!, rig.Body.LayoutGroup.IsEffectivelyVisible));
        }

        [AvaloniaFact]
        public void Layout_BotGroupsHideTheTrainLayout_AndUseTheDistanceRange() {
            using var rig = NetworkInspectorRig.Open();
            Network network = rig.Bots(distance: null);
            rig.Show(network);

            Assert.Equal(["Network", "Robots", "Nodes"], Headers(rig.Body));
            Assert.Equal("Distance", rig.Body.FigureRow.Label);
            Assert.Equal(10000, rig.Body.FigureStepper.Maximum);
            Assert.Equal(0, rig.Body.FigureStepper.Decimals);
            Assert.Equal("tiles", rig.Body.FigureStepper.Unit);
            Assert.Equal("Robots", rig.Body.CountGroup.Header);
            Assert.Equal("Average one-way flight from pick-up to drop-off. You type it; Foreman doesn’t place roboports.", rig.Body.FigureRow.Note);
        }

        [AvaloniaFact]
        public void Layout_TrainFigureNoteAndNullPlaceholder() {
            using var rig = NetworkInspectorRig.Open();
            Network network = rig.Train(roundTrip: null);
            rig.Show(network);

            Assert.Equal("Time a train takes to leave a station and come back. You type it; Foreman doesn’t path trains.", rig.Body.FigureRow.Note);
            Assert.True(rig.Body.FigureStepper.IsEmpty);
            Assert.Equal("Not set", rig.Body.FigureStepper.Placeholder);
            Assert.False(rig.Body.ModeSegmented.IsEnabled);
        }

        [AvaloniaFact]
        public void Layout_TypingAndClearingTheFigureWritesTheNetwork() {
            using var rig = NetworkInspectorRig.Open();
            Network network = rig.Train(roundTrip: null);
            rig.Show(network);

            TextBox box = ValueBox(rig.Body.FigureStepper);
            box.Text = "240";
            Press(box, Key.Enter);
            Assert.Equal(240, network.RoundTripSeconds);
            Assert.True(rig.Body.ModeSegmented.IsEnabled);

            box.Text = "";
            Press(box, Key.Enter);
            Assert.Null(network.RoundTripSeconds);
            Assert.True(rig.Body.FigureStepper.IsEmpty);
            Assert.False(rig.Body.ModeSegmented.IsEnabled);
        }

        [AvaloniaFact]
        public void Layout_FixedStartsAtTheAutoCount_AndAutoClearsIt() {
            using var rig = NetworkInspectorRig.Open();
            Network network = rig.Train();
            NodeId node = rig.Node(network);
            rig.Load(node, "iron-plate", 100);
            rig.Unload(node, "iron-plate", 100);
            rig.Settle();
            rig.Show(network);
            int auto = rig.Graph.NetworkCounts.For(network)!.Trains!.Value;
            Assert.True(auto >= 1);
            Assert.False(rig.Body.FixedRow.IsEffectivelyVisible);

            rig.Body.ModeSegmented.SelectedIndex = 1;
            rig.Pump();

            Assert.Equal(auto, network.FixedTrains);
            Assert.True(rig.Body.FixedRow.IsEffectivelyVisible);
            Assert.Equal(auto, rig.Body.FixedStepper.Value);
            Assert.Equal("Trains", rig.Body.FixedRow.Label);
            Assert.Equal((1d, 999d, 56d), (rig.Body.FixedStepper.Minimum, rig.Body.FixedStepper.Maximum, rig.Body.FixedStepper.Width));

            rig.Body.ModeSegmented.SelectedIndex = 0;
            rig.Pump();
            Assert.Null(network.FixedTrains);
            Assert.False(rig.Body.FixedRow.IsEffectivelyVisible);
        }

        [AvaloniaFact]
        public void Layout_StripShowsOneFilledAndFourOutlinedBlocks_WithItsNote() {
            using var rig = NetworkInspectorRig.Open();
            Network network = rig.Train();
            NodeId node = rig.Node(network);
            rig.Load(node, "iron-plate", 10);
            rig.Settle();
            rig.Show(network);

            Border[] blocks = [.. rig.Body.LayoutStrip.Children.OfType<Border>()];
            Assert.Equal(["locomotive", "wagon", "wagon", "wagon", "wagon"], blocks.Select(b => (string)b.Tag!));
            Assert.All(blocks, b => Assert.Equal((12d, 8d), (b.Width, b.Height)));
            Assert.Equal(new Avalonia.CornerRadius(4, 2, 2, 2), blocks[0].CornerRadius);
            Assert.NotNull(blocks[0].Background);
            Assert.Equal(new Avalonia.Thickness(1), blocks[1].BorderThickness);
            Assert.Equal("1–4", rig.Body.LayoutText.Text);
            Assert.Equal("Each train carries 160 stacks in 4 cargo wagons.", rig.Body.LayoutRow.Note);
            Assert.Equal("Layout, 1 locomotive and 4 wagons", rig.Body.LayoutRow.SpokenLabel);
        }

        [AvaloniaFact]
        public void Layout_StripCapsAtEightBlocksThenShowsAnEllipsis() {
            using var rig = NetworkInspectorRig.Open();
            Network network = rig.Train();
            rig.Viewer.Session.Editor.SetNetworkLayout(network.Id, 2, 12);
            rig.Show(network);

            Assert.Equal(8, rig.Body.LayoutStrip.Children.OfType<Border>().Count());
            Assert.Equal(2, rig.Body.LayoutStrip.Children.OfType<Border>().Count(b => (string)b.Tag! == "locomotive"));
            Assert.Equal("…", ((TextBlock)rig.Body.LayoutStrip.Children.Last()).Text);
            Assert.Equal("2–12", rig.Body.LayoutText.Text);
        }

        [AvaloniaFact]
        public void Layout_EditingLocomotivesAndWagonsWritesTheNetwork() {
            using var rig = NetworkInspectorRig.Open();
            Network network = rig.Train();
            rig.Show(network);

            rig.Body.LocomotivesStepper.Value = 2;
            rig.Body.WagonsStepper.Value = 6;

            Assert.Equal((2, 6), (network.Locomotives, network.Wagons));
            Assert.Equal("2–6", rig.Body.LayoutText.Text);
        }

        [AvaloniaFact]
        public void Layout_FluidSentenceFollowsAFluidOnTheNetwork() {
            using var rig = NetworkInspectorRig.Open();
            Network network = rig.Train();
            NodeId node = rig.Node(network);
            rig.Load(node, "water", 10);
            rig.Settle();
            rig.Show(network);

            Assert.Equal("Each train carries 160 stacks in 4 cargo wagons. Fluid trains carry 200,000 in 4 fluid wagons.", rig.Body.LayoutRow.Note);
        }

        [AvaloniaFact]
        public void Conflict_TrainsExplainTheCapAndMarkNeedsAsAnError() {
            using var rig = NetworkInspectorRig.Open();
            Network network = rig.Train();
            NodeId node = rig.Node(network);
            rig.Load(node, "iron-plate", 100);
            rig.Unload(node, "iron-plate", 100);
            rig.Settle();
            rig.Viewer.Session.Editor.SetNetworkFixed(network.Id, 1);
            rig.Settle();
            rig.Show(network);

            NetworkCount count = rig.Graph.NetworkCounts.For(network)!;
            Assert.True(count.IsOverConstrained);
            Assert.True(rig.Body.ConflictBlock.IsEffectivelyVisible);
            Assert.Equal(NoticeTone.Error, rig.Body.ConflictBlock.Tone);
            Assert.Equal($"One train carries {NetworkText.WagonLoads(count.CapacityLoadsPerMinute!.Value)}, but this network moves {NetworkText.LoadsNumber(count.WagonLoadsPerMinute)}. Raise the trains or set them to Auto.", rig.Body.ConflictBlock.Text);
            Assert.Equal($"{count.Trains} trains", rig.Body.NeedsValue.Text);
            Assert.Equal(ResourceColor(rig.Body, "Foreman.Color.Error"), ForegroundOf(rig.Body.NeedsValue));
            Assert.Equal($"Over by {count.OverBy} train{(count.OverBy == 1 ? "" : "s")}.", rig.Body.NeedsRow.Note);
            Assert.Same(rig.Body.ConflictBlock, ((StackPanel)rig.Body.CountGroup.Content!).Children[0]);
        }

        [AvaloniaFact]
        public void Conflict_RobotsGiveTheirOwnSentence() {
            using var rig = NetworkInspectorRig.Open();
            Network network = rig.Bots(distance: 200);
            NodeId node = rig.Node(network);
            rig.Load(node, "iron-plate", 20);
            rig.Unload(node, "iron-plate", 20);
            rig.Settle();
            rig.Viewer.Session.Editor.SetNetworkFixed(network.Id, 1);
            rig.Settle();
            rig.Show(network);

            NetworkCount count = rig.Graph.NetworkCounts.For(network)!;
            Assert.True(count.IsOverConstrained);
            Assert.Equal($"1 robot moves {Foreman.Mac.Views.Logistics.LogisticsText.Rate(count.CapacityPerSec!.Value, ProductionGraph.RateUnit.Per1Sec)}, but this network moves {Foreman.Mac.Views.Logistics.LogisticsText.Rate(count.MovedPerSec, ProductionGraph.RateUnit.Per1Sec)}. Raise the robots or set them to Auto.", rig.Body.ConflictBlock.Text);
            Assert.Equal($"Over by {count.OverBy} robot{(count.OverBy == 1 ? "" : "s")}.", rig.Body.NeedsRow.Note);
        }

        private static Avalonia.Media.Color ResourceColor(Control control, string key) {
            Application.Current!.TryGetResource(key, control.ActualThemeVariant, out object? value);
            return value switch {
                Avalonia.Media.Color color => color,
                Avalonia.Media.ISolidColorBrush brush => brush.Color,
                _ => throw new InvalidOperationException(key),
            };
        }

        private static Avalonia.Media.Color ForegroundOf(TextBlock text) => ((Avalonia.Media.ISolidColorBrush)text.Foreground!).Color;

        [AvaloniaFact]
        public void States_BeforeTheFirstSolve_NeedsIsADashWithItsNote() {
            using var rig = NetworkInspectorRig.Open();
            Network network = rig.Train();
            NodeId node = rig.Node(network);
            rig.Load(node, "iron-plate", 10);
            rig.Graph.RecomputeLogistics();
            rig.Show(network);

            Assert.Equal("—", rig.Body.NeedsValue.Text);
            Assert.Equal("Counts show once a solve works.", rig.Body.NeedsRow.Note);
        }

        [AvaloniaFact]
        public void States_AfterAFailedSolve_ValuesAreItalicSecondaryWithTheStaleNote() {
            using var rig = NetworkInspectorRig.Open();
            Network network = rig.Train();
            NodeId node = rig.Node(network);
            rig.Load(node, "iron-plate", 10);
            rig.Settle();
            foreach (BaseNode member in rig.Graph.Nodes)
                member.SolveState = NodeSolveState.Stale;
            rig.Graph.RecomputeLogistics();
            rig.Show(network);

            Assert.Equal(Avalonia.Media.FontStyle.Italic, rig.Body.NeedsValue.FontStyle);
            Assert.Equal(ResourceColor(rig.Body, "Foreman.Color.TextSecondary"), ForegroundOf(rig.Body.NeedsValue));
            Assert.Equal("These counts are from the last solve that worked.", rig.Body.NeedsRow.Note);
        }

        [AvaloniaFact]
        public void States_ANullFigureAsksForTheFigure() {
            using var rig = NetworkInspectorRig.Open();
            Network trains = rig.Train(roundTrip: null);
            Network bots = rig.Bots(distance: null);
            NodeId node = rig.Node(trains);
            rig.Load(node, "iron-plate", 10);
            rig.Settle();

            rig.Show(trains);
            Assert.Equal("—", rig.Body.NeedsValue.Text);
            Assert.Equal("Type a round trip to count trains. Wagon loads and stations count without it.", rig.Body.NeedsRow.Note);

            rig.Show(bots);
            Assert.Equal("Type a distance to count robots.", rig.Body.NeedsRow.Note);
        }

        [AvaloniaFact]
        public void States_RobotsShowTheirTripAndRoboports() {
            using var rig = NetworkInspectorRig.Open();
            Network network = rig.Bots(distance: 100);
            NodeId node = rig.Node(network);
            rig.Load(node, "iron-plate", 5);
            rig.Unload(node, "iron-plate", 5);
            rig.Settle();
            rig.Show(network);

            NetworkCount count = rig.Graph.NetworkCounts.For(network)!;
            Assert.Equal($"{count.Robots} robots", rig.Body.NeedsValue.Text);
            Assert.Equal($"{Foreman.Mac.Views.Networks.NetworkText.Seconds(count.FlightSeconds!.Value)} round trip at 0.05 tiles/s, plus {Foreman.Mac.Views.Networks.NetworkText.Seconds(count.ChargeSeconds!.Value)} charging. Each robot carries 1 item.", rig.Body.NeedsRow.Note);
            Assert.True(rig.Body.RoboportsRow.IsEffectivelyVisible);
            Assert.Equal(NetworkText.Roboports(count.Roboports!.Value), rig.Body.RoboportsValue.Text);
            Assert.Equal($"Each trip uses {NetworkText.Energy(count.EnergyPerTrip!.Value)}. A roboport charges 4 robots at 1 MW each.", rig.Body.RoboportsRow.Note);
        }

        [AvaloniaFact]
        public void States_APresetWithoutNetworkDataReplacesTheCountGroupWithAPanel() {
            using var rig = NetworkInspectorRig.Open(withData: false);
            Network network = rig.Train();
            rig.Show(network);

            Assert.True(rig.Body.NoDataPanel.IsVisible);
            Assert.Equal("No train data in this preset", rig.Body.NoDataPanel.Headline);
            Assert.Equal($"“{rig.Cache.PresetName}” was made by an older version of Foreman. Update it from Factorio in Settings > Presets to count trains.", rig.Body.NoDataPanel.Sentence);
            Button open = Assert.Single(rig.Body.NoDataPanel.Buttons!.Items.OfType<Button>());
            Assert.Equal("Open Presets…", open.Content);
            Assert.False(rig.Body.NeedsRow.IsEffectivelyVisible);
            Assert.False(rig.Body.ModeRow.IsEffectivelyVisible);
            Assert.True(rig.Body.NameBox.IsEffectivelyVisible);
            Assert.True(rig.Body.LocomotivesStepper.IsEffectivelyEnabled);

            Network bots = rig.Bots();
            rig.Show(bots);
            Assert.Equal("No bot data in this preset", rig.Body.NoDataPanel.Headline);
            Assert.EndsWith("to count robots.", rig.Body.NoDataPanel.Sentence);
        }

        [AvaloniaFact]
        public void States_OpenPresetsRaisesTheRequest() {
            using var rig = NetworkInspectorRig.Open(withData: false);
            rig.Show(rig.Train());
            int requests = 0;
            rig.Window.Inspector.OpenPresetsRequested += (_, _) => requests++;

            rig.Body.NoDataPanel.Buttons!.Items.OfType<Button>().Single().RaiseEvent(new RoutedEventArgs(Button.ClickEvent));

            Assert.Equal(1, requests);
        }

        [AvaloniaFact]
        public void Name_ReturnRenamesTheNetwork_AndTheIdentityFollows() {
            using var rig = NetworkInspectorRig.Open();
            Network network = rig.Train();
            rig.Show(network);

            rig.Body.NameBox.Text = "Iron line";
            Press(rig.Body.NameBox, Key.Enter);
            rig.Pump();

            Assert.Equal("Iron line", network.Name);
            Assert.Equal("Iron line", rig.Window.Inspector.FindControl<TextBlock>("IdentityName")!.Text);
        }

        [AvaloniaFact]
        public void Name_ADuplicateShowsItsErrorAndDoesNotCommit() {
            using var rig = NetworkInspectorRig.Open();
            rig.Train("Iron line");
            Network other = rig.Train("Copper line");
            rig.Bots("Plates");
            rig.Show(other);

            rig.Body.NameBox.Text = "Iron line";
            Press(rig.Body.NameBox, Key.Enter);

            Assert.Equal("Copper line", other.Name);
            Assert.Equal("Another train network is called Iron line.", rig.Body.NameRow.Error);

            rig.Body.NameBox.Text = "Plates";
            Press(rig.Body.NameBox, Key.Enter);
            Assert.Equal("Plates", other.Name);
            Assert.Null(rig.Body.NameRow.Error);

            Network bots = rig.Bots("Air");
            rig.Show(bots);
            rig.Body.NameBox.Text = "Plates";
            Press(rig.Body.NameBox, Key.Enter);
            Assert.Equal("Another bot network is called Plates.", rig.Body.NameRow.Error);
        }

        [AvaloniaFact]
        public void Name_EmptyAndEscapeRestoreTheOldName() {
            using var rig = NetworkInspectorRig.Open();
            Network network = rig.Train("Iron line");
            rig.Show(network);

            rig.Body.NameBox.Text = "   ";
            Press(rig.Body.NameBox, Key.Enter);
            Assert.Equal("Iron line", network.Name);
            Assert.Equal("Iron line", rig.Body.NameBox.Text);

            rig.Body.NameBox.Text = "Something else";
            Press(rig.Body.NameBox, Key.Escape);
            Assert.Equal("Iron line", network.Name);
            Assert.Equal("Iron line", rig.Body.NameBox.Text);
            Assert.True(rig.Vm.HasNetwork);
        }

        [AvaloniaFact]
        public void Name_LosingFocusCommits() {
            using var rig = NetworkInspectorRig.Open();
            Network network = rig.Train("Iron line");
            rig.Show(network);

            rig.Body.NameBox.Focus();
            rig.Body.NameBox.Text = "Copper line";
            rig.Body.LocomotivesStepper.GetVisualDescendants().OfType<TextBox>().First().Focus();
            rig.Pump();

            Assert.Equal("Copper line", network.Name);
        }

        [AvaloniaFact]
        public void Nodes_RowsReadLoadsAndUnloads_WithStationsAndTheShortGlyph() {
            using var rig = NetworkInspectorRig.Open();
            Network network = rig.Train();
            NodeId first = rig.Node(network);
            rig.Load(first, "iron-plate", 10);
            NodeId third = rig.Node(network);
            rig.Load(third, "copper-plate", 4);
            NodeId second = rig.Node(network);
            rig.Unload(second, "iron-plate", 5);
            rig.Unload(second, "copper-plate", 4);
            rig.Unload(third, "iron-plate", 1);
            rig.Node(network);
            rig.Settle();
            rig.Show(network);

            string[] texts = [.. rig.Body.NodesList.Items.OfType<ListBoxItem>().Select(i => ((NetworkNodeRow)i.Tag!).Text)];
            Assert.Equal(["Loads Iron plate", "Loads Copper plate, unloads Iron plate", "Unloads Iron plate and Copper plate", "No items yet"], texts);
            Assert.Equal(28, rig.Body.NodesList.Items.OfType<ListBoxItem>().First().Height);
            string?[] stations = [.. rig.Body.NodesList.Items.OfType<ListBoxItem>().Select(i => ((NetworkNodeRow)i.Tag!).Stations)];
            Assert.Equal(NetworkText.Stations(rig.Graph.NetworkCounts.For(rig.Domain(first))!.Stations), stations[0]);
            Assert.Null(stations[3]);
            Assert.True(rig.Body.NodesEmpty.IsVisible == false);
        }

        [AvaloniaFact]
        public void Nodes_AShortNodeShowsTheErrorGlyph() {
            using var rig = NetworkInspectorRig.Open();
            Network network = rig.Train();
            NodeId puller = rig.Node(network);
            rig.Load(rig.Node(network), "iron-plate", 1);
            rig.Unload(puller, "iron-plate", 1);
            rig.Settle();
            BaseNodeController controller = rig.Viewer.Session.Editor.RequestNodeController(rig.Viewer.Session.View.Links.Single(l => l.SupplierId == puller).ConsumerId)!;
            controller.SetRateType(RateType.Manual);
            controller.SetDesiredSetValue(5);
            rig.Settle();
            rig.Show(network);

            ListBoxItem item = rig.Body.NodesList.Items.OfType<ListBoxItem>().First();
            NetworkNodeRow row = Assert.IsType<NetworkNodeRow>(item.Tag);
            Assert.True(row.IsShort);
            Assert.NotNull(item.GetVisualDescendants().OfType<Avalonia.Controls.Shapes.Path>().FirstOrDefault(p => p.Name == "NodeShort"));
            Assert.EndsWith(", short", row.Spoken);
        }

        [AvaloniaFact]
        public void Nodes_ClickingARowRequestsItsNode() {
            using var rig = NetworkInspectorRig.Open();
            Network network = rig.Train();
            NodeId node = rig.Node(network);
            rig.Load(node, "iron-plate", 10);
            rig.Settle();
            rig.Show(network);
            var requested = new List<NodeId>();
            rig.Window.Inspector.ShowNodeRequested += (_, id) => requested.Add(id);

            ListBoxItem row = rig.Body.NodesList.Items.OfType<ListBoxItem>().Single();
            row.BringIntoView();
            rig.Pump();
            RealClick.On(row);

            Assert.Equal([node], requested);
        }

        [AvaloniaFact]
        public void Nodes_ReturnOnTheSelectedRowSelectsTheNodeOnTheCanvas() {
            using var rig = NetworkInspectorRig.Open();
            Network network = rig.Train();
            NodeId node = rig.Node(network);
            rig.Load(node, "iron-plate", 10);
            rig.Settle();
            rig.Show(network);

            rig.Body.NodesList.SelectedIndex = 0;
            Press(rig.Body.NodesList, Key.Enter);
            rig.Pump();

            Assert.Equal(node, Assert.Single(rig.Viewer.SelectedNodes).ViewModel.Id);
            Assert.Equal(InspectorSegment.NetworkNode, rig.Vm.Segment);
            Assert.False(rig.Vm.HasNetwork);
        }

        [AvaloniaFact]
        public void Nodes_AnEmptyNetworkShowsItsCaption() {
            using var rig = NetworkInspectorRig.Open();
            rig.Show(rig.Train());

            Assert.True(rig.Body.NodesEmpty.IsEffectivelyVisible);
            Assert.Equal("No nodes on this network. Add one with Add… on the canvas.", rig.Body.NodesEmpty.Text);
            Assert.False(rig.Body.NodesList.IsVisible);
        }

        [AvaloniaFact]
        public void Identity_ShowsKindAndNodeCount_AndTheBackButtonOnlyFromTheList() {
            using var rig = NetworkInspectorRig.Open();
            Network network = rig.Train("Iron line");
            rig.Node(network);
            rig.Node(network);
            rig.Show(network, fromList: true);
            var subtitle = rig.Window.Inspector.FindControl<TextBlock>("IdentitySubtitle")!;

            Assert.Equal("Iron line", rig.Window.Inspector.FindControl<TextBlock>("IdentityName")!.Text);
            Assert.Equal("Train network · 2 nodes", subtitle.Text);
            Assert.True(rig.Window.Inspector.NetworksBackButton.IsEffectivelyVisible);
            Assert.Equal("Back to the networks list", AutomationProperties.GetHelpText(rig.Window.Inspector.NetworksBackButton));

            rig.Show(network, fromList: false);
            Assert.False(rig.Window.Inspector.NetworksBackButton.IsEffectivelyVisible);

            Network empty = rig.Bots("Air");
            rig.Show(empty);
            Assert.Equal("Bot network · No nodes", subtitle.Text);
            rig.Node(empty);
            rig.Pump();
            Assert.Equal("Bot network · 1 node", subtitle.Text);
        }

        [AvaloniaFact]
        public void ShowNetwork_FromTheCanvasOpensTheBodyWithoutAList() {
            using var rig = NetworkInspectorRig.Open();
            Network network = rig.Train();
            NodeId node = rig.Node(network);
            rig.Viewer.SetSelection([rig.Viewer.NodeElementDictionary[node]]);
            rig.Pump();

            rig.Viewer.Context.ShowNetworkRequested!(network);
            rig.Pump();

            Assert.Same(network, rig.Vm.OpenedNetwork);
            Assert.False(rig.Vm.OpenedFromList);
            Assert.Equal(InspectorSegment.Network, rig.Vm.Segment);
            Assert.True(rig.Body.IsEffectivelyVisible);
        }

        [AvaloniaFact]
        public void Keyboard_CommandUpAndEscapeReturnToTheList_FromAListOpenedBody() {
            using var rig = NetworkInspectorRig.Open();
            Network network = rig.Train();
            rig.Show(network);

            Press(rig.Body.NameBox, Key.Up, Foreman.Mac.PlatformModifiers.Primary);
            rig.Pump();
            Assert.False(rig.Vm.HasNetwork);
            Assert.True(rig.List.IsEffectivelyVisible);
            Assert.Same(network, rig.List.SelectedNetwork);

            rig.Show(network);
            Press(rig.Body.LocomotivesStepper, Key.Escape);
            rig.Pump();
            Assert.False(rig.Vm.HasNetwork);
        }

        [AvaloniaFact]
        public void Selection_ClearingItClosesABodyOpenedFromTheCanvas() {
            using var rig = NetworkInspectorRig.Open();
            Network network = rig.Train();
            NodeId node = rig.Node(network);
            rig.Viewer.SetSelection([rig.Viewer.NodeElementDictionary[node]]);
            rig.Pump();
            rig.Vm.OpenNetwork(network, fromList: false);
            rig.Pump();
            Assert.True(rig.Vm.HasNetwork);

            rig.Viewer.ClearSelection();
            rig.Pump();

            Assert.False(rig.Vm.HasNetwork);
            Assert.True(rig.Vm.ShowsNetworksList);
            Assert.False(rig.Vm.IsVisible);
        }

        [AvaloniaFact]
        public void Selection_ClearingItKeepsABodyOpenedFromTheList() {
            using var rig = NetworkInspectorRig.Open();
            Network network = rig.Train();
            rig.Show(network, fromList: true);

            rig.Viewer.ClearSelection();
            rig.Pump();

            Assert.True(rig.Vm.HasNetwork);
        }

        [AvaloniaFact]
        public void Name_ARefreshKeepsTheTextBeingTyped() {
            using var rig = NetworkInspectorRig.Open();
            Network network = rig.Train("Iron line");
            rig.Show(network);

            rig.Body.NameBox.Focus();
            rig.Body.NameBox.Text = "Iron li";
            rig.Graph.RecomputeLogistics();
            rig.Pump();

            Assert.Equal("Iron li", rig.Body.NameBox.Text);
            Assert.Equal("Iron line", network.Name);
        }

        [AvaloniaFact]
        public void Name_AnUnfocusedBoxFollowsARename() {
            using var rig = NetworkInspectorRig.Open();
            Network network = rig.Train("Iron line");
            rig.Show(network);

            rig.Viewer.Session.Editor.RenameNetwork(network.Id, "Copper line");
            rig.Pump();

            Assert.Equal("Copper line", rig.Body.NameBox.Text);
        }

        [AvaloniaFact]
        public void Figure_CommittingIntoAnEmptyStepperWritesOnce() {
            using var rig = NetworkInspectorRig.Open();
            Network network = rig.Train(roundTrip: null);
            rig.Show(network);
            var written = new List<double?>();
            rig.Graph.NetworksChanged += (_, _) => written.Add(network.RoundTripSeconds);

            TextBox box = ValueBox(rig.Body.FigureStepper);
            box.Text = "240";
            Press(box, Key.Enter);
            rig.Pump();

            Assert.Equal(240, network.RoundTripSeconds);
            Assert.Equal(240, Assert.Single(written));
        }

        [AvaloniaFact]
        public void Figure_TypingTheSameValueAsTheLeftoverStillCommits() {
            using var rig = NetworkInspectorRig.Open();
            Network network = rig.Train(roundTrip: 240);
            rig.Show(network);
            rig.Viewer.Session.Editor.SetNetworkFigure(network.Id, null);
            rig.Pump();

            TextBox box = ValueBox(rig.Body.FigureStepper);
            box.Text = "240";
            Press(box, Key.Enter);

            Assert.Equal(240, network.RoundTripSeconds);
        }

        [AvaloniaFact]
        public void Motion_OpeningTheBodyFromTheListCrossFades_AndReduceMotionIsInstant() {
            using var rig = NetworkInspectorRig.Open();
            Network network = rig.Train();
            rig.Vm.IsPinned = true;
            rig.Pump();
            ContentControl host = rig.Window.Inspector.FindControl<ContentControl>("SegmentHost")!;

            rig.Vm.OpenNetwork(network, fromList: true);

            Assert.Contains(host.Transitions!, t => t is Avalonia.Animation.DoubleTransition d && d.Property == Visual.OpacityProperty && d.Duration == Foreman.Mac.Kit.Motion.CrossFadeDuration);
            Assert.Equal(0, host.Opacity);

            rig.Vm.BackToList();
            rig.Pump();
            Foreman.Mac.Kit.Motion.ReduceMotion = true;
            try {
                rig.Vm.OpenNetwork(network, fromList: true);
                Assert.Equal(1, host.Opacity);
                Assert.True(host.Transitions is null || host.Transitions.Count == 0);
            } finally {
                Foreman.Mac.Kit.Motion.ReduceMotion = false;
            }
        }

        [AvaloniaFact]
        public void Motion_ReturningToTheListCrossFadesTheList() {
            using var rig = NetworkInspectorRig.Open();
            Network network = rig.Train();
            rig.Show(network);

            rig.Vm.BackToList();

            Assert.Equal(0, rig.Window.Inspector.NetworksListControl.Opacity);
            Assert.Contains(rig.Window.Inspector.NetworksListControl.Transitions!, t => t is Avalonia.Animation.DoubleTransition d && d.Duration == Foreman.Mac.Kit.Motion.CrossFadeDuration);
        }

        [AvaloniaFact]
        public void Motion_ACountChangeCrossFadesTheNeedsValue() {
            using var rig = NetworkInspectorRig.Open();
            Network network = rig.Train(roundTrip: 240);
            NodeId node = rig.Node(network);
            rig.Load(node, "iron-plate", 10);
            rig.Settle();
            rig.Show(network);
            string before = rig.Body.NeedsValue.Text!;

            rig.Viewer.Session.Editor.SetNetworkFigure(network.Id, 2400);
            rig.Settle();

            Assert.NotEqual(before, rig.Body.NeedsValue.Text);
            Assert.Contains(rig.Body.NeedsValue.Transitions!, t => t is Avalonia.Animation.DoubleTransition d && d.Duration == Foreman.Mac.Kit.Motion.TabLabelCrossFadeDuration);
        }

        [AvaloniaFact]
        public void States_TheNoDataPanelIsCompactAndLeftAligned() {
            using var rig = NetworkInspectorRig.Open(withData: false);
            Network network = rig.Train();
            rig.Show(network);

            Assert.True(rig.Body.NoDataPanel.ForceCompact);
            Assert.Equal(Avalonia.Layout.HorizontalAlignment.Left, rig.Body.NoDataPanel.HorizontalAlignment);
        }

        [AvaloniaFact]
        public void Keyboard_EscapeStaysPutWhenTheBodyCameFromTheCanvas() {
            using var rig = NetworkInspectorRig.Open();
            Network network = rig.Train();
            rig.Show(network, fromList: false);

            Press(rig.Body.NameBox, Key.Escape);

            Assert.True(rig.Vm.HasNetwork);
        }

        [AvaloniaFact]
        public void Keyboard_TabOrderFollowsTheDocument() {
            using var rig = NetworkInspectorRig.Open();
            Network network = rig.Train();
            NodeId node = rig.Node(network);
            rig.Load(node, "iron-plate", 10);
            rig.Settle();
            rig.Show(network);
            rig.Body.ModeSegmented.SelectedIndex = 1;
            rig.Pump();

            Control[] expected = [rig.Window.Inspector.NetworksBackButton, rig.Body.NameBox, rig.Body.FigureStepper, rig.Body.LocomotivesStepper, rig.Body.WagonsStepper, rig.Body.ModeSegmented, rig.Body.FixedStepper, rig.Body.NodesList];
            List<Visual> visuals = [.. rig.Window.Inspector.GetVisualDescendants()];
            int[] positions = [.. expected.Select(e => visuals.IndexOf(e))];
            Assert.All(positions, p => Assert.True(p >= 0));
            Assert.Equal(positions.OrderBy(p => p), positions);
        }

        [AvaloniaFact]
        public void VoiceOver_NamesFollowTheRulings() {
            using var rig = NetworkInspectorRig.Open();
            Network network = rig.Train("Iron line");
            NodeId node = rig.Node(network);
            rig.Load(node, "iron-plate", 100);
            rig.Unload(node, "iron-plate", 100);
            rig.Node(network);
            rig.Node(network);
            rig.Node(network);
            rig.Settle();
            rig.Show(network);
            NetworkCount count = rig.Graph.NetworkCounts.For(network)!;

            Assert.Equal("Network inspector", AutomationProperties.GetName(rig.Body.GetVisualDescendants().OfType<StackPanel>().First(p => p.Name == "NetworkSegment")));
            Assert.Equal("Iron line, train network, 4 nodes", AutomationProperties.GetName(rig.Window.Inspector.FindControl<Control>("IdentityRow")!));
            Assert.Equal("Name", AutomationProperties.GetName(rig.Body.NameBox));
            Assert.Equal("Round trip", AutomationProperties.GetName(rig.Body.FigureStepper));
            Assert.Equal("240 seconds", rig.Body.FigureStepper.PeerValue());
            Assert.Equal("Locomotives", AutomationProperties.GetName(rig.Body.LocomotivesStepper));
            Assert.Equal("Wagons", AutomationProperties.GetName(rig.Body.WagonsStepper));
            Assert.Equal("Layout, 1 locomotive and 4 wagons", rig.Body.LayoutRow.SpokenLabel);
            Assert.Equal("Train count", AutomationProperties.GetName(rig.Body.ModeSegmented));
            Assert.Equal($"Needs, {count.Trains} trains. {NetworkText.LoadsNumber(count.WagonLoadsPerMinute)} wagon loads per minute over a 240 second round trip.", rig.Body.NeedsRow.SpokenLabel);
            Assert.Equal("Nodes", AutomationProperties.GetName(rig.Body.NodesList));
            Assert.Equal("Loads Iron plate, unloads Iron plate, " + NetworkText.Stations(rig.Graph.NetworkCounts.For(rig.Domain(node))!.Stations), AutomationProperties.GetName(rig.Body.NodesList.Items.OfType<ListBoxItem>().First()));
            Assert.Equal("Networks", AutomationProperties.GetName(rig.Window.Inspector.NetworksBackButton));

            rig.Body.FigureStepper.IsEmpty = true;
            Assert.Equal("not set", rig.Body.FigureStepper.PeerValue());
        }

        [AvaloniaFact]
        public void VoiceOver_BotsNameTheirDistanceAndRoboports() {
            using var rig = NetworkInspectorRig.Open();
            Network network = rig.Bots("Air", distance: 60);
            NodeId node = rig.Node(network);
            rig.Load(node, "iron-plate", 5);
            rig.Settle();
            rig.Show(network);
            NetworkCount count = rig.Graph.NetworkCounts.For(network)!;

            Assert.Equal("Distance", AutomationProperties.GetName(rig.Body.FigureStepper));
            Assert.Equal("60 tiles", rig.Body.FigureStepper.PeerValue());
            Assert.Equal("Robot count", AutomationProperties.GetName(rig.Body.ModeSegmented));
            Assert.Equal($"Roboports, {count.Roboports}", rig.Body.RoboportsRow.SpokenLabel);
        }
    }

    internal static class StepperPeer {
        public static string? PeerValue(this Stepper stepper) {
            var peer = Avalonia.Automation.Peers.ControlAutomationPeer.CreatePeerForElement(stepper);
            return peer.GetProvider<Avalonia.Automation.Provider.IValueProvider>()!.Value;
        }
    }
}
