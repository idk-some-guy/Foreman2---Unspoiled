using Avalonia;
using Avalonia.Automation;
using Avalonia.Automation.Peers;
using Avalonia.Automation.Provider;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Markup.Xaml;
using Avalonia.Media.Imaging;
using Avalonia.Styling;
using Avalonia.VisualTree;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.Input;
using Foreman.DataCaching;
using Foreman.DataCaching.DataTypes;
using Foreman.Graph;
using Foreman.Models;
using Foreman.App.Canvas;
using Foreman.Kit;
using Foreman.Kit.Appearance;
using Foreman.Kit.Composites;
using Foreman.Kit.Controls;
using Foreman.Kit.Platform;
using Foreman.App.Menus;
using Foreman.App.ViewModels;
using Foreman.App.Views.Networks;
using Foreman.App.Views.Research;
using Foreman.Models.Networks;
using SkiaSharp;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Windows.Input;

namespace Foreman.App.Views.Inspector {
    public partial class InspectorView : UserControl {
        private readonly Dictionary<SKBitmap, Bitmap> bakedIconCache = [];
        private readonly Dictionary<SKBitmap, Bitmap> qualityIconCache = [];
        private readonly IdentityRow identityRow;
        private readonly Image identityIcon;
        private readonly TextBlock identityName;
        private readonly TextBlock identitySubtitle;
        private readonly StackPanel qualityRow;
        private readonly PopUp qualityMiniSelect;
        private readonly ContentControl segmentHost;
        private readonly Border identityBox;
        private readonly Grid identityGrid;
        private readonly NetworksListView networksList;
        private bool showedNetworkBody;
        private bool showedList;
        private readonly NetworkSegmentView networkSegmentView;
        private readonly NetworkNodeSegmentView networkNodeSegmentView;
        private readonly Avalonia.Controls.Shapes.Path identityGlyph;
        private readonly Button networksBackButton;
        private readonly SplitDivider widthDivider;
        private readonly FlowSegmentView flowSegmentView;
        private readonly RecipeSegmentView recipeSegmentView;
        private readonly LinkSegmentView linkSegmentView;
        private InspectorViewModel? boundViewModel;

        private GraphViewer? inspectedViewer;

        public GraphViewer? Viewer {
            get => inspectedViewer;
            set {
                inspectedViewer = value;
                Refresh();
            }
        }

        public Action? RequestRedraw { get; set; }

        public event EventHandler<double>? WidthCommitted;

        public event EventHandler? OpenPresetsRequested;
        public event EventHandler<LinkId>? ShowLinkRequested;
        public event EventHandler<NodeId>? ShowNodeRequested;
        public event EventHandler<IReadOnlyList<NodeId>>? SelectNodesRequested;
        public event EventHandler<IRecipeNodeViewModel>? PickAnotherRecipeRequested;
        public event EventHandler<PullItemRequest>? PullItemRequested;

        public event EventHandler<ProductionGraph.RateUnit>? RateUnitChanged;

        public InspectorView() {
            InitializeComponent();
            identityRow = this.FindControl<IdentityRow>("IdentityRow")!;
            identityIcon = this.FindControl<Image>("IdentityIcon")!;
            identityName = this.FindControl<TextBlock>("IdentityName")!;
            identitySubtitle = this.FindControl<TextBlock>("IdentitySubtitle")!;
            TrimmedTooltip.SetEnabled(identitySubtitle, true);
            qualityRow = this.FindControl<StackPanel>("QualityRow")!;
            qualityMiniSelect = this.FindControl<PopUp>("QualityMiniSelect")!;
            qualityMiniSelect.Command = new RelayCommand<string>(PickQualityByName);
            segmentHost = this.FindControl<ContentControl>("SegmentHost")!;
            identityBox = this.FindControl<Border>("IdentityBox")!;
            identityGrid = this.FindControl<Grid>("IdentityGrid")!;
            networksList = this.FindControl<NetworksListView>("NetworksList")!;
            widthDivider = this.FindControl<SplitDivider>("WidthDivider")!;
            widthDivider.ValueCommitted += (_, value) => WidthCommitted?.Invoke(this, value);
            identityGlyph = NetworkGlyphs.Create("Kit.Glyph.Train.17", "Foreman.Color.Text");
            networksBackButton = ResearchSourceBar.NewMiniButton("Networks");
            networksBackButton.Content = new StackPanel {
                Orientation = Avalonia.Layout.Orientation.Horizontal, Spacing = 4,
                Children = { NetworkGlyphs.CreateFilled("Kit.Glyph.Chevron.10", "Foreman.Color.TextSecondary"), new TextBlock { Text = "Networks", VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center } },
            };
            ((Avalonia.Controls.Shapes.Path)((StackPanel)networksBackButton.Content).Children[0]).RenderTransform = new Avalonia.Media.RotateTransform(90);
            networksBackButton.VerticalAlignment = Avalonia.Layout.VerticalAlignment.Top;
            networksBackButton.IsVisible = false;
            AutomationProperties.SetName(networksBackButton, "Networks");
            AutomationProperties.SetHelpText(networksBackButton, "Back to the networks list");
            networksBackButton.Click += (_, _) => ReturnToList();
            Grid.SetColumn(networksBackButton, 3);
            identityGrid.ColumnDefinitions = ColumnDefinitions.Parse("Auto,10,*,Auto");
            identityGrid.Children.Add(networksBackButton);

            //The compiled XAML name scope is sealed after InitializeComponent, so controls built in code register into this scope instead.
            flowSegmentView = new FlowSegmentView { Name = "FlowSegment" };
            flowSegmentView.TowerChanged += OnFlowTowerChanged;
            recipeSegmentView = new RecipeSegmentView { Name = "RecipeSegment" };
            recipeSegmentView.OpenPresetsRequested += (_, _) => OpenPresetsRequested?.Invoke(this, EventArgs.Empty);
            recipeSegmentView.PickAnotherRecipeRequested += (_, node) => PickAnotherRecipeRequested?.Invoke(this, node);
            recipeSegmentView.RateUnitChanged += (_, unit) => RateUnitChanged?.Invoke(this, unit);
            recipeSegmentView.SiloChanged += (_, _) => {
                if (boundViewModel?.Node is IRocketSiloNodeViewModel siloNode)
                    UpdateIdentityText(siloNode);
            };
            recipeSegmentView.QualitySwitched += (_, _) => {
                UpdateLayout();
                FocusFirstControl();
            };
            flowSegmentView.RateUnitChanged += (_, unit) => RateUnitChanged?.Invoke(this, unit);
            linkSegmentView = new LinkSegmentView { Name = "LinkSegment" };
            linkSegmentView.OpenPresetsRequested += (_, _) => OpenPresetsRequested?.Invoke(this, EventArgs.Empty);
            linkSegmentView.ShowLinkRequested += (_, partner) => ShowLinkRequested?.Invoke(this, partner);
            linkSegmentView.Refreshed += (_, _) => UpdateLinkIdentity();
            networkSegmentView = new NetworkSegmentView { Name = "NetworkSegment" };
            networkSegmentView.OpenPresetsRequested += (_, _) => OpenPresetsRequested?.Invoke(this, EventArgs.Empty);
            networkSegmentView.NodeRequested += (_, id) => ShowNodeRequested?.Invoke(this, id);
            networkSegmentView.Refreshed += (_, _) => UpdateNetworkIdentity();
            networkSegmentView.Removed += (_, _) => boundViewModel?.BackToList();
            networkNodeSegmentView = new NetworkNodeSegmentView { Name = "NetworkNodeSegment" };
            networkNodeSegmentView.NetworkRequested += (_, network) => boundViewModel?.OpenNetwork(network, fromList: false);
            networkNodeSegmentView.PullRequested += (_, request) => PullItemRequested?.Invoke(this, request);
            networkNodeSegmentView.Refreshed += (_, _) => UpdateNetworkNodeIdentity();
            linkSegmentView.ShowNetworkRequested += (_, network) => boundViewModel?.OpenNetwork(network, fromList: false);
            networksList.OpenRequested += (_, network) => OpenNetworkBody(network);
            networksList.SelectNodesRequested += (_, ids) => SelectNodesRequested?.Invoke(this, ids);
            AddHandler(KeyDownEvent, OnInspectorKeyDown);
            AddHandler(KeyDownEvent, OnInspectorChordTunnel, Avalonia.Interactivity.RoutingStrategies.Tunnel);
            var scope = new NameScope();
            scope.Register("IdentityRow", identityRow);
            scope.Register("IdentityIcon", identityIcon);
            scope.Register("IdentityName", identityName);
            scope.Register("IdentitySubtitle", identitySubtitle);
            scope.Register("QualityRow", qualityRow);
            scope.Register("QualityMiniSelect", qualityMiniSelect);
            scope.Register("SegmentHost", segmentHost);
            scope.Register("IdentityBox", identityBox);
            scope.Register("IdentityGrid", identityGrid);
            scope.Register("NetworksList", networksList);
            scope.Register("NetworkSegment", networkSegmentView);
            scope.Register("NetworkNodeSegment", networkNodeSegmentView);
            scope.Register("InspectorScroller", this.FindControl<Control>("InspectorScroller")!);
            scope.Register("SeveralLinksState", this.FindControl<Control>("SeveralLinksState")!);
            scope.Register("FlowSegment", flowSegmentView);
            scope.Register("RecipeSegment", recipeSegmentView);
            scope.Register("LinkSegment", linkSegmentView);
            NameScope.SetNameScope(this, scope);

            DataContextChanged += (_, _) => BindViewModel();
            DetachedFromVisualTree += (_, _) => DisposeBakedIcons();
            BindViewModel();

            ThemeAware.Attach(this, () => {
                DisposeBakedIcons();
                Refresh();
            });
        }

        private void DisposeBakedIcons() {
            foreach (Bitmap bitmap in bakedIconCache.Values)
                bitmap.Dispose();
            bakedIconCache.Clear();
            foreach (Bitmap bitmap in qualityIconCache.Values)
                bitmap.Dispose();
            qualityIconCache.Clear();
        }

        private void InitializeComponent() => AvaloniaXamlLoader.Load(this);

        private void BindViewModel() {
            if (boundViewModel is not null)
                boundViewModel.PropertyChanged -= OnViewModelPropertyChanged;
            boundViewModel = DataContext as InspectorViewModel;
            if (boundViewModel is not null)
                boundViewModel.PropertyChanged += OnViewModelPropertyChanged;
            Refresh();
        }

        private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e) {
            if (e.PropertyName is nameof(InspectorViewModel.Node) or nameof(InspectorViewModel.Segment) or nameof(InspectorViewModel.Link) or nameof(InspectorViewModel.OpenedNetwork))
                Refresh();
        }

        private void Refresh() {
            if (inspectedViewer is not null)
                networksList.Bind(inspectedViewer);
            bool networkBody = boundViewModel?.OpenedNetwork is not null;
            bool listHome = boundViewModel is { ShowsNetworksList: true };
            if (networkBody && showedList)
                FadeIn(segmentHost);
            else if (listHome && showedNetworkBody)
                FadeIn(networksList);
            showedNetworkBody = networkBody;
            showedList = listHome;
            if (boundViewModel?.OpenedNetwork is Network network) {
                linkSegmentView.Unbind();
                networkNodeSegmentView.Unbind();
                RefreshNetwork(network);
                return;
            }
            networkSegmentView.Unbind();
            identityBox.Child = identityIcon;
            networksBackButton.IsVisible = false;
            if (boundViewModel?.Link is INodeLinkViewModel link) {
                networkNodeSegmentView.Unbind();
                RefreshLink(link);
                return;
            }
            linkSegmentView.Unbind();
            INodeViewModel? node = boundViewModel?.Node;
            if (node is INetworkNodeViewModel networkNode && Viewer is GraphViewer nodeViewer) {
                SetQualityMiniSelect(null);
                RefreshNetworkNode(networkNode, nodeViewer);
                return;
            }
            networkNodeSegmentView.Unbind();
            if (node is null) {
                identityIcon.Source = null;
                identityName.Text = "";
                identitySubtitle.Text = "";
                segmentHost.Content = null;
                SetQualityMiniSelect(null);
                AutomationProperties.SetName(identityRow, null);
                identityRow.AccessibleValue = null;
                return;
            }

            (_, _, SKBitmap? icon) = Describe(node);
            identityIcon.Source = icon is null ? null : GetOrBakeIcon(icon);
            UpdateIdentityText(node);

            bool recipeActive = boundViewModel!.Segment == InspectorSegment.Recipe;

            if (Viewer is not GraphViewer viewer) {
                segmentHost.Content = null;
                SetQualityMiniSelect(null);
            } else if (recipeActive && node is IRecipeNodeViewModel recipeNode && viewer.Context.DCache is DataCache cache) {
                recipeSegmentView.Bind(recipeNode, viewer, cache, RequestRedraw);
                segmentHost.Content = recipeSegmentView;
                SetQualityMiniSelect(recipeSegmentView.ViewModel);
            } else if (!recipeActive) {
                flowSegmentView.Bind(node, viewer, RequestRedraw);
                segmentHost.Content = flowSegmentView;
                SetQualityMiniSelect(null);
            } else {
                segmentHost.Content = null;
                SetQualityMiniSelect(null);
            }
        }

        private static void FadeIn(Control control) {
            control.Transitions = null;
            if (Motion.ReduceMotion) {
                control.Opacity = 1;
                return;
            }
            control.Opacity = 0;
            control.Transitions = Motion.Transition(TransitionKind.CrossFade, Motion.CrossFadeDuration);
            Dispatcher.UIThread.Post(() => control.Opacity = 1, DispatcherPriority.Render);
        }

        private void RefreshNetwork(Network network) {
            SetQualityMiniSelect(null);
            if (Viewer is not GraphViewer viewer) {
                segmentHost.Content = null;
                return;
            }
            identityBox.Child = identityGlyph;
            networksBackButton.IsVisible = boundViewModel!.OpenedFromList;
            networkSegmentView.Bind(network, viewer, viewer.Context.DCache?.PresetName ?? "");
            segmentHost.Content = networkSegmentView;
            UpdateNetworkIdentity();
        }

        private void RefreshNetworkNode(INetworkNodeViewModel node, GraphViewer viewer) {
            identityBox.Child = identityGlyph;
            networkNodeSegmentView.Bind(node.Id, viewer);
            segmentHost.Content = networkNodeSegmentView;
            UpdateNetworkNodeIdentity();
        }

        private void UpdateNetworkNodeIdentity() {
            if (networkNodeSegmentView.ViewModel is not NetworkNodeSegmentViewModel vm)
                return;
            identityGlyph.Data = Application.Current!.TryGetResource(vm.GlyphKey, null, out object? geometry) ? geometry as Avalonia.Media.Geometry : null;
            identityName.Text = vm.Title;
            identitySubtitle.Text = vm.Subtitle;
            AutomationProperties.SetName(identityRow, vm.AccessibleLabel);
            identityRow.AccessibleValue = vm.Subtitle;
        }

        private void UpdateNetworkIdentity() {
            if (networkSegmentView.ViewModel is not NetworkSegmentViewModel vm)
                return;
            identityGlyph.Data = Application.Current!.TryGetResource(vm.GlyphKey, null, out object? geometry) ? geometry as Avalonia.Media.Geometry : null;
            identityName.Text = vm.Title;
            identitySubtitle.Text = vm.Subtitle;
            AutomationProperties.SetName(identityRow, vm.AccessibleLabel);
            identityRow.AccessibleValue = vm.Subtitle;
        }

        private void OpenNetworkBody(Network network) {
            boundViewModel?.OpenNetwork(network, fromList: true);
            UpdateLayout();
            FocusFirstControl();
        }

        private void ReturnToList() {
            if (boundViewModel?.OpenedNetwork is not Network network)
                return;
            boundViewModel.BackToList();
            UpdateLayout();
            networksList.Select(network);
            networksList.FocusList();
        }

        private void OnInspectorChordTunnel(object? sender, KeyEventArgs e) {
            if (Chrome.Current != UiChrome.Mac && e.Key != Key.Escape)
                OnInspectorKeyDown(sender, e);
        }

        private void OnInspectorKeyDown(object? sender, KeyEventArgs e) {
            if (e.Handled || boundViewModel is not { OpenedFromList: true, HasNetwork: true })
                return;
            if ((e.Key == Key.Escape && e.KeyModifiers == KeyModifiers.None) || LocalChords.BackToNetworks(Chrome.Current).Any(g => g.Key == e.Key && g.KeyModifiers == e.KeyModifiers)) {
                ReturnToList();
                e.Handled = true;
            }
        }

        public bool FocusNetworksList() => networksList.FocusList();

        internal NetworksListView NetworksListControl => networksList;
        internal NetworkSegmentView NetworkSegmentControl => networkSegmentView;
        internal NetworkNodeSegmentView NetworkNodeSegmentControl => networkNodeSegmentView;
        internal Button NetworksBackButton => networksBackButton;

        private void RefreshLink(INodeLinkViewModel link) {
            SetQualityMiniSelect(null);
            if (Viewer is not GraphViewer viewer) {
                segmentHost.Content = null;
                return;
            }
            linkSegmentView.Bind(link.Id, viewer);
            segmentHost.Content = linkSegmentView;
            UpdateLinkIdentity();
        }

        private void UpdateLinkIdentity() {
            if (linkSegmentView.ViewModel is not LinkSegmentViewModel vm)
                return;
            identityIcon.Source = vm.ItemIcon is null ? null : GetOrBakeIcon(vm.ItemIcon);
            identityName.Text = vm.Title;
            identitySubtitle.Text = vm.Subtitle;
            AutomationProperties.SetName(identityRow, vm.AccessibleLabel);
            identityRow.AccessibleValue = vm.Subtitle;
        }

        private void UpdateIdentityText(INodeViewModel node) {
            (string name, string subtitle, _) = Describe(node);
            identityName.Text = name;
            identitySubtitle.Text = subtitle;
            AutomationProperties.SetName(identityRow, name);
            identityRow.AccessibleValue = subtitle;
        }

        private void OnFlowTowerChanged(object? sender, EventArgs e) {
            if (boundViewModel?.Node is INodeViewModel node)
                UpdateIdentityText(node);
        }

        private void SetQualityMiniSelect(RecipeSegmentViewModel? recipeViewModel) {
            bool shows = recipeViewModel?.ShowsQuality ?? false;
            qualityRow.IsVisible = shows;
            qualityMiniSelect.IsVisible = shows;
            qualityMiniSelect.Items.Clear();
            qualityMiniSelect.ItemIcons.Clear();
            if (recipeViewModel is null) {
                qualityMiniSelect.Icon = null;
                return;
            }
            foreach (PickGridItem option in recipeViewModel.QualityOptions) {
                qualityMiniSelect.Items.Add(option.Name);
                qualityMiniSelect.ItemIcons.Add(option.Icon);
            }
            qualityMiniSelect.SelectedItem = recipeViewModel.CurrentQualityName;
            SKBitmap? icon = recipeViewModel.CurrentQualityIcon;
            qualityMiniSelect.Icon = icon is null ? null : IconBaker.GetOrBake(qualityIconCache, icon, QualityIconSize);
        }

        private void PickQualityByName(string? name) {
            PickGridItem? item = recipeSegmentView.ViewModel?.QualityOptions.FirstOrDefault(i => i.Name == name);
            if (item is null)
                return;
            recipeSegmentView.ViewModel!.PickQuality(item);
            Refresh();
        }

        public bool FocusFirstControl() {
            InputElement? first = this.GetVisualDescendants().OfType<InputElement>()
                .FirstOrDefault(c => c.Focusable && KeyboardNavigation.GetIsTabStop(c) && c.IsEffectivelyEnabled && c.IsEffectivelyVisible);
            return first?.Focus(NavigationMethod.Tab) == true;
        }

        public bool FocusNetworkNode() => segmentHost.Content == networkNodeSegmentView && networkNodeSegmentView.FocusNetwork();

        public bool FocusSilo() => segmentHost.Content == recipeSegmentView && recipeSegmentView.FocusCargo();

        public bool FocusLinkKind() => segmentHost.Content == linkSegmentView && linkSegmentView.FocusKind();

        public void RefreshSegment() {
            if (segmentHost.Content == flowSegmentView)
                flowSegmentView.Refresh();
            else if (segmentHost.Content == recipeSegmentView)
                recipeSegmentView.Refresh();
            else if (segmentHost.Content == linkSegmentView)
                linkSegmentView.Refresh();
            else if (segmentHost.Content == networkNodeSegmentView)
                networkNodeSegmentView.Refresh();
        }

        private static (string Name, string Subtitle, SKBitmap? Icon) Describe(INodeViewModel node) => node switch {
            IRocketSiloNodeViewModel silo => (
                silo.HasCargo ? "Rocket launch" : silo.BaseRecipe.FriendlyName ?? "",
                SiloSegmentViewModel.SubtitleFor(silo.CargoItems.Count),
                silo.HasCargo && silo.SelectedAssembler.Icon is { } siloIcon && !ReferenceEquals(siloIcon, DataCache.UnknownIcon) ? siloIcon : silo.BaseRecipe.Icon),
            IRecipeNodeViewModel recipe => (
                recipe.BaseRecipe.FriendlyName ?? "",
                $"Recipe node · {recipe.SelectedAssembler.Assembler.FriendlyName}{QualitySuffix(recipe.SelectedAssembler.Quality)}",
                recipe.BaseRecipe.Icon),
            ISupplierNodeViewModel supplier => (supplier.SuppliedItem.FriendlyName ?? "", "Supplier node", supplier.SuppliedItem.Icon),
            IConsumerNodeViewModel consumer => (consumer.ConsumedItem.FriendlyName ?? "", "Consumer node", consumer.ConsumedItem.Icon),
            IPassthroughNodeViewModel passthrough => (passthrough.PassthroughItem.FriendlyName ?? "", "Passthrough node", passthrough.PassthroughItem.Icon),
            ISpoilNodeViewModel spoil => (spoil.InputItem.FriendlyName ?? "", "Spoil node", spoil.InputItem.Icon),
            IPlantNodeViewModel plant => (plant.Seed.FriendlyName ?? "",
                plant.Tower is AssemblerQualityPair tower ? $"Plant node · {tower.Assembler.FriendlyName}{QualitySuffix(tower.Quality)}" : "Plant node",
                plant.Seed.Icon),
            _ => ("", "", null),
        };

        private static string QualitySuffix(IQuality quality) =>
            quality.PrevQuality is null ? "" : $" ({quality.FriendlyName})";

        private const int IdentityIconSize = 17;
        private const int QualityIconSize = 16;

        private Bitmap GetOrBakeIcon(SKBitmap icon) => IconBaker.GetOrBake(bakedIconCache, icon, IdentityIconSize);

        private static ControlTheme KitTheme(string key) {
            Application.Current!.TryGetResource(key, null, out object? theme);
            return theme as ControlTheme ?? throw new InvalidOperationException($"InspectorView: kit theme '{key}' not found.");
        }
    }

    internal sealed class IdentityRow : Border {
        public static readonly StyledProperty<string?> AccessibleValueProperty =
            AvaloniaProperty.Register<IdentityRow, string?>(nameof(AccessibleValue));

        public string? AccessibleValue {
            get => GetValue(AccessibleValueProperty);
            set => SetValue(AccessibleValueProperty, value);
        }

        protected override AutomationPeer OnCreateAutomationPeer() => new IdentityRowAutomationPeer(this);

        private sealed class IdentityRowAutomationPeer(IdentityRow owner) : ControlAutomationPeer(owner), IValueProvider {
            protected override AutomationControlType GetAutomationControlTypeCore() => AutomationControlType.Group;
            bool IValueProvider.IsReadOnly => true;
            string? IValueProvider.Value => owner.AccessibleValue;
            void IValueProvider.SetValue(string? value) { }
        }
    }
}
