using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Markup.Xaml;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.VisualTree;
using CommunityToolkit.Mvvm.Input;
using Foreman.Graph;
using Foreman.Models.Logistics;
using Foreman.App.Canvas;
using Foreman.Kit.Composites;
using Foreman.Kit.Controls;
using Foreman.App.ViewModels;
using Foreman.App.Views.Networks;
using Foreman.Models.Networks;
using Foreman.App.Views.Research;
using Foreman.App.Menus;
using Foreman.Kit.Platform;
using Foreman.App.Views;
using System;
using System.Linq;
using KitPickGrid = Foreman.Kit.Composites.PickGrid;

namespace Foreman.App.Views.Inspector {
    public partial class LinkSegmentView : UserControl {
        private readonly FormRow kindRow;
        private readonly Segmented kindSegmented;
        private readonly RevertButton kindRevert;
        private readonly Ellipse kindDot;
        private readonly FormRow entityRow;
        private readonly KitPickGrid entityGrid;
        private readonly StackPanel entityValueLine;
        private readonly Image entityValueLineIcon;
        private readonly TextBlock entityValueLineText;
        private readonly PopUp entityPopUp;
        private readonly RevertButton entityRevert;
        private readonly Ellipse entityDot;
        private readonly FormRow optionsRow;
        private readonly CheckBox stackedBox;
        private readonly CheckBox ownBeltBox;
        private readonly FormRow noCountRow;
        private readonly StatePanel noDataPanel;
        private readonly Border countRule;
        private readonly InspectorGroup countGroup;
        private readonly NoticeBlock errorBlock;
        private readonly NoticeBlock warningBlock;
        private readonly FormRow modeRow;
        private readonly Segmented modeSegmented;
        private readonly FormRow countRow;
        private readonly Stepper countStepper;
        private readonly FormRow needsRow;
        private readonly TextBlock needsValue;
        private readonly Button showLinkButton;
        private readonly TextBlock rateValue;
        private readonly StackPanel kindReadOnly;
        private readonly TextBlock kindReadOnlyText;
        private string? kindGlyphKey;
        private readonly Border networkRule;
        private readonly InspectorGroup networkGroup;
        private readonly NoticeBlock shortBlock;
        private readonly TextBlock networkValue;
        private readonly Button showNetworkButton;
        private readonly FormRow figureRow;
        private readonly TextBlock figureValue;
        private bool applying;

        public LinkSegmentViewModel? ViewModel { get; private set; }

        public event EventHandler? OpenPresetsRequested;
        public event EventHandler<LinkId>? ShowLinkRequested;
        public event EventHandler? Refreshed;
        public event EventHandler<Network>? ShowNetworkRequested;

        internal StackPanel KindReadOnly => kindReadOnly;
        internal TextBlock KindReadOnlyText => kindReadOnlyText;
        internal string? KindGlyphKey => kindGlyphKey;
        internal InspectorGroup NetworkGroup => networkGroup;
        internal NoticeBlock ShortBlock => shortBlock;
        internal TextBlock NetworkValue => networkValue;
        internal Button ShowNetworkButton => showNetworkButton;
        internal FormRow FigureRow => figureRow;
        internal TextBlock FigureValue => figureValue;
        internal Segmented KindSegmented => kindSegmented;
        internal RevertButton KindRevert => kindRevert;
        internal Ellipse KindDot => kindDot;
        internal FormRow KindRow => kindRow;
        internal FormRow EntityRow => entityRow;
        internal KitPickGrid EntityGrid => entityGrid;
        internal TextBlock EntityValueLineText => entityValueLineText;
        internal PopUp EntityPopUp => entityPopUp;
        internal RevertButton EntityRevert => entityRevert;
        internal Ellipse EntityDot => entityDot;
        internal FormRow OptionsRow => optionsRow;
        internal CheckBox StackedBox => stackedBox;
        internal CheckBox OwnBeltBox => ownBeltBox;
        internal FormRow NoCountRow => noCountRow;
        internal StatePanel NoDataPanel => noDataPanel;
        internal InspectorGroup CountGroup => countGroup;
        internal NoticeBlock ErrorBlock => errorBlock;
        internal NoticeBlock WarningBlock => warningBlock;
        internal FormRow ModeRow => modeRow;
        internal Segmented ModeSegmented => modeSegmented;
        internal FormRow CountRow => countRow;
        internal Stepper CountStepper => countStepper;
        internal FormRow NeedsRow => needsRow;
        internal TextBlock NeedsValue => needsValue;
        internal Button ShowLinkButton => showLinkButton;
        internal TextBlock RateValue => rateValue;

        public LinkSegmentView() {
            AvaloniaXamlLoader.Load(this);
            kindRow = this.FindControl<FormRow>("KindRow")!;
            kindSegmented = this.FindControl<Segmented>("KindSegmented")!;
            kindRevert = this.FindControl<RevertButton>("KindRevert")!;
            kindDot = this.FindControl<Ellipse>("KindDot")!;
            entityRow = this.FindControl<FormRow>("EntityRow")!;
            entityGrid = this.FindControl<KitPickGrid>("EntityGrid")!;
            entityValueLine = this.FindControl<StackPanel>("EntityValueLine")!;
            entityValueLineIcon = this.FindControl<Image>("EntityValueLineIcon")!;
            entityValueLineText = this.FindControl<TextBlock>("EntityValueLineText")!;
            entityPopUp = this.FindControl<PopUp>("EntityPopUp")!;
            entityRevert = this.FindControl<RevertButton>("EntityRevert")!;
            entityDot = this.FindControl<Ellipse>("EntityDot")!;
            optionsRow = this.FindControl<FormRow>("OptionsRow")!;
            stackedBox = this.FindControl<CheckBox>("StackedBox")!;
            ownBeltBox = this.FindControl<CheckBox>("OwnBeltBox")!;
            noCountRow = this.FindControl<FormRow>("NoCountRow")!;
            noDataPanel = this.FindControl<StatePanel>("NoDataPanel")!;
            countRule = this.FindControl<Border>("CountRule")!;
            countGroup = this.FindControl<InspectorGroup>("CountGroup")!;
            errorBlock = this.FindControl<NoticeBlock>("ErrorBlock")!;
            warningBlock = this.FindControl<NoticeBlock>("WarningBlock")!;
            modeRow = this.FindControl<FormRow>("ModeRow")!;
            modeSegmented = this.FindControl<Segmented>("ModeSegmented")!;
            countRow = this.FindControl<FormRow>("CountRow")!;
            countStepper = this.FindControl<Stepper>("CountStepper")!;
            countStepper.Width = StepperWidths.Fixed;
            needsRow = this.FindControl<FormRow>("NeedsRow")!;
            needsValue = this.FindControl<TextBlock>("NeedsValue")!;
            showLinkButton = ResearchSourceBar.NewMiniButton("Show Link");
            showLinkButton.IsVisible = false;
            showLinkButton.VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center;
            this.FindControl<StackPanel>("NeedsPanel")!.Children.Add(showLinkButton);
            rateValue = this.FindControl<TextBlock>("RateValue")!;
            networkRule = this.FindControl<Border>("NetworkRule")!;
            networkGroup = this.FindControl<InspectorGroup>("NetworkGroup")!;
            shortBlock = this.FindControl<NoticeBlock>("ShortBlock")!;
            networkValue = this.FindControl<TextBlock>("NetworkValue")!;
            figureRow = this.FindControl<FormRow>("FigureRow")!;
            figureValue = this.FindControl<TextBlock>("FigureValue")!;
            showNetworkButton = ResearchSourceBar.NewMiniButton("Show Network");
            showNetworkButton.VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center;
            AutomationProperties.SetName(showNetworkButton, "Show Network");
            this.FindControl<StackPanel>("NetworkPanel")!.Children.Add(showNetworkButton);
            showNetworkButton.Click += (_, _) => ViewModel?.ShowNetworkCommand.Execute(null);
            kindReadOnlyText = new TextBlock { Theme = KitTheme("Kit.Text"), VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center };
            kindReadOnlyText.Classes.Add("callout");
            kindReadOnly = new StackPanel { Name = "KindReadOnly", Orientation = Avalonia.Layout.Orientation.Horizontal, Spacing = 6, IsVisible = false, Children = { kindReadOnlyText } };
            ((Panel)kindRow.Content!).Children.Add(kindReadOnly);

            modeSegmented.Items.Add("Auto");
            modeSegmented.Items.Add("Fixed");
            AutomationProperties.SetName(kindSegmented, "Transport");
            AutomationProperties.SetName(entityGrid, "Belt");
            AutomationProperties.SetName(stackedBox, "Stacked");
            AutomationProperties.SetName(ownBeltBox, "Own belt");
            AutomationProperties.SetName(showLinkButton, "Show Link");

            var openPresetsButton = new Button { Content = "Open Presets…", Theme = KitTheme("Kit.Button") };
            ButtonRow.SetRole(openPresetsButton, ButtonRowRole.Other);
            openPresetsButton.Click += (_, _) => OpenPresetsRequested?.Invoke(this, EventArgs.Empty);
            noDataPanel.Buttons = new ButtonRow { Theme = KitTheme("Kit.ButtonRow"), Items = { openPresetsButton } };

            kindSegmented.PropertyChanged += (_, e) => {
                if (!applying && e.Property == Segmented.SelectedIndexProperty && ViewModel is not null)
                    ViewModel.SelectedKindIndex = kindSegmented.SelectedIndex;
            };
            modeSegmented.PropertyChanged += (_, e) => {
                if (!applying && e.Property == Segmented.SelectedIndexProperty && ViewModel is not null)
                    ViewModel.ModeIndex = modeSegmented.SelectedIndex;
            };
            countStepper.PropertyChanged += (_, e) => {
                if (!applying && e.Property == Stepper.ValueProperty && ViewModel is not null)
                    ViewModel.FixedCount = (int)Math.Round(countStepper.Value);
            };
            stackedBox.IsCheckedChanged += (_, _) => {
                if (!applying && ViewModel is not null)
                    ViewModel.Stacked = stackedBox.IsChecked == true;
            };
            ownBeltBox.IsCheckedChanged += (_, _) => {
                if (!applying && ViewModel is not null)
                    ViewModel.OwnBelt = ownBeltBox.IsChecked == true;
            };
            kindRevert.Click += (_, _) => RevertAndFocus(ViewModel?.RevertKindCommand, kindSegmented);
            entityRevert.Click += (_, _) => RevertAndFocus(ViewModel?.SelectedKind == TransportKind.Pumped ? ViewModel.RevertPumpCommand : ViewModel?.RevertBeltCommand, entityGrid);
            kindRow.AddHandler(InputElement.KeyDownEvent, (object? _, KeyEventArgs e) => RevertOnKey(e, () => ViewModel?.IsKindOverridden == true, () => ViewModel!.RevertKindCommand.Execute(null)), RoutingStrategies.Tunnel);
            entityRow.AddHandler(InputElement.KeyDownEvent, (object? _, KeyEventArgs e) => RevertOnKey(e, () => ViewModel?.IsEntityOverridden == true, () => {
                if (ViewModel!.SelectedKind == TransportKind.Pumped)
                    ViewModel.RevertPumpCommand.Execute(null);
                else
                    ViewModel.RevertBeltCommand.Execute(null);
            }), RoutingStrategies.Tunnel);
            entityGrid.ChooseRequested += (_, index) => {
                if (ViewModel is null || index < 0 || index >= ViewModel.EntityCells.Count)
                    return;
                PickEntity(ViewModel.EntityCells[index]);
            };
            entityPopUp.Command = new RelayCommand<string>(name => {
                PickGridItem? item = ViewModel?.EntityCells.FirstOrDefault(i => i.Name == name);
                if (item is not null)
                    PickEntity(item);
            });
            showLinkButton.Click += (_, _) => ViewModel?.ShowLinkCommand.Execute(null);
        }

        private void PickEntity(PickGridItem item) {
            if (ViewModel is null)
                return;
            if (ViewModel.SelectedKind == TransportKind.Pumped)
                ViewModel.PickPump(item);
            else
                ViewModel.PickBelt(item);
        }

        private static void RevertOnKey(KeyEventArgs e, Func<bool> overridden, Action revert) {
            if (!LocalChords.IsRevertRow(e, Chrome.Current) || !overridden())
                return;
            revert();
            e.Handled = true;
        }

        private static void RevertAndFocus(System.Windows.Input.ICommand? command, Control focusTarget) {
            command?.Execute(null);
            focusTarget.Focus(NavigationMethod.Tab);
        }

        public void Bind(LinkId id, GraphViewer viewer) {
            if (ViewModel is not null && ViewModel.Id == id && ReferenceEquals(boundViewer, viewer)) {
                Refresh();
                return;
            }
            Unbind();
            boundViewer = viewer;
            ViewModel = new LinkSegmentViewModel(viewer.Session, id, nodeId => viewer.NodeElementDictionary.TryGetValue(nodeId, out var element) ? element.NodeName : "");
            ViewModel.Refreshed += OnRefreshed;
            ViewModel.ShowLinkRequested += (_, partner) => ShowLinkRequested?.Invoke(this, partner);
            ViewModel.NetworkRequested += (_, network) => ShowNetworkRequested?.Invoke(this, network);
            Refresh();
        }

        private GraphViewer? boundViewer;

        public void Unbind() {
            if (ViewModel is null)
                return;
            ViewModel.Refreshed -= OnRefreshed;
            entityGrid.Slots.Clear();
            entityValueLineIcon.Source = null;
            entityPopUp.Icon = null;
            entityPopUp.Items.Clear();
            entityPopUp.ItemIcons.Clear();
            ViewModel.Dispose();
            ViewModel = null;
            boundViewer = null;
        }

        private void OnRefreshed(object? sender, EventArgs e) {
            Apply();
            Refreshed?.Invoke(this, EventArgs.Empty);
        }

        public void Refresh() => ViewModel?.Refresh();

        public bool FocusKind() {
            InputElement? target = kindSegmented.Focusable ? kindSegmented
                : kindSegmented.GetVisualDescendants().OfType<InputElement>().FirstOrDefault(c => c.Focusable && KeyboardNavigation.GetIsTabStop(c));
            return target?.Focus(NavigationMethod.Tab) == true;
        }

        private void Apply() {
            if (ViewModel is not LinkSegmentViewModel vm)
                return;
            applying = true;
            try {
                rateValue.Text = vm.RateText;
                rateValue.Classes.Set("error", vm.RateIsShort);
                SyncKinds(vm);
                SyncNetwork(vm);
                SyncEntity(vm);
                SyncOptions(vm);
                SyncCount(vm);
            } finally {
                applying = false;
            }
        }

        private void SyncKinds(LinkSegmentViewModel vm) {
            if (!kindSegmented.Items.SequenceEqual(vm.KindItems)) {
                kindSegmented.Items.Clear();
                foreach (string item in vm.KindItems)
                    kindSegmented.Items.Add(item);
            }
            kindSegmented.SelectedIndex = vm.SelectedKindIndex;
            kindRow.Note = vm.KindNote;
            kindRow.IsEmphasized = vm.IsKindOverridden;
            kindDot.Opacity = vm.IsKindOverridden ? 1 : 0;
            kindRevert.IsReserved = !vm.IsKindOverridden;
            AutomationProperties.SetHelpText(kindSegmented, vm.KindHelp);
            AutomationProperties.SetName(kindRevert, "Use graph default transport");
            AutomationProperties.SetHelpText(kindRevert, "Sets it back to " + vm.KindHelp["Graph default: ".Length..^1] + ".");
        }

        private void SyncNetwork(LinkSegmentViewModel vm) {
            kindSegmented.IsVisible = !vm.IsNetworkLink;
            kindReadOnly.IsVisible = vm.IsNetworkLink;
            networkRule.IsVisible = vm.IsNetworkLink;
            networkGroup.IsVisible = vm.IsNetworkLink;
            if (!vm.IsNetworkLink)
                return;
            bool trains = vm.SelectedKind == TransportKind.Train;
            kindReadOnlyText.Text = vm.SelectedKind.ToString();
            string glyph = NetworkGlyphs.KindKey(trains, 14);
            if (glyph != kindGlyphKey) {
                kindGlyphKey = glyph;
                if (kindReadOnly.Children.Count > 1)
                    kindReadOnly.Children.RemoveAt(0);
                kindReadOnly.Children.Insert(0, NetworkGlyphs.Create(glyph, "Foreman.Color.TextSecondary"));
            }
            networkGroup.Header = vm.NetworkGroupTitle;
            shortBlock.IsVisible = vm.ShortText is not null;
            shortBlock.Text = vm.ShortText;
            networkValue.Text = vm.NetworkName;
            figureRow.IsVisible = vm.ShowsFigure;
            figureRow.Label = vm.FigureLabel;
            figureRow.Note = vm.FigureNote;
            figureRow.SpokenLabel = vm.FigureSpoken;
            figureValue.Text = vm.FigureText;
        }

        private void SyncEntity(LinkSegmentViewModel vm) {
            entityRow.IsVisible = vm.ShowsEntity;
            noCountRow.IsVisible = vm.NoCountNote is not null;
            noCountRow.Note = vm.NoCountNote;
            noDataPanel.IsVisible = vm.ShowsNoData;
            noDataPanel.Headline = vm.NoDataHeadline;
            noDataPanel.Sentence = vm.NoDataSentence;
            if (!vm.ShowsEntity)
                return;
            entityRow.Label = vm.EntityLabel;
            entityGrid.GroupLabel = vm.EntityGroupName;
            AutomationProperties.SetName(entityGrid, vm.EntityGroupName);
            PickGridItem? current = vm.SelectedEntity;
            InspectorChoiceRows.UpdateChoiceRow(this, entityRow, entityGrid, entityValueLine, entityValueLineIcon, entityValueLineText, entityPopUp,
                vm.EntityCells, current, vm.EntityWarning ?? "", includeNone: false, spokenName: item => item.Name + ", " + item.Subtitle);
            if (vm.EntityCells.Count == 0)
                entityValueLineText.Text = "None";
            entityRow.Note = vm.EntityNote;
            entityRow.NoteSuffix = null;
            entityRow.IsEmphasized = vm.IsEntityOverridden;
            entityDot.Opacity = vm.IsEntityOverridden ? 1 : 0;
            entityRevert.IsReserved = !vm.IsEntityOverridden;
            AutomationProperties.SetName(entityRevert, vm.EntityRevertName);
            AutomationProperties.SetHelpText(entityRevert, vm.EntityRevertHelp);
        }

        private void SyncOptions(LinkSegmentViewModel vm) {
            optionsRow.IsVisible = vm.ShowsOptions;
            stackedBox.IsChecked = vm.Stacked;
            ownBeltBox.IsChecked = vm.OwnBelt;
            optionsRow.Note = vm.ShowsOptions ? vm.StackedNote : null;
            optionsRow.NoteIsWarning = vm.StackedNoteIsWarning;
            AutomationProperties.SetHelpText(stackedBox, vm.StackedNote);
        }

        private void SyncCount(LinkSegmentViewModel vm) {
            countGroup.IsVisible = vm.ShowsCountGroup;
            countRule.IsVisible = vm.ShowsCountGroup;
            countGroup.Header = vm.CountGroupTitle;
            errorBlock.IsVisible = vm.ErrorText is not null;
            errorBlock.Text = vm.ErrorText;
            warningBlock.IsVisible = vm.WarningText is not null;
            warningBlock.Text = vm.WarningText;
            modeRow.IsVisible = vm.ShowsMode;
            modeSegmented.SelectedIndex = vm.ModeIndex;
            modeRow.SpokenLabel = vm.ModeName;
            countRow.IsVisible = vm.ShowsMode && vm.IsFixed;
            countRow.Label = vm.CountLabel;
            countRow.Note = vm.FixedNote;
            countStepper.Maximum = vm.CountMaximum;
            countStepper.Value = vm.FixedCount;
            countStepper.SpokenUnit = vm.SelectedKind == TransportKind.Pumped
                ? (vm.FixedCount == 1 ? "pump" : "pumps")
                : (vm.FixedCount == 1 ? "lane" : "lanes");
            needsRow.IsVisible = vm.ShowsNeeds;
            needsRow.Note = vm.NeedsNote;
            needsValue.Text = vm.NeedsText;
            needsValue.Classes.Set("error", vm.NeedsIsError);
            needsValue.Classes.Set("stale", vm.NeedsIsStale && !vm.NeedsIsError);
            needsRow.SpokenLabel = vm.NeedsSpoken;
            showLinkButton.IsVisible = vm.PartnerLinkId is not null;
            AutomationProperties.SetHelpText(showLinkButton, LinkSegmentViewModel.ShowLinkHelp);
        }

        private static ControlTheme KitTheme(string key) {
            Application.Current!.TryGetResource(key, null, out object? theme);
            return theme as ControlTheme ?? throw new InvalidOperationException($"LinkSegmentView: kit theme '{key}' not found.");
        }
    }
}
