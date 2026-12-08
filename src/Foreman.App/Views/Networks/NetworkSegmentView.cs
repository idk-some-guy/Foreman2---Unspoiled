using Avalonia;
using Avalonia.Automation;
using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Foreman.Graph;
using Foreman.App.Canvas;
using Foreman.Kit;
using Foreman.Kit.Composites;
using Foreman.Kit.Controls;
using Foreman.App.Services;
using Foreman.App.Views;
using Foreman.App.ViewModels;
using Foreman.Models.Networks;
using SkiaSharp;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Foreman.App.Views.Networks {
    public sealed class NetworkSegmentView : UserControl {
        private const int NodeIconSize = 16;
        private const int MaxNodeRows = 8;
        private const double NodeRowHeight = 28;

        private readonly Dictionary<SKBitmap, Bitmap> iconCache = [];
        private readonly StackPanel root = new() { Name = "NetworkSegment" };
        private readonly FormRow nameRow;
        private readonly TextBox nameBox;
        private readonly FormRow figureRow;
        private readonly Stepper figureStepper;
        private readonly Border layoutRule;
        private readonly InspectorGroup layoutGroup;
        private readonly Stepper locomotivesStepper;
        private readonly Stepper wagonsStepper;
        private readonly FormRow layoutRow;
        private readonly StackPanel layoutStrip;
        private readonly TextBlock layoutText;
        private readonly InspectorGroup countGroup;
        private readonly NoticeBlock conflictBlock;
        private readonly StatePanel noDataPanel;
        private readonly FormGroup countForm;
        private readonly FormRow modeRow;
        private readonly Segmented modeSegmented;
        private readonly FormRow fixedRow;
        private readonly Stepper fixedStepper;
        private readonly FormRow needsRow;
        private readonly TextBlock needsValue;
        private readonly FormRow roboportsRow;
        private readonly TextBlock roboportsValue;
        private readonly ListBox nodesList;
        private readonly TextBlock nodesEmpty;
        private bool applying;
        private GraphViewer? boundViewer;

        public NetworkSegmentViewModel? ViewModel { get; private set; }

        public event EventHandler<NodeId>? NodeRequested;
        public event EventHandler? OpenPresetsRequested;
        public event EventHandler? Refreshed;
        public event EventHandler? Removed;

        internal TextBox NameBox => nameBox;
        internal FormRow NameRow => nameRow;
        internal FormRow FigureRow => figureRow;
        internal Stepper FigureStepper => figureStepper;
        internal InspectorGroup LayoutGroup => layoutGroup;
        internal Stepper LocomotivesStepper => locomotivesStepper;
        internal Stepper WagonsStepper => wagonsStepper;
        internal FormRow LayoutRow => layoutRow;
        internal StackPanel LayoutStrip => layoutStrip;
        internal TextBlock LayoutText => layoutText;
        internal InspectorGroup CountGroup => countGroup;
        internal NoticeBlock ConflictBlock => conflictBlock;
        internal StatePanel NoDataPanel => noDataPanel;
        internal FormRow ModeRow => modeRow;
        internal Segmented ModeSegmented => modeSegmented;
        internal FormRow FixedRow => fixedRow;
        internal Stepper FixedStepper => fixedStepper;
        internal FormRow NeedsRow => needsRow;
        internal TextBlock NeedsValue => needsValue;
        internal FormRow RoboportsRow => roboportsRow;
        internal TextBlock RoboportsValue => roboportsValue;
        internal ListBox NodesList => nodesList;
        internal TextBlock NodesEmpty => nodesEmpty;

        public NetworkSegmentView() {
            AutomationProperties.SetName(root, "Network inspector");
            AutomationProperties.SetControlTypeOverride(root, AutomationControlType.Group);

            nameBox = new TextBox { Name = "NetworkName", Theme = NetworkGlyphs.KitTheme("Kit.TextField"), Width = 168, HorizontalAlignment = HorizontalAlignment.Left };
            AutomationProperties.SetName(nameBox, "Name");
            nameRow = Row("Name", nameBox);
            figureStepper = new Stepper {
                Name = "NetworkFigure", Theme = NetworkGlyphs.KitTheme("Kit.Stepper"), Width = StepperWidths.Total(88), Minimum = 1, Increment = 10, IsClearable = true,
                Placeholder = "Not set", SpokenPlaceholder = "not set", IsEmpty = true,
            };
            figureRow = Row("Round trip", figureStepper);

            locomotivesStepper = LayoutStepper("Locomotives", 20);
            wagonsStepper = LayoutStepper("Wagons", 50);
            layoutStrip = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 2, VerticalAlignment = VerticalAlignment.Center };
            layoutText = new TextBlock { Theme = NetworkGlyphs.KitTheme("Kit.Text"), VerticalAlignment = VerticalAlignment.Center, FontFeatures = FontFeatureCollection.Parse("tnum") };
            layoutText.Classes.Add("callout");
            layoutRow = Row("Layout", new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Children = { layoutStrip, layoutText } });
            AutomationProperties.SetAccessibilityView(layoutRow.Content as Control ?? layoutRow, AccessibilityView.Raw);

            conflictBlock = new NoticeBlock { Name = "NetworkConflict", Theme = NetworkGlyphs.KitTheme("Kit.NoticeBlock"), Tone = NoticeTone.Error, Margin = new Thickness(12, 0), IsVisible = false, Transitions = Motion.FormRowReflowTransitions };
            noDataPanel = new StatePanel { Name = "NetworkNoData", Theme = NetworkGlyphs.KitTheme("Kit.StatePanel"), Shape = StatePanelShape.Error, ForceCompact = true, HorizontalAlignment = HorizontalAlignment.Left, IsVisible = false };
            var openPresets = new Button { Content = "Open Presets…", Theme = NetworkGlyphs.KitTheme("Kit.Button") };
            ButtonRow.SetRole(openPresets, ButtonRowRole.Other);
            openPresets.Click += (_, _) => OpenPresetsRequested?.Invoke(this, EventArgs.Empty);
            noDataPanel.Buttons = new ButtonRow { Theme = NetworkGlyphs.KitTheme("Kit.ButtonRow"), Items = { openPresets } };

            modeSegmented = new Segmented { Name = "NetworkMode", Theme = NetworkGlyphs.KitTheme("Kit.Segmented") };
            modeSegmented.Classes.Add("mini");
            modeSegmented.Items.Add("Auto");
            modeSegmented.Items.Add("Fixed");
            modeRow = Row("Mode", modeSegmented);
            fixedStepper = new Stepper { Name = "NetworkFixed", Theme = NetworkGlyphs.KitTheme("Kit.Stepper"), Width = StepperWidths.Total(56), Minimum = 1, Decimals = 0 };
            fixedRow = Row("Trains", fixedStepper);
            needsValue = new TextBlock { Name = "NeedsValue", Theme = NetworkGlyphs.KitTheme("Kit.Text"), VerticalAlignment = VerticalAlignment.Center, FontFeatures = FontFeatureCollection.Parse("tnum") };
            needsValue.Classes.Add("callout");
            needsRow = Row("Needs", needsValue);
            roboportsValue = new TextBlock { Name = "RoboportsValue", Theme = NetworkGlyphs.KitTheme("Kit.Text"), VerticalAlignment = VerticalAlignment.Center, FontFeatures = FontFeatureCollection.Parse("tnum") };
            roboportsValue.Classes.Add("callout");
            roboportsRow = Row("Roboports", roboportsValue);

            countForm = new FormGroup { Theme = NetworkGlyphs.KitTheme("Kit.FormGroup") };
            foreach (FormRow row in new[] { modeRow, fixedRow, needsRow, roboportsRow })
                countForm.Items.Add(row);

            nodesList = new ListBox {
                Name = "NetworkNodes", Theme = NetworkGlyphs.KitTheme("Kit.List"), SelectionMode = SelectionMode.Single, Margin = new Thickness(12, 0),
                MaxHeight = MaxNodeRows * NodeRowHeight + 14,
            };
            AutomationProperties.SetName(nodesList, "Nodes");
            nodesEmpty = new TextBlock { Name = "NodesEmpty", Theme = NetworkGlyphs.KitTheme("Kit.Text"), Margin = new Thickness(12, 0), TextWrapping = TextWrapping.Wrap, Text = NetworkSegmentViewModel.NoNodesCaption };
            nodesEmpty.Classes.Add("caption");
            nodesEmpty.Classes.Add("tertiary");

            var networkGroup = Group("Network", Form(nameRow, figureRow));
            layoutGroup = Group("Train layout", Form(Row("Locomotives", locomotivesStepper), Row("Wagons", wagonsStepper), layoutRow));
            countGroup = Group("Trains", new StackPanel { Spacing = 8, Children = { conflictBlock, noDataPanel, countForm } });
            var nodesGroup = Group("Nodes", new StackPanel { Spacing = 8, Children = { nodesList, nodesEmpty } });
            layoutRule = Rule();
            root.Children.Add(networkGroup);
            root.Children.Add(layoutRule);
            root.Children.Add(layoutGroup);
            root.Children.Add(Rule());
            root.Children.Add(countGroup);
            root.Children.Add(Rule());
            root.Children.Add(nodesGroup);
            Content = root;

            LiveBrush.Bind(needsValue, TextBlock.ForegroundProperty, "Foreman.Color.Text");
            WireEditors();
        }

        private static FormRow Row(string label, Control content) =>
            new() { Theme = NetworkGlyphs.KitTheme("Kit.FormRow"), Label = label, LabelColumn = FormRowLabelColumn.Inspector, Content = content };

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

        private static Stepper LayoutStepper(string name, int maximum) {
            var stepper = new Stepper { Name = name, Theme = NetworkGlyphs.KitTheme("Kit.Stepper"), Width = StepperWidths.Total(56), Minimum = 1, Maximum = maximum, Decimals = 0 };
            AutomationProperties.SetName(stepper, name);
            return stepper;
        }

        private void WireEditors() {
            nameBox.AddHandler(InputElement.KeyDownEvent, OnNameKeyDown, RoutingStrategies.Tunnel);
            nameBox.LostFocus += (_, _) => CommitName();
            figureStepper.PropertyChanged += (_, e) => {
                if (applying || ViewModel is null)
                    return;
                if (e.Property == Stepper.IsEmptyProperty || (e.Property == Stepper.ValueProperty && !figureStepper.IsEmpty))
                    ViewModel.CommitFigure(figureStepper.IsEmpty ? null : figureStepper.Value);
            };
            locomotivesStepper.PropertyChanged += OnLayoutChanged;
            wagonsStepper.PropertyChanged += OnLayoutChanged;
            modeSegmented.PropertyChanged += (_, e) => {
                if (!applying && e.Property == Segmented.SelectedIndexProperty)
                    ViewModel?.SetMode(modeSegmented.SelectedIndex);
            };
            fixedStepper.PropertyChanged += (_, e) => {
                if (!applying && e.Property == Stepper.ValueProperty)
                    ViewModel?.CommitFixed((int)Math.Round(fixedStepper.Value));
            };
            nodesList.KeyDown += (_, e) => {
                if (e.Key == Key.Enter && nodesList.SelectedItem is ListBoxItem { Tag: NetworkNodeRow row }) {
                    RequestNode(row);
                    e.Handled = true;
                }
            };
        }

        private void OnLayoutChanged(object? sender, AvaloniaPropertyChangedEventArgs e) {
            if (applying || ViewModel is null || e.Property != Stepper.ValueProperty)
                return;
            ViewModel.CommitLayout((int)Math.Round(locomotivesStepper.Value), (int)Math.Round(wagonsStepper.Value));
        }

        private void OnNameKeyDown(object? sender, KeyEventArgs e) {
            if (e.Key == Key.Enter) {
                CommitName();
                e.Handled = true;
            } else if (e.Key == Key.Escape && ViewModel is not null) {
                ViewModel.RestoreName();
                nameBox.Text = ViewModel.Name;
                nameRow.Error = null;
                e.Handled = true;
            }
        }

        private void CommitName() {
            if (applying || ViewModel is null)
                return;
            bool committed = ViewModel.CommitName(nameBox.Text ?? "");
            nameRow.Error = ViewModel.NameError;
            if (ViewModel.NameError is null)
                nameBox.Text = ViewModel.Name;
            if (committed)
                Refresh();
        }

        private void RequestNode(NetworkNodeRow row) {
            ViewModel?.RequestNode(row.Id);
            NodeRequested?.Invoke(this, row.Id);
        }

        public void Bind(Network network, GraphViewer viewer, string presetName) {
            if (ViewModel is not null && ReferenceEquals(ViewModel.Network, network) && ReferenceEquals(boundViewer, viewer)) {
                Refresh();
                return;
            }
            Unbind();
            boundViewer = viewer;
            ViewModel = new NetworkSegmentViewModel(viewer.Session, network, presetName);
            ViewModel.Refreshed += OnRefreshed;
            ViewModel.Removed += OnRemoved;
            nameBox.Text = ViewModel.Name;
            Apply();
        }

        public void Unbind() {
            if (ViewModel is null)
                return;
            ViewModel.Refreshed -= OnRefreshed;
            ViewModel.Removed -= OnRemoved;
            ViewModel.Dispose();
            ViewModel = null;
            boundViewer = null;
            nodesList.Items.Clear();
            foreach (Bitmap bitmap in iconCache.Values)
                bitmap.Dispose();
            iconCache.Clear();
        }

        public void Refresh() => ViewModel?.Refresh();

        public bool FocusName() => nameBox.Focus(NavigationMethod.Tab);

        private void OnRefreshed(object? sender, EventArgs e) {
            Apply();
            Refreshed?.Invoke(this, EventArgs.Empty);
        }

        private void OnRemoved(object? sender, EventArgs e) => Removed?.Invoke(this, EventArgs.Empty);

        private void Apply() {
            if (ViewModel is not NetworkSegmentViewModel vm)
                return;
            applying = true;
            try {
                if (!nameBox.IsFocused)
                    nameBox.Text = vm.Name;
                nameRow.Error = vm.NameError;
                ApplyFigure(vm);
                ApplyLayout(vm);
                ApplyCounts(vm);
                ApplyNodes(vm);
            } finally {
                applying = false;
            }
        }

        private void ApplyFigure(NetworkSegmentViewModel vm) {
            figureRow.Label = vm.FigureLabel;
            figureRow.Note = vm.FigureNote;
            figureStepper.Maximum = vm.FigureMaximum;
            figureStepper.Decimals = vm.FigureDecimals;
            figureStepper.Unit = vm.FigureUnit;
            figureStepper.SpokenUnit = vm.FigureSpokenUnit;
            figureStepper.IsEmpty = vm.Figure is null;
            if (vm.Figure is double figure)
                figureStepper.Value = figure;
            AutomationProperties.SetName(figureStepper, vm.FigureLabel);
        }

        private void ApplyLayout(NetworkSegmentViewModel vm) {
            layoutRule.IsVisible = vm.IsTrain;
            layoutGroup.IsVisible = vm.IsTrain;
            locomotivesStepper.Value = vm.Locomotives;
            wagonsStepper.Value = vm.Wagons;
            CrossFadeText(layoutText, vm.LayoutText);
            layoutRow.Note = vm.LayoutNote;
            layoutRow.SpokenLabel = vm.LayoutSpoken;
            layoutStrip.Children.Clear();
            for (int i = 0; i < vm.StripLocomotives; i++)
                layoutStrip.Children.Add(Block(locomotive: true));
            for (int i = 0; i < vm.StripWagons; i++)
                layoutStrip.Children.Add(Block(locomotive: false));
            if (vm.StripEllipsis) {
                var ellipsis = new TextBlock { Theme = NetworkGlyphs.KitTheme("Kit.Text"), Text = "…", VerticalAlignment = VerticalAlignment.Center };
                ellipsis.Classes.Add("caption");
                ellipsis.Classes.Add("secondary");
                layoutStrip.Children.Add(ellipsis);
            }
        }

        internal static void CrossFadeText(TextBlock target, string text) {
            string? previous = target.Text;
            if (previous == text)
                return;
            target.Text = text;
            if (Motion.ReduceMotion || string.IsNullOrEmpty(previous) || !target.IsEffectivelyVisible) {
                target.Transitions = null;
                target.Opacity = 1;
                return;
            }
            target.Transitions = null;
            target.Opacity = 0;
            target.Transitions = Motion.Transition(TransitionKind.CrossFade, Motion.TabLabelCrossFadeDuration);
            Dispatcher.UIThread.Post(() => target.Opacity = 1, DispatcherPriority.Render);
        }

        private static Border Block(bool locomotive) {
            var block = new Border { Width = 12, Height = 8, Tag = locomotive ? "locomotive" : "wagon", CornerRadius = locomotive ? new CornerRadius(4, 2, 2, 2) : new CornerRadius(2) };
            if (locomotive)
                LiveBrush.Bind(block, Border.BackgroundProperty, "Foreman.Color.TextSecondary");
            else {
                block.BorderThickness = new Thickness(1);
                LiveBrush.Bind(block, Border.BorderBrushProperty, "Foreman.Color.TextSecondary");
            }
            return block;
        }

        private void ApplyCounts(NetworkSegmentViewModel vm) {
            countGroup.Header = vm.CountGroupTitle;
            noDataPanel.IsVisible = vm.ShowsNoData;
            noDataPanel.Headline = vm.NoDataHeadline;
            noDataPanel.Sentence = vm.NoDataSentence;
            countForm.IsVisible = !vm.ShowsNoData;
            conflictBlock.IsVisible = !vm.ShowsNoData && vm.ConflictText is not null;
            conflictBlock.Text = vm.ConflictText;
            modeRow.IsVisible = !vm.ShowsNoData;
            modeSegmented.SelectedIndex = vm.ModeIndex;
            modeSegmented.IsEnabled = vm.ModeEnabled;
            modeRow.SpokenLabel = vm.ModeName;
            AutomationProperties.SetName(modeSegmented, vm.ModeName);
            fixedRow.IsVisible = vm.IsFixed;
            fixedRow.Label = vm.CountGroupTitle;
            fixedRow.Note = vm.FixedNote;
            fixedStepper.Maximum = vm.FixedMaximum;
            fixedStepper.Value = vm.FixedCount;
            AutomationProperties.SetName(fixedStepper, vm.CountGroupTitle);
            CrossFadeText(needsValue, vm.NeedsText);
            needsValue.FontStyle = vm.NeedsIsStale && !vm.NeedsIsError ? FontStyle.Italic : FontStyle.Normal;
            needsRow.Note = vm.NeedsNote;
            needsRow.SpokenLabel = vm.NeedsSpoken;
            if (vm.NeedsIsError)
                LiveBrush.Bind(needsValue, TextBlock.ForegroundProperty, "Foreman.Color.Error");
            else if (vm.NeedsIsStale)
                LiveBrush.Bind(needsValue, TextBlock.ForegroundProperty, "Foreman.Color.TextSecondary");
            else
                LiveBrush.Bind(needsValue, TextBlock.ForegroundProperty, "Foreman.Color.Text");
            needsRow.IsVisible = !vm.ShowsNoData;
            roboportsRow.IsVisible = vm.ShowsRoboports && !vm.ShowsNoData;
            CrossFadeText(roboportsValue, vm.RoboportsText);
            roboportsRow.Note = vm.RoboportsNote;
            roboportsRow.SpokenLabel = vm.RoboportsSpoken;
        }

        private void ApplyNodes(NetworkSegmentViewModel vm) {
            nodesList.Items.Clear();
            foreach (NetworkNodeRow row in vm.Nodes)
                nodesList.Items.Add(NodeItem(row));
            nodesList.IsVisible = vm.Nodes.Count > 0;
            nodesEmpty.IsVisible = vm.Nodes.Count == 0;
        }

        private ListBoxItem NodeItem(NetworkNodeRow row) {
            var icon = new Image { Width = NodeIconSize, Height = NodeIconSize, Source = row.Icon is null ? null : IconBaker.GetOrBake(iconCache, row.Icon, NodeIconSize) };
            var text = new TextBlock { Theme = NetworkGlyphs.KitTheme("Kit.Text"), Text = row.Text, TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center };
            var trailing = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6, VerticalAlignment = VerticalAlignment.Center };
            if (row.IsShort) {
                Avalonia.Controls.Shapes.Path glyph = NetworkGlyphs.Create("Kit.Glyph.Node.Short.12", "Foreman.Color.Error");
                glyph.Name = "NodeShort";
                trailing.Children.Add(glyph);
            }
            if (row.Stations is not null) {
                var stations = new TextBlock { Theme = NetworkGlyphs.KitTheme("Kit.Text"), Text = row.Stations, FontFeatures = FontFeatureCollection.Parse("tnum"), VerticalAlignment = VerticalAlignment.Center };
                stations.Classes.Add("caption");
                stations.Classes.Add("secondary");
                trailing.Children.Add(stations);
            }
            var grid = new Grid { ColumnDefinitions = ColumnDefinitions.Parse("Auto,*,Auto"), ColumnSpacing = 8, Background = Brushes.Transparent };
            Grid.SetColumn(text, 1);
            Grid.SetColumn(trailing, 2);
            grid.Children.Add(icon);
            grid.Children.Add(text);
            grid.Children.Add(trailing);
            var item = new ListBoxItem { Theme = NetworkGlyphs.KitTheme("Kit.ListBoxItem"), Height = NodeRowHeight, Content = grid, Tag = row };
            AutomationProperties.SetName(item, row.Spoken);
            item.AddHandler(InputElement.PointerReleasedEvent, (_, e) => {
                if (e.InitialPressMouseButton == MouseButton.Left && new Rect(item.Bounds.Size).Contains(e.GetPosition(item)))
                    RequestNode(row);
            }, RoutingStrategies.Bubble, handledEventsToo: true);
            return item;
        }
    }
}
