using Avalonia;
using Avalonia.Automation;
using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using CommunityToolkit.Mvvm.Input;
using Foreman.Graph;
using Foreman.Mac.Canvas;
using Foreman.Mac.Kit;
using Foreman.Mac.Kit.Composites;
using Foreman.Mac.Kit.Controls;
using Foreman.Mac.Services;
using Foreman.Mac.ViewModels;
using Foreman.Mac.Views.Research;
using Foreman.Models.Networks;
using Foreman.Models.Nodes;
using SkiaSharp;
using System;
using System.Collections.Generic;
using System.Linq;
using KitPickGrid = Foreman.Mac.Kit.Composites.PickGrid;

namespace Foreman.Mac.Views.Networks {
    public sealed record PullItemRequest(NetworkNode Node, Control Anchor);

    public sealed class NetworkNodeSegmentView : UserControl {
        private const int ItemIconSize = 16;

        private readonly Dictionary<SKBitmap, Bitmap> iconCache = [];
        private readonly StackPanel root = new() { Name = "NetworkNodeSegment" };
        private readonly StatePanel missingPanel;
        private readonly Button deleteButton;
        private readonly PopUp networkPopUp;
        private readonly FormRow networkRow;
        private readonly FormRow showNetworkRow;
        private readonly Button showNetworkButton;
        private readonly InspectorGroup stationGroup;
        private readonly Border stationRule;
        private readonly StationChoiceRow inserter;
        private readonly StationCountRow perWagon;
        private readonly StationChoiceRow pump;
        private readonly StationCountRow pumpsPerWagon;
        private readonly InspectorGroup itemsGroup;
        private readonly Border itemsRule;
        private readonly StackPanel shortHost;
        private readonly StackPanel blockHost;
        private readonly Button pullButton;
        private readonly TextBlock footnote;
        private readonly List<NoticeBlock> shortBlocks = [];
        private readonly List<NetworkItemBlock> itemBlocks = [];
        private bool applying;
        private GraphViewer? boundViewer;

        public NetworkNodeSegmentViewModel? ViewModel { get; private set; }

        public event EventHandler<Network>? NetworkRequested;
        public event EventHandler<PullItemRequest>? PullRequested;
        public event EventHandler? Refreshed;

        internal StatePanel MissingPanel => missingPanel;
        internal Button DeleteButton => deleteButton;
        internal PopUp NetworkPopUp => networkPopUp;
        internal FormRow NetworkRow => networkRow;
        internal Button ShowNetworkButton => showNetworkButton;
        internal FormRow ShowNetworkRow => showNetworkRow;
        internal InspectorGroup StationGroup => stationGroup;
        internal FormRow InserterRow => inserter.Row;
        internal KitPickGrid InserterGrid => inserter.Grid;
        internal RevertButton InserterRevert => inserter.Revert;
        internal Avalonia.Controls.Shapes.Ellipse InserterDot => inserter.Dot;
        internal FormRow PerWagonRow => perWagon.Row;
        internal Stepper PerWagonStepper => perWagon.Stepper;
        internal RevertButton PerWagonRevert => perWagon.Revert;
        internal Avalonia.Controls.Shapes.Ellipse PerWagonDot => perWagon.Dot;
        internal FormRow PumpRow => pump.Row;
        internal KitPickGrid PumpGrid => pump.Grid;
        internal RevertButton PumpRevert => pump.Revert;
        internal FormRow PumpsPerWagonRow => pumpsPerWagon.Row;
        internal Stepper PumpsPerWagonStepper => pumpsPerWagon.Stepper;
        internal RevertButton PumpsPerWagonRevert => pumpsPerWagon.Revert;
        internal InspectorGroup ItemsGroup => itemsGroup;
        internal IReadOnlyList<NoticeBlock> ShortBlocks => shortBlocks;
        internal IReadOnlyList<NetworkItemBlock> ItemBlocks => itemBlocks;
        internal Button PullButton => pullButton;
        internal TextBlock Footnote => footnote;

        public NetworkNodeSegmentView() {
            AutomationProperties.SetName(root, "Network node inspector");
            AutomationProperties.SetControlTypeOverride(root, AutomationControlType.Group);

            missingPanel = new StatePanel { Name = "NetworkMissing", Theme = NetworkGlyphs.KitTheme("Kit.StatePanel"), Shape = StatePanelShape.Error, ForceCompact = true, HorizontalAlignment = HorizontalAlignment.Left, IsVisible = false };
            deleteButton = new Button { Content = "Delete Node", Theme = NetworkGlyphs.KitTheme("Kit.Button") };
            ButtonRow.SetRole(deleteButton, ButtonRowRole.Other);
            missingPanel.Buttons = new ButtonRow { Theme = NetworkGlyphs.KitTheme("Kit.ButtonRow"), Items = { deleteButton } };
            networkPopUp = new PopUp { Name = "NodeNetwork", Theme = NetworkGlyphs.KitTheme("Kit.PopUp"), Width = 168, HorizontalAlignment = HorizontalAlignment.Left };
            AutomationProperties.SetName(networkPopUp, "Network");
            networkRow = new FormRow { Theme = NetworkGlyphs.KitTheme("Kit.FormRow"), Label = "Network", LabelColumn = FormRowLabelColumn.Inspector, Content = networkPopUp };
            showNetworkButton = ResearchSourceBar.NewMiniButton("Show Network");
            showNetworkButton.HorizontalAlignment = HorizontalAlignment.Left;
            AutomationProperties.SetName(showNetworkButton, "Show Network");
            showNetworkRow = new FormRow { Theme = NetworkGlyphs.KitTheme("Kit.FormRow"), LabelColumn = FormRowLabelColumn.Inspector, SpokenLabel = "Show Network", Content = showNetworkButton };

            inserter = new StationChoiceRow("Inserter", "Station inserter");
            perWagon = new StationCountRow("Per wagon", "Inserters per wagon", NetworkNodeSegmentViewModel.PerWagonMaximum);
            pump = new StationChoiceRow("Pump", "Station pump");
            pumpsPerWagon = new StationCountRow("Pumps per wagon", "Pumps per wagon", NetworkNodeSegmentViewModel.PumpsPerWagonMaximum);

            shortHost = new StackPanel { Spacing = 8, Margin = new Thickness(12, 0) };
            blockHost = new StackPanel { Spacing = 0 };
            pullButton = new Button { Name = "PullItem", Theme = NetworkGlyphs.KitTheme("Kit.Button"), Content = "Pull Item…", HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(12, 8, 0, 0) };
            AutomationProperties.SetName(pullButton, "Pull Item…");
            footnote = new TextBlock { Theme = NetworkGlyphs.KitTheme("Kit.Text"), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(12, 6, 12, 0), Text = NetworkText.StationFootnote };
            footnote.Classes.Add("caption");
            footnote.Classes.Add("tertiary");

            var networkGroup = Group("Network", new StackPanel { Spacing = 8, Children = { missingPanel, Form(networkRow, showNetworkRow) } });
            stationGroup = Group("Station", Form(inserter.Row, perWagon.Row, pump.Row, pumpsPerWagon.Row));
            itemsGroup = Group("Items", new StackPanel { Spacing = 8, Children = { shortHost, blockHost, pullButton, footnote } });
            stationRule = Rule();
            itemsRule = Rule();
            root.Children.Add(networkGroup);
            root.Children.Add(stationRule);
            root.Children.Add(stationGroup);
            root.Children.Add(itemsRule);
            root.Children.Add(itemsGroup);
            Content = root;
            WireEditors();
        }

        private static FormGroup Form(params FormRow[] rows) {
            var form = new FormGroup { Theme = NetworkGlyphs.KitTheme("Kit.FormGroup") };
            foreach (FormRow row in rows)
                form.Items.Add(row);
            return form;
        }

        private static InspectorGroup Group(string header, Control content) =>
            new() { Header = header, Theme = NetworkGlyphs.KitTheme("Kit.InspectorGroup"), Content = content };

        private static Border Rule() {
            var rule = new Border { Height = 1 };
            rule.Classes.Add("inspector-group-rule");
            LiveBrush.Bind(rule, Border.BackgroundProperty, "Foreman.Color.Border");
            return rule;
        }

        private void WireEditors() {
            networkPopUp.Command = new RelayCommand<string>(name => {
                if (!applying && name is not null)
                    ViewModel?.ChooseNetwork(name);
            });
            showNetworkButton.Click += (_, _) => ViewModel?.ShowNetwork();
            deleteButton.Click += (_, _) => ViewModel?.DeleteNode();
            pullButton.Click += (_, _) => RequestPull();
            inserter.Chosen += (_, item) => ViewModel?.PickInserter(item);
            inserter.RevertRequested += (_, _) => ViewModel?.RevertInserter();
            perWagon.Committed += (_, count) => ViewModel?.CommitPerWagon(count);
            perWagon.RevertRequested += (_, _) => {
                ViewModel?.RevertPerWagon();
            };
            pump.Chosen += (_, item) => ViewModel?.PickPump(item);
            pump.RevertRequested += (_, _) => ViewModel?.RevertPump();
            pumpsPerWagon.Committed += (_, count) => ViewModel?.CommitPumpsPerWagon(count);
            pumpsPerWagon.RevertRequested += (_, _) => ViewModel?.RevertPumpsPerWagon();
        }

        private void RequestPull() {
            if (ViewModel?.Node is { } node && ViewModel.PullEnabled)
                PullRequested?.Invoke(this, new PullItemRequest(node, pullButton));
        }

        public void Bind(NodeId id, GraphViewer viewer) {
            if (ViewModel is not null && ViewModel.Id == id && ReferenceEquals(boundViewer, viewer)) {
                Refresh();
                return;
            }
            Unbind();
            boundViewer = viewer;
            ViewModel = new NetworkNodeSegmentViewModel(viewer.Session, id);
            ViewModel.Refreshed += OnRefreshed;
            ViewModel.NetworkRequested += (_, network) => NetworkRequested?.Invoke(this, network);
            Apply();
        }

        public void Unbind() {
            if (ViewModel is null)
                return;
            ViewModel.Refreshed -= OnRefreshed;
            ViewModel.Dispose();
            ViewModel = null;
            boundViewer = null;
            inserter.Clear();
            pump.Clear();
            networkPopUp.Items.Clear();
            networkPopUp.ActionItems.Clear();
            shortBlocks.Clear();
            itemBlocks.Clear();
            shortHost.Children.Clear();
            blockHost.Children.Clear();
            foreach (Bitmap bitmap in iconCache.Values)
                bitmap.Dispose();
            iconCache.Clear();
        }

        public void Refresh() => ViewModel?.Refresh();

        public bool FocusNetwork() => networkPopUp.Focus(NavigationMethod.Tab);

        private void OnRefreshed(object? sender, EventArgs e) {
            Apply();
            Refreshed?.Invoke(this, EventArgs.Empty);
        }

        private void Apply() {
            if (ViewModel is not NetworkNodeSegmentViewModel vm)
                return;
            applying = true;
            try {
                ApplyNetwork(vm);
                ApplyStation(vm);
                ApplyItems(vm);
            } finally {
                applying = false;
            }
        }

        private void ApplyNetwork(NetworkNodeSegmentViewModel vm) {
            missingPanel.IsVisible = vm.IsMissing;
            missingPanel.Headline = NetworkNodeSegmentViewModel.MissingHeadline;
            missingPanel.Sentence = NetworkNodeSegmentViewModel.MissingSentence;
            if (!networkPopUp.Items.SequenceEqual(vm.NetworkNames)) {
                networkPopUp.Items.Clear();
                foreach (string name in vm.NetworkNames)
                    networkPopUp.Items.Add(name);
            }
            if (!networkPopUp.ActionItems.SequenceEqual(vm.NewNetworkActions)) {
                networkPopUp.ActionItems.Clear();
                foreach (string action in vm.NewNetworkActions)
                    networkPopUp.ActionItems.Add(action);
            }
            networkPopUp.SelectedItem = vm.SelectedNetworkName;
            networkPopUp.Icon = vm.IsMissing ? null : NetworkGlyphs.Image(NetworkGlyphs.KindKey(vm.IsTrain, 14), "Foreman.Color.TextSecondary");
            networkRow.Note = vm.NetworkNote;
            showNetworkRow.IsVisible = !vm.IsMissing;
        }

        private void ApplyStation(NetworkNodeSegmentViewModel vm) {
            stationGroup.IsVisible = vm.ShowsStation;
            stationRule.IsVisible = vm.ShowsStation;
            pump.Row.IsVisible = vm.ShowsPumps;
            pumpsPerWagon.Row.IsVisible = vm.ShowsPumps;
            if (!vm.ShowsStation)
                return;
            inserter.Apply(this, vm.InserterCells, vm.SelectedInserter, vm.InserterWarning, vm.InserterNote, vm.IsInserterOverridden, NetworkNodeSegmentViewModel.InserterRevertName, vm.InserterRevertHelp);
            perWagon.Apply(vm.PerWagon, vm.PerWagonNote, vm.IsPerWagonOverridden, NetworkNodeSegmentViewModel.PerWagonRevertName, NetworkNodeSegmentViewModel.PerWagonRevertHelp);
            if (!vm.ShowsPumps)
                return;
            pump.Apply(this, vm.PumpCells, vm.SelectedPump, vm.PumpWarning, vm.PumpNote, vm.IsPumpOverridden, NetworkNodeSegmentViewModel.PumpRevertName, vm.PumpRevertHelp);
            pumpsPerWagon.Apply(vm.PumpsPerWagon, null, vm.IsPumpsPerWagonOverridden, NetworkNodeSegmentViewModel.PumpsPerWagonRevertName, NetworkNodeSegmentViewModel.PumpsPerWagonRevertHelp);
        }

        private void ApplyItems(NetworkNodeSegmentViewModel vm) {
            itemsGroup.IsVisible = vm.ShowsItems;
            itemsRule.IsVisible = vm.ShowsItems;
            if (!vm.ShowsItems)
                return;
            itemsGroup.HeaderTrailing = vm.StationsHeader is null ? null : TrailingCaption(vm.StationsHeader);

            while (shortBlocks.Count > vm.Shortages.Count) {
                shortHost.Children.Remove(shortBlocks[^1]);
                shortBlocks.RemoveAt(shortBlocks.Count - 1);
            }
            while (shortBlocks.Count < vm.Shortages.Count) {
                var block = new NoticeBlock { Theme = NetworkGlyphs.KitTheme("Kit.NoticeBlock"), Tone = NoticeTone.Error, Transitions = Motion.FormRowReflowTransitions };
                shortBlocks.Add(block);
                shortHost.Children.Add(block);
            }
            for (int i = 0; i < shortBlocks.Count; i++)
                shortBlocks[i].Text = vm.Shortages[i];
            shortHost.IsVisible = shortBlocks.Count > 0;

            while (itemBlocks.Count > vm.Items.Count) {
                blockHost.Children.Remove(itemBlocks[^1]);
                itemBlocks.RemoveAt(itemBlocks.Count - 1);
            }
            while (itemBlocks.Count < vm.Items.Count) {
                var block = new NetworkItemBlock();
                itemBlocks.Add(block);
                blockHost.Children.Add(block);
            }
            for (int i = 0; i < vm.Items.Count; i++) {
                NetworkItemRow row = vm.Items[i];
                itemBlocks[i].Apply(row, row.Icon is null ? null : IconBaker.GetOrBake(iconCache, row.Icon, ItemIconSize));
            }

            pullButton.IsEnabled = vm.PullEnabled;
            AutomationProperties.SetHelpText(pullButton, vm.PullHelp);
            footnote.IsVisible = vm.ShowsFootnote;
        }

        private static TextBlock TrailingCaption(string text) {
            var caption = new TextBlock { Theme = NetworkGlyphs.KitTheme("Kit.Text"), Text = text, FontFeatures = FontFeatureCollection.Parse("tnum") };
            caption.Classes.Add("caption");
            caption.Classes.Add("tertiary");
            return caption;
        }
    }
}
