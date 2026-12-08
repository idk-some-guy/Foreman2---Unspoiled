using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Automation;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Foreman.Graph;
using Foreman.Kit.Composites;
using Foreman.Kit.Controls;
using Foreman.App.Views.Networks;
using Foreman.App.Views.Sheets;
using Foreman.App.Tests.support;
using Foreman.Models;
using Foreman.Models.Networks;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Xunit;

namespace Foreman.App.Tests.Inspector {
    public class NetworksListTests {
        private static void Press(Control target, Key key, KeyModifiers modifiers = KeyModifiers.None) =>
            target.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = key, KeyModifiers = modifiers });

        private static string[] RowNames(NetworksListView list) =>
            [.. list.List.Items.OfType<ListBoxItem>().Select(i => ((Foreman.App.ViewModels.NetworkRow)i.Tag!).Name)];

        private static NetworkInspectorRig OpenPinned() {
            NetworkInspectorRig rig = NetworkInspectorRig.Open();
            rig.Vm.IsPinned = true;
            rig.Pump();
            return rig;
        }

        private static AlertSheet? Alert(NetworkInspectorRig rig) =>
            SheetHost.For(rig.Window).GetVisualDescendants().OfType<AlertSheet>().SingleOrDefault();

        [AvaloniaFact]
        public void List_ReplacesTheEmptyBody_AndKeepsItsCaption() {
            using NetworkInspectorRig rig = OpenPinned();

            Assert.True(rig.Vm.ShowsNetworksList);
            Assert.True(rig.List.IsEffectivelyVisible);
            Assert.False(rig.Window.Inspector.FindControl<Control>("IdentityRow")!.IsEffectivelyVisible);
            TextBlock caption = rig.List.GetVisualDescendants().OfType<TextBlock>().Single(t => t.Name == "NetworksCaption");
            Assert.Equal("Select a node to edit its recipe, building and modules.", caption.Text);
            Assert.Equal("Networks", rig.List.GetVisualDescendants().OfType<InspectorGroup>().Single().Header);
        }

        [AvaloniaFact]
        public void List_RowsListTrainsThenBotsByName_WithTheirTrailingText() {
            using NetworkInspectorRig rig = OpenPinned();
            Network bots = rig.Bots("Air");
            Network zed = rig.Train("Zed");
            Network alpha = rig.Train("alpha");
            NodeId node = rig.Node(alpha);
            rig.Load(node, "iron-plate", 10);
            rig.Node(alpha);
            rig.Settle();

            Assert.Equal(["alpha", "Zed", "Air"], RowNames(rig.List));
            ListBoxItem[] items = [.. rig.List.List.Items.OfType<ListBoxItem>()];
            Assert.Equal(28, items[0].Height);
            string trailing = items[0].GetVisualDescendants().OfType<TextBlock>().Single(t => t.Name == "NetworkRowTrailing").Text!;
            int trains = rig.Graph.NetworkCounts.For(alpha)!.Trains!.Value;
            Assert.Equal($"2 nodes · {trains} train{(trains == 1 ? "" : "s")}", trailing);
            Assert.Equal("No nodes", items[1].GetVisualDescendants().OfType<TextBlock>().Single(t => t.Name == "NetworkRowTrailing").Text);
            Assert.Equal($"alpha, train network, 2 nodes, {trains} train{(trains == 1 ? "" : "s")}", AutomationProperties.GetName(items[0]));
            Assert.Equal("Air, bot network, No nodes", AutomationProperties.GetName(items[2]));
            Assert.Equal("Networks", AutomationProperties.GetName(rig.List.List));
        }

        [AvaloniaFact]
        public void List_NoCountShowsOnlyTheNodeCount() {
            using NetworkInspectorRig rig = OpenPinned();
            Network network = rig.Train(roundTrip: null);
            rig.Node(network);
            rig.Node(network);
            rig.Settle();

            Assert.Equal("2 nodes", rig.List.List.Items.OfType<ListBoxItem>().Single().GetVisualDescendants().OfType<TextBlock>().Single(t => t.Name == "NetworkRowTrailing").Text);
        }

        [AvaloniaFact]
        public void List_EmptyStateReadsItsHeadlineAndSentence() {
            using NetworkInspectorRig rig = OpenPinned();

            Assert.True(rig.List.EmptyState.IsEffectivelyVisible);
            Assert.Equal(StatePanelShape.Empty, rig.List.EmptyState.Shape);
            Assert.True(rig.List.EmptyState.ForceCompact);
            Assert.Equal("No networks", rig.List.EmptyState.Headline);
            Assert.Equal("Add a train or bot node with Add…, or press + for an empty network.", rig.List.EmptyState.Sentence);

            rig.Train();
            rig.Pump();
            Assert.False(rig.List.EmptyState.IsEffectivelyVisible);
        }

        [AvaloniaFact]
        public void List_PlusOffersTheTwoNewItems_AndTheNewRowEntersRename() {
            using NetworkInspectorRig rig = OpenPinned();

            Assert.Equal(["New Train Network", "New Bot Network"], rig.List.AddButton.ActionItems.Select(a => a.Text));
            Assert.Equal((24d, 22d), (rig.List.AddButton.Width, rig.List.AddButton.Height));
            Assert.Equal((24d, 22d), (rig.List.RemoveButton.Width, rig.List.RemoveButton.Height));
            Assert.Equal("Add network", AutomationProperties.GetName(rig.List.AddButton));
            Assert.Equal("Delete network", AutomationProperties.GetName(rig.List.RemoveButton));

            rig.List.AddButton.ActionItems[0].Activate!();
            rig.Pump();

            Network created = Assert.Single(rig.Graph.Networks);
            Assert.Equal("Train network 1", created.Name);
            Assert.Same(created, rig.List.SelectedNetwork);
            Assert.NotNull(rig.List.RenameBox);
            Assert.Equal("Network name", AutomationProperties.GetName(rig.List.RenameBox!));

            rig.List.RenameBox!.Text = "Iron line";
            Press(rig.List.RenameBox, Key.Enter);
            rig.Pump();
            Assert.Equal("Iron line", created.Name);
            Assert.Null(rig.List.RenameBox);

            rig.List.AddButton.ActionItems[1].Activate!();
            rig.Pump();
            Assert.Equal(NetworkKind.Bots, rig.List.SelectedNetwork!.Kind);
            Assert.Equal("Bot network 1", rig.List.SelectedNetwork.Name);
        }

        [AvaloniaFact]
        public void List_ReturnRenamesTheSelectedRow_AndEscapeAbandonsIt() {
            using NetworkInspectorRig rig = OpenPinned();
            Network network = rig.Train("Iron line");
            rig.Pump();
            rig.List.Select(network);

            Press(rig.List.List, Key.Enter);
            rig.Pump();
            Assert.NotNull(rig.List.RenameBox);
            rig.List.RenameBox!.Text = "Copper line";
            Press(rig.List.RenameBox, Key.Escape);
            rig.Pump();
            Assert.Equal("Iron line", network.Name);
            Assert.Null(rig.List.RenameBox);

            Press(rig.List.List, Key.Enter);
            rig.Pump();
            rig.List.RenameBox!.Text = "Copper line";
            Press(rig.List.RenameBox, Key.Enter);
            Assert.Equal("Copper line", network.Name);
        }

        [AvaloniaFact]
        public void List_RenameToADuplicateShowsTheErrorAndKeepsEditing() {
            using NetworkInspectorRig rig = OpenPinned();
            rig.Train("Iron line");
            Network other = rig.Train("Copper line");
            rig.Pump();
            rig.List.Select(other);
            rig.List.BeginRename(other);
            rig.Pump();

            rig.List.RenameBox!.Text = "iron line";
            Press(rig.List.RenameBox, Key.Enter);

            Assert.Equal("Copper line", other.Name);
            Assert.True(rig.List.RenameError.IsVisible);
            Assert.Equal("Another train network is called iron line.", rig.List.RenameError.Text);
            Assert.NotNull(rig.List.RenameBox);
        }

        [AvaloniaFact]
        public void List_MinusIsDisabledWithoutSelection_AndDeletesAnEmptyNetworkAtOnce() {
            using NetworkInspectorRig rig = OpenPinned();
            Network network = rig.Train("Iron line");
            rig.Pump();
            Assert.False(rig.List.RemoveButton.IsEnabled);

            rig.List.Select(network);
            Assert.True(rig.List.RemoveButton.IsEnabled);
            rig.List.RemoveButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            rig.Pump();

            Assert.Empty(rig.Graph.Networks);
            Assert.Null(Alert(rig));
        }

        [AvaloniaFact]
        public void List_DeletingANetworkWithNodesAsksFirst_WithADestructiveNonDefaultDelete() {
            using NetworkInspectorRig rig = OpenPinned();
            Network network = rig.Train("Iron line");
            NodeId node = rig.Node(network);
            rig.Load(node, "iron-plate", 10);
            rig.Unload(node, "iron-plate", 10);
            rig.Pump();
            rig.List.Select(network);

            Press(rig.List.List, Key.Delete);
            Dispatcher.UIThread.RunJobs();

            AlertSheet alert = Alert(rig)!;
            Assert.NotNull(alert);
            Assert.Equal("Delete “Iron line”?", alert.FrameControl.Headline);
            Assert.Equal("Its 1 node and their 2 links are deleted too.", alert.FrameControl.InformativeText);
            Assert.Equal("Delete", alert.YesButtonControl.Content);
            Assert.Equal("Cancel", alert.NoButtonControl.Content);
            Assert.Equal(ButtonRowRole.Destructive, ButtonRow.GetRole(alert.YesButtonControl));
            Assert.False(alert.YesButtonControl.IsDefault);
            Assert.NotNull(alert.DefaultButton);
            Assert.NotSame(alert.YesButtonControl, alert.DefaultButton);

            alert.NoButtonControl.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Dispatcher.UIThread.RunJobs();
            Assert.Single(rig.Graph.Networks);
            Assert.Single(rig.Graph.Nodes.OfType<Foreman.Models.Nodes.NetworkNode>());
        }

        [AvaloniaFact]
        public async Task List_ConfirmingTheDeleteAlertRemovesTheNetworkAndItsNodes() {
            using NetworkInspectorRig rig = OpenPinned();
            Network network = rig.Train("Iron line");
            NodeId node = rig.Node(network);
            rig.Load(node, "iron-plate", 10);
            rig.Pump();
            rig.List.Select(network);

            rig.List.RemoveButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Dispatcher.UIThread.RunJobs();
            Alert(rig)!.YesButtonControl.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Dispatcher.UIThread.RunJobs();
            await Task.Yield();
            Dispatcher.UIThread.RunJobs();

            Assert.Empty(rig.Graph.Networks);
            Assert.Empty(rig.Graph.Nodes.OfType<Foreman.Models.Nodes.NetworkNode>());
        }

        [AvaloniaFact]
        public void List_ARefreshKeepsTheRenameBoxAndItsTypedText() {
            using NetworkInspectorRig rig = OpenPinned();
            Network network = rig.Train("Iron line");
            rig.Pump();
            rig.List.Select(network);
            rig.List.BeginRename(network);
            rig.Pump();
            rig.List.RenameBox!.Text = "Iron li";

            rig.Graph.RecomputeLogistics();
            rig.Pump();

            Assert.NotNull(rig.List.RenameBox);
            Assert.Equal("Iron li", rig.List.RenameBox!.Text);
            Assert.Equal("Iron line", network.Name);
        }

        [AvaloniaFact]
        public void List_RowMenuHasTheFiveEntriesInOrder() {
            using NetworkInspectorRig rig = OpenPinned();
            rig.Train("Iron line");
            rig.Pump();

            ContextMenu menu = rig.List.List.Items.OfType<ListBoxItem>().Single().ContextMenu!;

            Assert.Equal(["Open Network", "Rename", "Select Nodes", null, "Delete Network…"], menu.Items.Select(i => (i as MenuItem)?.Header as string));
            Assert.IsType<Separator>(menu.Items[3]);
        }

        [AvaloniaFact]
        public void List_OpenNetworkFromTheMenu_ShowsTheBody() {
            using NetworkInspectorRig rig = OpenPinned();
            Network network = rig.Train("Iron line");
            rig.Pump();
            MenuItem open = (MenuItem)rig.List.List.Items.OfType<ListBoxItem>().Single().ContextMenu!.Items[0]!;

            open.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
            rig.Pump();

            Assert.Same(network, rig.Vm.OpenedNetwork);
            Assert.True(rig.Vm.OpenedFromList);
            Assert.True(rig.Body.IsEffectivelyVisible);
        }

        [AvaloniaFact]
        public void List_CommandDownAndDoubleClickOpenTheNetwork() {
            using NetworkInspectorRig rig = OpenPinned();
            Network network = rig.Train("Iron line");
            rig.Pump();
            rig.List.Select(network);

            Press(rig.List.List, Key.Down, Foreman.App.PlatformModifiers.Primary);
            rig.Pump();
            Assert.Same(network, rig.Vm.OpenedNetwork);

            rig.Vm.BackToList();
            rig.Pump();
            rig.List.Select(network);
            RealClick.DoubleClick(rig.List.List.Items.OfType<ListBoxItem>().Single());
            rig.Pump();
            Assert.Same(network, rig.Vm.OpenedNetwork);
        }

        [AvaloniaFact]
        public void List_SelectNodesSelectsTheMembersOnTheCanvas() {
            using NetworkInspectorRig rig = OpenPinned();
            Network network = rig.Train("Iron line");
            NodeId first = rig.Node(network);
            NodeId second = rig.Node(network);
            rig.Node(rig.Train("Other"));
            rig.Pump();
            rig.List.Select(network);
            MenuItem select = (MenuItem)rig.List.List.Items.OfType<ListBoxItem>().First(i => ((Foreman.App.ViewModels.NetworkRow)i.Tag!).Network == network).ContextMenu!.Items[2]!;

            select.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
            rig.Pump();

            Assert.Equal([first, second], rig.Viewer.SelectedNodes.Select(n => n.ViewModel.Id).OrderBy(id => id.Value));
        }

        [AvaloniaFact]
        public void List_DeletingTheOpenNetworkReturnsToTheList() {
            using NetworkInspectorRig rig = OpenPinned();
            Network network = rig.Train("Iron line");
            rig.Show(network);
            Assert.True(rig.Vm.HasNetwork);

            rig.Viewer.Session.Editor.DeleteNetwork(network.Id);
            rig.Pump();

            Assert.False(rig.Vm.HasNetwork);
            Assert.True(rig.List.IsEffectivelyVisible);
            Assert.True(rig.List.EmptyState.IsEffectivelyVisible);
        }

        [AvaloniaFact]
        public void ShowNetworks_ClearsTheSelection_ShowsTheInspector_AndFocusesTheList() {
            using NetworkInspectorRig rig = NetworkInspectorRig.Open();
            Network network = rig.Train("Iron line");
            NodeId node = rig.Node(network);
            rig.Viewer.SetSelection([rig.Viewer.NodeElementDictionary[node]]);
            rig.Pump();
            Assert.False(rig.Vm.ShowsNetworksList);

            var viewMenu = ViewMenu(rig.Window);
            Avalonia.Controls.NativeMenuItem item = viewMenu.Items.OfType<Avalonia.Controls.NativeMenuItem>().Single(i => i.Header == "Show Networks");
            item.Command!.Execute(null);
            rig.Pump();

            Assert.Empty(rig.Viewer.SelectedNodes);
            Assert.True(rig.Vm.ShowOverride);
            Assert.True(rig.Window.Inspector.IsVisible);
            Assert.True(rig.Vm.ShowsNetworksList);
            Assert.True(rig.List.List.IsKeyboardFocusWithin);
        }

        [AvaloniaFact]
        public void ShowNetworks_SitsAfterPinInspector_WithOptionCommandN() {
            using NetworkInspectorRig rig = NetworkInspectorRig.Open();
            var items = ViewMenu(rig.Window).Items.OfType<Avalonia.Controls.NativeMenuItem>().Select(i => i.Header).ToList();
            Avalonia.Controls.NativeMenuItem item = ViewMenu(rig.Window).Items.OfType<Avalonia.Controls.NativeMenuItem>().Single(i => i.Header == "Show Networks");

            Assert.Equal(items.IndexOf("Pin Inspector") + 1, items.IndexOf("Show Networks"));
            Assert.Equal(Key.N, item.Gesture!.Key);
            Assert.Equal(Foreman.App.PlatformModifiers.Primary | KeyModifiers.Alt, item.Gesture.KeyModifiers);
        }

        [Fact]
        public void KeyboardShortcutsDocument_ListsShowNetworks() {
            string root = AppContext.BaseDirectory;
            while (root is not null && !File.Exists(Path.Combine(root, "docs", "keyboard-shortcuts.md")))
                root = Path.GetDirectoryName(root)!;
            string[] lines = File.ReadAllLines(Path.Combine(root!, "docs", "keyboard-shortcuts.md"));
            int pin = Array.FindIndex(lines, l => l.StartsWith("| View | Pin Inspector | ⇧⌥⌘I |", StringComparison.Ordinal));

            Assert.True(pin >= 0);
            Assert.StartsWith("| View | Show Networks | ⌥⌘N |", lines[pin + 1]);
        }

        private static Avalonia.Controls.NativeMenu ViewMenu(MainWindow window) {
            Avalonia.Controls.NativeMenu root = Avalonia.Controls.NativeMenu.GetMenu(window)!;
            return root.Items.OfType<Avalonia.Controls.NativeMenuItem>().Single(i => i.Header == "View").Menu!;
        }
    }
}
