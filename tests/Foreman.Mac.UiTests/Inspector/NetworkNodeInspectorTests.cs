using Avalonia.Automation;
using Avalonia.Automation.Peers;
using Avalonia.Automation.Provider;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using Foreman.Graph;
using Foreman.Mac.Kit.Composites;
using Foreman.Mac.Kit.Controls;
using Foreman.Mac.UiTests.support;
using Foreman.Mac.ViewModels;
using Foreman.Mac.Views.Networks;
using Foreman.Models;
using Foreman.Models.Logistics;
using Foreman.Models.Networks;
using Foreman.Models.Nodes;
using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;

namespace Foreman.Mac.UiTests.Inspector {
    public class NetworkNodeInspectorTests {
        private const string PerWagonCap = "Twelve is the most that fit along a cargo wagon.";
        private const string Footnote = "Station counts are estimates. They assume inserters move between wagons and full or empty chests.";

        private static void Click(Button button) => button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));

        private static string[] TabStops(NetworkNodeSegmentView view) {
            (string Name, Control Landmark)[] landmarks = [
                ("Network", view.NetworkPopUp), ("Show Network", view.ShowNetworkButton), ("Inserter", view.InserterGrid), ("Per wagon", view.PerWagonStepper),
                ("Pump", view.PumpGrid), ("Pumps per wagon", view.PumpsPerWagonStepper), ("Pull Item", view.PullButton)];
            var order = new List<string>();
            foreach (InputElement stop in view.GetVisualDescendants().OfType<InputElement>().Where(c => c.Focusable && KeyboardNavigation.GetIsTabStop(c) && c.IsEffectivelyEnabled && c.IsEffectivelyVisible)) {
                string? name = landmarks.FirstOrDefault(l => ReferenceEquals(l.Landmark, stop) || l.Landmark.IsVisualAncestorOf(stop)).Name;
                if (name is not null && !order.Contains(name))
                    order.Add(name);
            }
            return [.. order];
        }

        [AvaloniaFact]
        public void NodeInspector_Station_InserterGridListsSlowestFirstAndMarksAgainstTheGraphDefault() {
            using var rig = NetworkInspectorRig.Open();
            NodeId id = rig.Node(rig.Train());
            rig.Load(id, "iron-plate", 3);
            rig.Settle();
            rig.Select(id);
            NetworkNodeSegmentView body = rig.NodeBody;

            string[] slowestFirst = [.. LogisticsMath.BySpeed(rig.Cache.Inserters.Values).Select(i => i.FriendlyName!)];
            Assert.Equal(slowestFirst, body.InserterGrid.Slots.Select(s => s.Name));
            Assert.Equal(slowestFirst[0], body.InserterGrid.Slots[body.InserterGrid.SelectedIndex].Name);
            Assert.StartsWith(slowestFirst[0] + " · ", body.InserterRow.Note);
            Assert.EndsWith("/s each", body.InserterRow.Note);
            Assert.True(body.InserterRevert.IsReserved);
            Assert.Equal(0, body.InserterDot.Opacity);

            rig.Viewer.Session.Editor.SetStationInserter(id, "fast-inserter");
            rig.Settle();
            AnimationClock.Settle(250);
            Assert.Equal("Fast inserter", body.InserterGrid.Slots[body.InserterGrid.SelectedIndex].Name);
            Assert.Equal($"Graph default: {slowestFirst[0]}", body.InserterRow.Note!.Split('\n')[1]);
            Assert.True(body.InserterRow.IsEmphasized);
            Assert.Equal(1, body.InserterDot.Opacity);
            Assert.False(body.InserterRevert.IsReserved);
            Assert.Equal($"Sets it back to {slowestFirst[0]}.", AutomationProperties.GetHelpText(body.InserterRevert));

            CanvasKeys.KeyDownOn(body.InserterGrid, Key.Back, KeyModifiers.Meta);
            rig.Pump();
            Assert.Null(rig.Domain(id).StationInserter);
            Assert.True(body.InserterRevert.IsReserved);
        }

        [AvaloniaFact]
        public void NodeInspector_Station_ChoosingACellWritesTheInserter_AndTheDefaultCellClearsTheOverride() {
            using var rig = NetworkInspectorRig.Open();
            NodeId id = rig.Node(rig.Train());
            rig.Load(id, "iron-plate", 3);
            rig.Settle();
            rig.Select(id);
            NetworkNodeSegmentView body = rig.NodeBody;
            int fast = body.InserterGrid.Slots.ToList().FindIndex(s => s.Name == "Fast inserter");

            body.InserterGrid.FocusedIndex = fast;
            CanvasKeys.KeyDownOn(body.InserterGrid, Key.Enter);
            Assert.Equal("fast-inserter", rig.Domain(id).StationInserter?.Name);

            body.InserterGrid.FocusedIndex = 0;
            CanvasKeys.KeyDownOn(body.InserterGrid, Key.Enter);
            Assert.Null(rig.Domain(id).StationInserter);
        }

        [AvaloniaFact]
        public void NodeInspector_Station_PerWagonMarksAndRevertsBelowTwelve_NotAtTwelve() {
            using var rig = NetworkInspectorRig.Open();
            NodeId id = rig.Node(rig.Train());
            rig.Load(id, "iron-plate", 3);
            rig.Settle();
            rig.Select(id);
            NetworkNodeSegmentView body = rig.NodeBody;

            Assert.Equal((1d, 12d, 56d), (body.PerWagonStepper.Minimum, body.PerWagonStepper.Maximum, body.PerWagonStepper.Width));
            Assert.Equal(12, body.PerWagonStepper.Value);
            Assert.Equal("Per wagon", body.PerWagonRow.Label);
            Assert.Equal(PerWagonCap, body.PerWagonRow.Note);
            Assert.True(body.PerWagonRevert.IsReserved);
            Assert.Equal(0, body.PerWagonDot.Opacity);
            Assert.False(body.PerWagonRow.IsEmphasized);

            body.PerWagonStepper.Value = 6;
            rig.Pump();
            AnimationClock.Settle(250);
            Assert.Equal(6, rig.Domain(id).InsertersPerWagon);
            Assert.Equal("6 per wagon.", body.PerWagonRow.Note);
            Assert.True(body.PerWagonRow.IsEmphasized);
            Assert.Equal(1, body.PerWagonDot.Opacity);
            Assert.False(body.PerWagonRevert.IsReserved);
            Assert.Equal("Use 12 per wagon", AutomationProperties.GetName(body.PerWagonRevert));
            Assert.Equal("Sets it back to 12.", AutomationProperties.GetHelpText(body.PerWagonRevert));

            Click(body.PerWagonRevert);
            rig.Pump();
            Assert.Equal(12, rig.Domain(id).InsertersPerWagon);
            Assert.Equal(PerWagonCap, body.PerWagonRow.Note);
            Assert.True(body.PerWagonRevert.IsReserved);

            body.PerWagonStepper.Value = 4;
            rig.Pump();
            CanvasKeys.KeyDownOn(body.PerWagonRow, Key.Back, KeyModifiers.Meta);
            rig.Pump();
            Assert.Equal(12, rig.Domain(id).InsertersPerWagon);
        }

        [AvaloniaFact]
        public void NodeInspector_Station_PumpRowsShowOnlyWithAFluidLinked() {
            using var rig = NetworkInspectorRig.Open();
            NodeId id = rig.Node(rig.Train());
            rig.Load(id, "iron-plate", 3);
            rig.Settle();
            rig.Select(id);
            NetworkNodeSegmentView body = rig.NodeBody;
            Assert.False(body.PumpRow.IsEffectivelyVisible);
            Assert.False(body.PumpsPerWagonRow.IsEffectivelyVisible);

            rig.Load(id, "water", 100);
            rig.Settle();
            Assert.True(body.PumpRow.IsEffectivelyVisible);
            Assert.True(body.PumpsPerWagonRow.IsEffectivelyVisible);
            Assert.Equal((1d, 3d, 56d), (body.PumpsPerWagonStepper.Minimum, body.PumpsPerWagonStepper.Maximum, body.PumpsPerWagonStepper.Width));
            Assert.Equal(3, body.PumpsPerWagonStepper.Value);
            Assert.Equal("Pumps per wagon", body.PumpsPerWagonRow.Label);
            Assert.True(body.PumpRevert.IsReserved);
            Assert.True(body.PumpsPerWagonRevert.IsReserved);

            body.PumpsPerWagonStepper.Value = 2;
            rig.Pump();
            Assert.Equal(2, rig.Domain(id).PumpsPerWagon);
            Assert.False(body.PumpsPerWagonRevert.IsReserved);
            Assert.Equal("Use 3 per wagon", AutomationProperties.GetName(body.PumpsPerWagonRevert));
            Assert.Equal("Sets it back to 3.", AutomationProperties.GetHelpText(body.PumpsPerWagonRevert));
        }

        [AvaloniaFact]
        public void NodeInspector_Station_HidesWithoutItemsAndOnBotNetworks() {
            using var rig = NetworkInspectorRig.Open();
            NodeId empty = rig.Node(rig.Train());
            rig.Select(empty);
            Assert.False(rig.NodeBody.StationGroup.IsEffectivelyVisible);
            Assert.True(rig.NodeBody.ItemsGroup.IsEffectivelyVisible);
            Assert.True(rig.NodeBody.PullButton.IsEffectivelyVisible);
            Assert.Null(rig.NodeBody.ItemsGroup.HeaderTrailing);
            Assert.Empty(rig.NodeBody.ItemBlocks);

            NodeId bot = rig.Node(rig.Bots());
            rig.Load(bot, "iron-plate", 3);
            rig.Settle();
            rig.Select(bot);
            Assert.False(rig.NodeBody.StationGroup.IsEffectivelyVisible);
            Assert.False(rig.NodeBody.Footnote.IsEffectivelyVisible);
        }

        [AvaloniaFact]
        public void NodeInspector_Identity_SubtitlesAreVerbatim() {
            using var rig = NetworkInspectorRig.Open();
            Network train = rig.Train("Main");
            NodeId node = rig.Node(train);
            rig.Select(node);
            TextBlock name = rig.Window.Inspector.FindControl<TextBlock>("IdentityName")!;
            TextBlock subtitle = rig.Window.Inspector.FindControl<TextBlock>("IdentitySubtitle")!;
            Assert.Equal("Main", name.Text);
            Assert.Equal("Train node · no items yet", subtitle.Text);

            rig.Load(node, "iron-plate", 3);
            rig.Settle();
            Assert.Equal("Train node · loads 1 item", subtitle.Text);
            rig.Load(node, "copper-plate", 3);
            rig.Settle();
            Assert.Equal("Train node · loads 2 items", subtitle.Text);
            rig.Load(rig.Node(train), "iron-gear-wheel", 1);
            rig.Unload(node, "iron-gear-wheel", 1);
            rig.Settle();
            Assert.Equal("Train node · loads 2, unloads 1 item", subtitle.Text);

            Network other = rig.Train("Other");
            rig.Load(rig.Node(other), "iron-plate", 1);
            NodeId unloader = rig.Node(other);
            rig.Unload(unloader, "iron-plate", 1);
            rig.Settle();
            rig.Select(unloader);
            Assert.Equal("Train node · unloads 1 item", subtitle.Text);

            Network air = rig.Bots("Air");
            NodeId bots = rig.Node(air);
            rig.Select(bots);
            Assert.Equal("Bot node · no items yet", subtitle.Text);
            rig.Load(bots, "iron-plate", 3);
            rig.Load(rig.Node(air), "copper-plate", 1);
            rig.Unload(bots, "copper-plate", 1);
            rig.Settle();
            Assert.Equal("Bot node · takes in Iron plate, gives out Copper plate", subtitle.Text);
        }

        [AvaloniaFact]
        public void NodeInspector_Network_NoteCountsTrainsAndNodes_ShowNetworkOpensTheBodyAndKeepsTheSelection() {
            using var rig = NetworkInspectorRig.Open();
            Network network = rig.Train();
            NodeId id = rig.Node(network);
            rig.Node(network);
            rig.Load(id, "iron-plate", 3);
            rig.Settle();
            rig.Select(id);
            NetworkNodeSegmentView body = rig.NodeBody;

            Assert.Equal("Network", body.NetworkRow.Label);
            Assert.Equal(168, body.NetworkPopUp.Width);
            Assert.EndsWith(" · 2 nodes", body.NetworkRow.Note);
            Assert.Matches(@"^\d+ trains? · 2 nodes$", body.NetworkRow.Note);
            Assert.Equal("Show Network", body.ShowNetworkButton.Content);
            Assert.Equal(18, body.ShowNetworkButton.Height);

            Click(body.ShowNetworkButton);
            rig.Pump();

            Assert.Same(network, rig.Vm.OpenedNetwork);
            Assert.False(rig.Vm.OpenedFromList);
            Assert.Equal([id], rig.Viewer.SelectedNodes.Select(n => n.ViewModel.Id));
            Assert.True(rig.Body.IsEffectivelyVisible);
        }

        [AvaloniaFact]
        public void NodeInspector_Network_NoteWithoutACountReadsNodesOnly_BotsCountRobots() {
            using var rig = NetworkInspectorRig.Open();
            Network noRoundTrip = rig.Train(roundTrip: null);
            NodeId id = rig.Node(noRoundTrip);
            rig.Select(id);
            Assert.Equal("1 node", rig.NodeBody.NetworkRow.Note);

            Network bots = rig.Bots();
            NodeId bot = rig.Node(bots);
            rig.Load(bot, "iron-plate", 3);
            rig.Settle();
            rig.Select(bot);
            Assert.Matches(@"^\d+ robots? · 1 node$", rig.NodeBody.NetworkRow.Note);
        }

        [AvaloniaFact]
        public void NodeInspector_Picker_ListsTheKindWithACheck_AndMovesTheNodeWithItsLinks() {
            using var rig = NetworkInspectorRig.Open();
            Network first = rig.Train();
            Network second = rig.Train("Beta");
            rig.Bots("Air");
            NodeId id = rig.Node(first);
            rig.Load(id, "iron-plate", 3);
            rig.Settle();
            rig.Select(id);
            PopUp picker = rig.NodeBody.NetworkPopUp;

            Assert.Equal([first.Name, "Beta"], picker.Items);
            Assert.Equal(["New Train Network"], picker.ActionItems);
            Assert.Equal(first.Name, picker.SelectedItem);
            Assert.NotNull(picker.Icon);
            Assert.Equal("Network", AutomationProperties.GetName(picker));

            picker.Command!.Execute("Beta");
            rig.Pump();
            Assert.Same(second, rig.Domain(id).Network);
            Assert.Equal("Beta", picker.SelectedItem);
            Assert.Single(rig.Domain(id).InputLinks);
            Assert.Equal("Beta", rig.Window.Inspector.FindControl<TextBlock>("IdentityName")!.Text);
        }

        [AvaloniaFact]
        public void NodeInspector_Picker_NewTrainNetworkCreatesTheNextNameAndMovesTheNode()
        {
            using var rig = NetworkInspectorRig.Open();
            Network first = rig.Train();
            NodeId id = rig.Node(first);
            rig.Load(id, "iron-plate", 3);
            rig.Settle();
            rig.Select(id);
            PopUp picker = rig.NodeBody.NetworkPopUp;

            picker.Command!.Execute("New Train Network");
            rig.Pump();

            Network created = rig.Graph.Networks.Single(n => n.Name == "Train network 2");
            Assert.Same(created, rig.Domain(id).Network);
            Assert.Equal("Train network 2", picker.SelectedItem);
            Assert.Single(rig.Domain(id).InputLinks);
            Assert.Contains("Train network 2", picker.Items);
        }

        [AvaloniaFact]
        public void NodeInspector_Picker_BotNodesOfferNewBotNetwork() {
            using var rig = NetworkInspectorRig.Open();
            NodeId id = rig.Node(rig.Bots());
            rig.Select(id);
            Assert.Equal(["New Bot Network"], rig.NodeBody.NetworkPopUp.ActionItems);

            rig.NodeBody.NetworkPopUp.Command!.Execute("New Bot Network");
            rig.Pump();
            Assert.Equal("Bot network 2", rig.Domain(id).Network!.Name);
        }

        [AvaloniaFact]
        public void NodeInspector_Items_BlocksFollowTabOrderWithLoadsStationsAndFillNotes() {
            using var rig = NetworkInspectorRig.Open();
            Network network = rig.Train();
            rig.Load(rig.Node(network), "iron-plate", 10);
            NodeId id = rig.Node(network);
            rig.Load(id, "copper-plate", 3);
            rig.UnloadWanting(id, "iron-plate", 10, 10);
            rig.Settle();
            rig.Select(id);
            NetworkNodeSegmentView body = rig.NodeBody;

            Assert.Equal(["Copper plate", "Iron plate"], body.ItemBlocks.Select(b => b.NameText.Text));
            Assert.Equal("3/s in", body.ItemBlocks[0].TrailingText.Text);
            Assert.Equal("10/s out", body.ItemBlocks[1].TrailingText.Text);
            NetworkNodeCount count = rig.Graph.NetworkCounts.For(rig.Domain(id))!;
            NetworkItemCount iron = count.Items.Single(i => !i.Loading);
            NetworkItemBlock block = body.ItemBlocks[1];
            Assert.Equal("Loads", block.LoadsRow.Label);
            Assert.Equal("0.15/min", ((TextBlock)block.LoadsRow.Content!).Text);
            Assert.Equal("Stations", block.StationsRow.Label);
            Assert.Equal(iron.Stations.ToString(System.Globalization.CultureInfo.InvariantCulture), ((TextBlock)block.StationsRow.Content!).Text);
            Assert.Equal($"Empties a train in {Math.Round(iron.FillSeconds, 1):0.#} s.", block.StationsRow.Note);
            Assert.StartsWith("Fills a train in ", body.ItemBlocks[0].StationsRow.Note);
            Assert.EndsWith(" s.", body.ItemBlocks[0].StationsRow.Note);
            Assert.Equal($"{count.Stations} stations", ((TextBlock)body.ItemsGroup.HeaderTrailing!).Text);
            Assert.Equal(Footnote, body.Footnote.Text);
            Assert.True(body.Footnote.IsEffectivelyVisible);
            Assert.Empty(body.ShortBlocks);
        }

        [AvaloniaFact]
        public void NodeInspector_Items_FillNoteMatchesTheInserterAndPerWagonChoice() {
            using var rig = NetworkInspectorRig.Open();
            Network network = rig.Train();
            rig.Load(rig.Node(network), "iron-plate", 40);
            NodeId id = rig.Node(network);
            rig.UnloadWanting(id, "iron-plate", 40, 40);
            rig.Settle();
            rig.Select(id);
            string before = rig.NodeBody.ItemBlocks[0].StationsRow.Note!;

            rig.NodeBody.PerWagonStepper.Value = 6;
            rig.Pump();

            NetworkItemCount iron = rig.Graph.NetworkCounts.For(rig.Domain(id))!.Items.Single();
            Assert.NotEqual(before, rig.NodeBody.ItemBlocks[0].StationsRow.Note);
            Assert.Equal($"Empties a train in {Math.Round(iron.FillSeconds, 1):0.#} s.", rig.NodeBody.ItemBlocks[0].StationsRow.Note);
        }

        [AvaloniaFact]
        public void NodeInspector_Items_ShortageBlockAndShortOutTrailing() {
            using var rig = NetworkInspectorRig.Open();
            Network network = rig.Train();
            NodeId supplier = rig.Node(network);
            rig.Load(supplier, "iron-plate", 30);
            NodeId puller = rig.Node(network);
            rig.UnloadWanting(puller, "iron-plate", 30, 40);
            rig.Settle();
            rig.Select(puller);
            NetworkNodeSegmentView body = rig.NodeBody;

            NoticeBlock block = Assert.Single(body.ShortBlocks);
            Assert.Equal(NoticeTone.Error, block.Tone);
            Assert.Equal($"{network.Name} takes in 30/s of Iron plate, but its nodes pull 40/s. Feed more Iron plate into the network, or pull less.", block.Text);
            Assert.Equal("30 of 40/s out", body.ItemBlocks[0].TrailingText.Text);
            Assert.True(body.ItemBlocks[0].TrailingIsError);
            Assert.True(block.IsEffectivelyVisible);
            Assert.True(Avalonia.VisualExtensions.TranslatePoint(body.ShortBlocks[0], new Avalonia.Point(0, 0), body)!.Value.Y < Avalonia.VisualExtensions.TranslatePoint(body.ItemBlocks[0], new Avalonia.Point(0, 0), body)!.Value.Y);
        }

        [AvaloniaFact]
        public void NodeInspector_Items_ShortageBlockUsesTheFixedCountWordingWhenTheCountIsTheCause() {
            using var rig = NetworkInspectorRig.Open();
            Network network = rig.Train();
            NodeId supplier = rig.Node(network);
            rig.Load(supplier, "iron-plate", 300);
            NodeId puller = rig.Node(network);
            rig.UnloadWanting(puller, "iron-plate", 300, 400);
            rig.Viewer.Session.Editor.SetNetworkFixed(network.Id, 1);
            rig.Settle();
            rig.Select(puller);

            NoticeBlock block = Assert.Single(rig.NodeBody.ShortBlocks);
            Assert.Equal($"{network.Name} can’t move all of the Iron plate its nodes pull with 1 train. Raise the trains or set them to Auto.", block.Text);
        }

        [AvaloniaFact]
        public void NodeInspector_Items_PullItemDisablesWithHelpWhenEveryItemIsAlreadyPulled() {
            using var rig = NetworkInspectorRig.Open();
            Network network = rig.Train();
            NodeId supplier = rig.Node(network);
            rig.Load(supplier, "iron-plate", 3);
            NodeId puller = rig.Node(network);
            rig.Unload(puller, "iron-plate", 3);
            rig.Settle();

            rig.Select(puller);
            Assert.False(rig.NodeBody.PullButton.IsEnabled);
            Assert.Equal($"Every item on {network.Name} is already pulled here.", AutomationProperties.GetHelpText(rig.NodeBody.PullButton));

            rig.Select(supplier);
            Assert.True(rig.NodeBody.PullButton.IsEnabled);
            Assert.Equal("Pull Item…", rig.NodeBody.PullButton.Content);
        }

        [AvaloniaFact]
        public void NodeInspector_Items_PullItemOpensThePullPopoverAnchoredOnTheButton() {
            using var rig = NetworkInspectorRig.Open();
            Network network = rig.Train();
            NodeId supplier = rig.Node(network);
            rig.Load(supplier, "iron-plate", 3);
            NodeId puller = rig.Node(network);
            rig.Settle();
            rig.Select(puller);

            Click(rig.NodeBody.PullButton);
            rig.Pump();

            PullPopover popover = Assert.IsType<PullPopover>(rig.Window.GraphCanvas.OpenPullPopover);
            Assert.True(rig.NodeBody.PullButton.IsEffectivelyVisible);
            Assert.Same(rig.NodeBody.PullButton, popover.Frame.Anchor);
            Assert.Equal($"Pull from {network.Name}", popover.Title.Text);
        }

        [AvaloniaFact]
        public void NodeInspector_Items_BotsShowSubHeadingsOnly() {
            using var rig = NetworkInspectorRig.Open();
            NodeId id = rig.Node(rig.Bots());
            rig.Load(id, "iron-plate", 3);
            rig.Settle();
            rig.Select(id);

            NetworkItemBlock block = Assert.Single(rig.NodeBody.ItemBlocks);
            Assert.False(block.LoadsRow.IsVisible);
            Assert.False(block.StationsRow.IsVisible);
            Assert.Null(rig.NodeBody.ItemsGroup.HeaderTrailing);
            Assert.False(rig.NodeBody.Footnote.IsVisible);
        }

        [AvaloniaFact]
        public void NodeInspector_NetworkMissing_ShowsThePanelAndAPickerWithNoSelection() {
            using var rig = NetworkInspectorRig.Open();
            rig.Train("Alpha");
            NodeId id = rig.Node(rig.Train("Beta"));
            rig.Domain(id).Network = null;
            rig.Select(id);
            NetworkNodeSegmentView body = rig.NodeBody;

            Assert.True(body.MissingPanel.IsEffectivelyVisible);
            Assert.Equal("Network missing", body.MissingPanel.Headline);
            Assert.Equal("This node’s network is gone. Choose another network or delete the node.", body.MissingPanel.Sentence);
            Assert.Null(body.NetworkPopUp.SelectedItem);
            Assert.Contains("Alpha", body.NetworkPopUp.Items);
            Assert.False(body.StationGroup.IsEffectivelyVisible);
            Assert.False(body.ItemsGroup.IsEffectivelyVisible);
            Assert.False(body.ShowNetworkRow.IsVisible);
            Assert.Equal("Delete Node", body.DeleteButton.Content);

            body.NetworkPopUp.Command!.Execute("Alpha");
            rig.Pump();
            Assert.Equal("Alpha", rig.Domain(id).Network!.Name);
            Assert.False(body.MissingPanel.IsEffectivelyVisible);
        }

        [AvaloniaFact]
        public void NodeInspector_NetworkMissing_DeleteNodeRemovesTheNode() {
            using var rig = NetworkInspectorRig.Open();
            NodeId id = rig.Node(rig.Train());
            rig.Domain(id).Network = null;
            rig.Select(id);

            Click(rig.NodeBody.DeleteButton);
            rig.Pump();

            Assert.DoesNotContain(rig.Graph.Nodes, n => n is NetworkNode);
        }

        [AvaloniaFact]
        public void Keyboard_NodeBody_ReturnOnAFocusedNetworkNodeFocusesTheNetworkPopUp() {
            using var rig = NetworkInspectorRig.Open();
            NodeId id = rig.Node(rig.Train());
            rig.Load(id, "iron-plate", 3);
            rig.Settle();
            rig.Window.Activate();
            rig.Window.GraphCanvas.Focus(NavigationMethod.Tab);
            rig.Window.GraphCanvas.FocusNode(rig.Viewer.NodeElementDictionary[id]);

            CanvasKeys.KeyDownOnCanvas(rig.Window.GraphCanvas, Key.Return);
            rig.Pump();

            Assert.True(rig.Window.Inspector.IsVisible);
            Assert.Same(rig.NodeBody.NetworkPopUp, rig.Window.FocusManager!.GetFocusedElement());
        }

        [AvaloniaFact]
        public void Keyboard_NodeBody_TabOrderRunsNetworkShowNetworkInserterPerWagonPull() {
            using var rig = NetworkInspectorRig.Open();
            NodeId id = rig.Node(rig.Train());
            rig.Load(id, "iron-plate", 3);
            rig.Settle();
            rig.Select(id);
            Assert.Equal(["Network", "Show Network", "Inserter", "Per wagon", "Pull Item"], TabStops(rig.NodeBody));

            rig.Load(id, "water", 100);
            rig.Settle();
            Assert.Equal(["Network", "Show Network", "Inserter", "Per wagon", "Pumps per wagon", "Pull Item"], TabStops(rig.NodeBody));

            rig.Viewer.Session.Editor.SetInsertersPerWagon(id, 6);
            rig.Settle();
            Assert.Equal(["Network", "Show Network", "Inserter", "Per wagon", "Pumps per wagon", "Pull Item"], TabStops(rig.NodeBody));
            Assert.True(rig.NodeBody.PerWagonRevert.IsEffectivelyVisible);
        }

        [AvaloniaFact]
        public void VoiceOver_NodeBody_NamesTheControlsAndItemBlocks() {
            using var rig = NetworkInspectorRig.Open();
            Network network = rig.Train();
            NodeId supplier = rig.Node(network);
            rig.Load(supplier, "iron-plate", 30);
            NodeId id = rig.Node(network);
            rig.UnloadWanting(id, "iron-plate", 30, 40);
            rig.Settle();
            rig.Select(id);
            NetworkNodeSegmentView body = rig.NodeBody;

            Assert.Equal("Network", AutomationProperties.GetName(body.NetworkPopUp));
            Assert.Equal("Show Network", AutomationProperties.GetName(body.ShowNetworkButton));
            Assert.Equal("Station inserter", AutomationProperties.GetName(body.InserterGrid));
            Assert.Equal("Inserters per wagon", AutomationProperties.GetName(body.PerWagonStepper));
            Assert.Equal("12", ControlAutomationPeer.CreatePeerForElement(body.PerWagonStepper).GetProvider<IValueProvider>()!.Value);
            Assert.Equal("Pull Item…", AutomationProperties.GetName(body.PullButton));
            NetworkItemBlock block = body.ItemBlocks[0];
            Assert.Equal("Iron plate, 30 of 40 per second out", AutomationProperties.GetName(block));
            Assert.Equal(AutomationControlType.Group, ControlAutomationPeer.CreatePeerForElement(block).GetAutomationControlType());
            Assert.Equal("Loads, 0.45 per minute", AutomationProperties.GetName((Control)block.LoadsRow.Content!));
            NetworkItemCount iron = rig.Graph.NetworkCounts.For(rig.Domain(id))!.Items.Single();
            Assert.Equal($"Stations, {iron.Stations}. Empties a train in {Math.Round(iron.FillSeconds, 1):0.#} seconds.", AutomationProperties.GetName((Control)block.StationsRow.Content!));

            body.PerWagonStepper.Value = 6;
            rig.Pump();
            Assert.Equal("Use 12 per wagon", AutomationProperties.GetName(body.PerWagonRevert));
            Assert.Equal("6", ControlAutomationPeer.CreatePeerForElement(body.PerWagonStepper).GetProvider<IValueProvider>()!.Value);
        }
    }
}
