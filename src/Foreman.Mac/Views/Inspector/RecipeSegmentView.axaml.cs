using Avalonia;
using Avalonia.Controls;
using Avalonia.Markup.Xaml;
using Avalonia.Media.Imaging;
using Avalonia.Styling;
using CommunityToolkit.Mvvm.Input;
using Foreman.Mac;
using Foreman.DataCaching;
using Foreman.Graph;
using Foreman.Mac.Canvas;
using Foreman.Mac.Kit.Composites;
using Foreman.Mac.Kit.Controls;
using Foreman.Mac.ViewModels;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using SkiaSharp;
using KitPickGrid = Foreman.Mac.Kit.Composites.PickGrid;

namespace Foreman.Mac.Views.Inspector {
    public partial class RecipeSegmentView : UserControl {
        private readonly Segmented rateMode;
        private readonly PopUp rateUnitPopUp;
        private readonly KitPickGrid assemblerChoiceGrid;
        private readonly StackPanel assemblerValueLine;
        private readonly Image assemblerValueLineIcon;
        private readonly TextBlock assemblerValueLineText;
        private readonly PopUp assemblerFallbackPopUp;
        private readonly FormRow assemblerRow;
        private readonly KitPickGrid fuelChoiceGrid;
        private readonly StackPanel fuelValueLine;
        private readonly Image fuelValueLineIcon;
        private readonly TextBlock fuelValueLineText;
        private readonly PopUp fuelFallbackPopUp;
        private readonly FormRow fuelRow;
        private readonly KitPickGrid beaconChoiceGrid;
        private readonly StackPanel beaconValueLine;
        private readonly Image beaconValueLineIcon;
        private readonly TextBlock beaconValueLineText;
        private readonly PopUp beaconFallbackPopUp;
        private readonly FormRow beaconRow;
        private readonly KitPickGrid equippedGrid;
        private readonly KitPickGrid moduleOptionsGrid;
        private readonly KitPickGrid equippedBeaconGrid;
        private readonly KitPickGrid beaconModuleOptionsGrid;
        private readonly InspectorGroup beaconGroup;
        private readonly InspectorGroup inserterGroup;
        private readonly Border inserterRule;
        private readonly StackPanel inserterRows;
        private readonly TextBlock inserterFootnote;
        private readonly StatePanel inserterNoDataPanel;
        private readonly List<InputInserterRow> inserterRowViews = [];
        private readonly StatePanel recipeErrorPanel;
        private readonly Button pickAnotherRecipeButton;
        private readonly InspectorGroup rateGroup;
        private readonly Border rateRule;
        private readonly FormRow buildingsRow;
        private readonly SiloGroups silo = new();
        private readonly Image recipeQualityIcon;
        private readonly Button switchQualityButton;
        private readonly Dictionary<SKBitmap, Bitmap> qualityIconCache = [];
        private GraphViewer? boundViewer;
        private bool lastHasBeacon;

        public RecipeSegmentViewModel? ViewModel { get; private set; }

        public event EventHandler? OpenPresetsRequested;
        public event EventHandler<IRecipeNodeViewModel>? PickAnotherRecipeRequested;

        public event EventHandler? QualitySwitched;

        public event EventHandler? SiloChanged;

        public event EventHandler<ProductionGraph.RateUnit>? RateUnitChanged;

        public RecipeSegmentView() {
            InitializeComponent();
            rateMode = this.FindControl<Segmented>("RateMode")!;
            rateMode.Items.Add("Auto");
            rateMode.Items.Add("Fixed");
            rateUnitPopUp = this.FindControl<PopUp>("RateUnitPopUp")!;
            foreach (string option in MainWindow.RateUnitOptions)
                rateUnitPopUp.Items.Add(option);

            assemblerRow = this.FindControl<FormRow>("AssemblerRow")!;
            assemblerChoiceGrid = this.FindControl<KitPickGrid>("AssemblerChoiceGrid")!;
            assemblerValueLine = this.FindControl<StackPanel>("AssemblerValueLine")!;
            assemblerValueLineIcon = this.FindControl<Image>("AssemblerValueLineIcon")!;
            assemblerValueLineText = this.FindControl<TextBlock>("AssemblerValueLineText")!;
            assemblerFallbackPopUp = this.FindControl<PopUp>("AssemblerFallbackPopUp")!;

            fuelRow = this.FindControl<FormRow>("FuelRow")!;
            fuelChoiceGrid = this.FindControl<KitPickGrid>("FuelChoiceGrid")!;
            fuelValueLine = this.FindControl<StackPanel>("FuelValueLine")!;
            fuelValueLineIcon = this.FindControl<Image>("FuelValueLineIcon")!;
            fuelValueLineText = this.FindControl<TextBlock>("FuelValueLineText")!;
            fuelFallbackPopUp = this.FindControl<PopUp>("FuelFallbackPopUp")!;

            beaconRow = this.FindControl<FormRow>("BeaconRow")!;
            beaconChoiceGrid = this.FindControl<KitPickGrid>("BeaconChoiceGrid")!;
            beaconValueLine = this.FindControl<StackPanel>("BeaconValueLine")!;
            beaconValueLineIcon = this.FindControl<Image>("BeaconValueLineIcon")!;
            beaconValueLineText = this.FindControl<TextBlock>("BeaconValueLineText")!;
            beaconFallbackPopUp = this.FindControl<PopUp>("BeaconFallbackPopUp")!;

            equippedGrid = this.FindControl<KitPickGrid>("EquippedGrid")!;
            moduleOptionsGrid = this.FindControl<KitPickGrid>("ModuleOptionsGrid")!;
            equippedBeaconGrid = this.FindControl<KitPickGrid>("EquippedBeaconGrid")!;
            beaconModuleOptionsGrid = this.FindControl<KitPickGrid>("BeaconModuleOptionsGrid")!;
            beaconGroup = this.FindControl<InspectorGroup>("BeaconGroup")!;
            inserterGroup = this.FindControl<InspectorGroup>("InserterGroup")!;
            inserterRule = this.FindControl<Border>("InserterRule")!;
            inserterRows = this.FindControl<StackPanel>("InserterRows")!;
            inserterFootnote = this.FindControl<TextBlock>("InserterFootnote")!;
            inserterNoDataPanel = this.FindControl<StatePanel>("InserterNoDataPanel")!;
            var inserterPresetsButton = new Button { Content = "Open Presets…", Theme = KitTheme("Kit.Button") };
            ButtonRow.SetRole(inserterPresetsButton, ButtonRowRole.Other);
            inserterPresetsButton.Click += (_, _) => OpenPresetsRequested?.Invoke(this, EventArgs.Empty);
            inserterNoDataPanel.Buttons = new ButtonRow { Theme = KitTheme("Kit.ButtonRow"), Items = { inserterPresetsButton } };
            recipeErrorPanel = this.FindControl<StatePanel>("RecipeErrorPanel")!;
            rateGroup = this.FindControl<InspectorGroup>("RateGroup")!;
            rateRule = this.FindControl<Border>("RateRule")!;
            buildingsRow = this.FindControl<FormRow>("BuildingsRow")!;
            this.FindControl<StackPanel>("Sections")!.Children.InsertRange(2, silo.Sections);
            silo.OpenPresetsRequested += (_, _) => OpenPresetsRequested?.Invoke(this, EventArgs.Empty);
            recipeQualityIcon = this.FindControl<Image>("RecipeQualityIcon")!;
            switchQualityButton = this.FindControl<Button>("SwitchQualityButton")!;
            switchQualityButton.Click += (_, _) => {
                ViewModel?.SwitchToLowestQuality();
                QualitySwitched?.Invoke(this, EventArgs.Empty);
            };
            var openPresetsButton = new Button { Content = "Open Presets…", Theme = KitTheme("Kit.Button") };
            ButtonRow.SetRole(openPresetsButton, ButtonRowRole.Other);
            openPresetsButton.Click += (_, _) => OpenPresetsRequested?.Invoke(this, EventArgs.Empty);
            pickAnotherRecipeButton = new Button { Content = "Pick Another Recipe…", Theme = KitTheme("Kit.Button") };
            ButtonRow.SetRole(pickAnotherRecipeButton, ButtonRowRole.Default);
            pickAnotherRecipeButton.Click += (_, _) => { if (ViewModel is not null) PickAnotherRecipeRequested?.Invoke(this, ViewModel.Node); };
            recipeErrorPanel.Buttons = new ButtonRow { Theme = KitTheme("Kit.ButtonRow"), Items = { openPresetsButton, pickAnotherRecipeButton } };
            rateMode.PropertyChanged += RateMode_PropertyChanged;
            rateUnitPopUp.Command = new RelayCommand<string>(PickRateUnitByName);

            assemblerChoiceGrid.ChooseRequested += (_, index) => {
                if (ViewModel is null || index < 0 || index >= ViewModel.AssemblerOptions.Count)
                    return;
                ViewModel.PickAssembler(ViewModel.AssemblerOptions[index]);
            };
            assemblerFallbackPopUp.Command = new RelayCommand<string>(name => {
                PickGridItem? item = ViewModel?.AssemblerOptions.FirstOrDefault(i => i.Name == name);
                if (item is not null)
                    ViewModel?.PickAssembler(item);
            });

            fuelChoiceGrid.ChooseRequested += (_, index) => {
                if (ViewModel is null || index < 0 || index >= ViewModel.FuelOptions.Count)
                    return;
                ViewModel.PickFuel(ViewModel.FuelOptions[index]);
            };
            fuelFallbackPopUp.Command = new RelayCommand<string>(name => {
                PickGridItem? item = ViewModel?.FuelOptions.FirstOrDefault(i => i.Name == name);
                if (item is not null)
                    ViewModel?.PickFuel(item);
            });

            beaconChoiceGrid.ChooseRequested += (_, index) => {
                if (ViewModel is null)
                    return;
                if (index == 0) {
                    ViewModel.ClearBeacon();
                    return;
                }
                int optionIndex = index - 1;
                if (optionIndex >= 0 && optionIndex < ViewModel.BeaconOptions.Count)
                    ViewModel.PickBeacon(ViewModel.BeaconOptions[optionIndex]);
            };
            beaconFallbackPopUp.Command = new RelayCommand<string>(name => {
                if (ViewModel is null)
                    return;
                if (name == NoBeaconName) {
                    ViewModel.ClearBeacon();
                    return;
                }
                PickGridItem? item = ViewModel.BeaconOptions.FirstOrDefault(i => i.Name == name);
                if (item is not null)
                    ViewModel.PickBeacon(item);
            });

            equippedGrid.ChooseRequested += (_, _) => moduleOptionsGrid.Focus();
            equippedGrid.Cleared += EquippedGrid_Cleared;
            equippedGrid.PropertyChanged += (_, e) => {
                if (e.Property == KitPickGrid.SelectedIndexProperty)
                    InspectorChoiceRows.UpdateOptionsAvailability(equippedGrid, moduleOptionsGrid);
            };
            moduleOptionsGrid.CellClicked += ModuleOptionsGrid_CellClicked;
            equippedBeaconGrid.ChooseRequested += (_, _) => beaconModuleOptionsGrid.Focus();
            equippedBeaconGrid.Cleared += EquippedBeaconGrid_Cleared;
            equippedBeaconGrid.PropertyChanged += (_, e) => {
                if (e.Property == KitPickGrid.SelectedIndexProperty)
                    InspectorChoiceRows.UpdateOptionsAvailability(equippedBeaconGrid, beaconModuleOptionsGrid);
            };
            beaconModuleOptionsGrid.CellClicked += BeaconModuleOptionsGrid_CellClicked;

            DetachedFromVisualTree += (_, _) => {
                Detach();
                recipeQualityIcon.Source = null;
                foreach (Bitmap bitmap in qualityIconCache.Values)
                    bitmap.Dispose();
                qualityIconCache.Clear();
            };
        }

        private void InitializeComponent() => AvaloniaXamlLoader.Load(this);

        private const string NoBeaconName = "No beacon";
        private const int QualityIconSize = 16;

        internal void Bind(IRecipeNodeViewModel node, GraphViewer viewer, DataCache cache, Action? requestRedraw = null) {
            Detach();
            boundViewer = viewer;
            ViewModel = new RecipeSegmentViewModel(node, viewer, cache, requestRedraw);
            DataContext = ViewModel;
            rateMode.SelectedIndex = ViewModel.IsFixedRate ? 1 : 0;
            rateUnitPopUp.SelectedItem = MainWindow.RateUnitOptions[(int)viewer.Graph.SelectedRateUnit];
            lastHasBeacon = ViewModel.HasBeacon;
            beaconGroup.IsExpanded = lastHasBeacon;
            //A stale SelectedIndex aims the next option click at a slot never picked for this node.
            equippedGrid.SelectedIndex = -1;
            equippedGrid.FocusedIndex = -1;
            moduleOptionsGrid.SelectedIndex = -1;
            moduleOptionsGrid.FocusedIndex = -1;
            equippedBeaconGrid.SelectedIndex = -1;
            equippedBeaconGrid.FocusedIndex = -1;
            beaconModuleOptionsGrid.SelectedIndex = -1;
            beaconModuleOptionsGrid.FocusedIndex = -1;
            InspectorChoiceRows.SyncSlots(equippedGrid, ViewModel.EquippedModules, ViewModel.ModuleSlotCount);
            InspectorChoiceRows.SyncSlots(moduleOptionsGrid, ViewModel.ModuleOptions, ViewModel.ModuleOptions.Count);
            InspectorChoiceRows.SyncSlots(equippedBeaconGrid, ViewModel.EquippedBeaconModules, ViewModel.BeaconModuleSlotCount);
            InspectorChoiceRows.SyncSlots(beaconModuleOptionsGrid, ViewModel.BeaconModuleOptions, ViewModel.BeaconModuleOptions.Count);
            InspectorChoiceRows.UpdateOptionsAvailability(equippedGrid, moduleOptionsGrid);
            InspectorChoiceRows.UpdateOptionsAvailability(equippedBeaconGrid, beaconModuleOptionsGrid);
            UpdateChoiceRows();
            ViewModel.PropertyChanged += OnRecipeViewModelPropertyChanged;
            ViewModel.InsertersRefreshed += OnInsertersRefreshed;
            if (ViewModel.Silo is { } siloViewModel)
                siloViewModel.Refreshed += OnSiloRefreshed;
            ApplySilo();
            SyncInserters();
            viewer.Session.NodeValuesUpdated += OnNodeValuesUpdated;
        }

        internal SiloGroups SiloSections => silo;
        internal FormRow BuildingsRow => buildingsRow;
        internal Button RecipePickButton => pickAnotherRecipeButton;
        internal InspectorGroup RateGroup => rateGroup;

        internal bool FocusCargo() => ViewModel?.Silo is { HasCargo: true } && silo.FocusCargo();

        private void OnSiloRefreshed(object? sender, EventArgs e) {
            ApplySilo();
            SiloChanged?.Invoke(this, EventArgs.Empty);
        }

        private void ApplySilo() {
            if (ViewModel?.Silo is not { } vm) {
                silo.Unbind();
                rateGroup.IsVisible = true;
                rateRule.IsVisible = true;
                buildingsRow.Label = "Buildings";
                pickAnotherRecipeButton.IsVisible = true;
                return;
            }
            silo.Apply(vm);
            rateGroup.IsVisible = !vm.HasCargo;
            rateRule.IsVisible = !vm.HasCargo;
            buildingsRow.Label = "Silos";
            pickAnotherRecipeButton.IsVisible = false;
        }

        internal void Refresh() {
            ViewModel?.Refresh();
            if (ViewModel is null)
                return;
            rateMode.SelectedIndex = ViewModel.IsFixedRate ? 1 : 0;
            if (boundViewer is not null)
                rateUnitPopUp.SelectedItem = MainWindow.RateUnitOptions[(int)boundViewer.Graph.SelectedRateUnit];
        }

        private void RateMode_PropertyChanged(object? sender, AvaloniaPropertyChangedEventArgs e) {
            if (e.Property == Segmented.SelectedIndexProperty && ViewModel is not null)
                ViewModel.IsFixedRate = rateMode.SelectedIndex == 1;
        }

        private void PickRateUnitByName(string? name) {
            if (boundViewer is null || name is null)
                return;
            int index = Array.IndexOf(MainWindow.RateUnitOptions, name);
            if (index < 0)
                return;
            RateUnitChanged?.Invoke(this, (ProductionGraph.RateUnit)index);
        }

        private void EquippedGrid_Cleared(object? sender, int index) {
            if (ViewModel is null || index < 0 || index >= ViewModel.EquippedModules.Count)
                return;
            ViewModel.RemoveEquippedModule(ViewModel.EquippedModules[index]);
            InspectorChoiceRows.RetargetArmAfterDelete(equippedGrid);
        }

        private void ModuleOptionsGrid_CellClicked(object? sender, int index) {
            if (ViewModel is null || index < 0 || index >= ViewModel.ModuleOptions.Count)
                return;
            ViewModel.EquipModuleAt(ViewModel.ModuleOptions[index], equippedGrid.SelectedIndex);
            equippedGrid.SelectedIndex = -1;
        }

        private void EquippedBeaconGrid_Cleared(object? sender, int index) {
            if (ViewModel is null || index < 0 || index >= ViewModel.EquippedBeaconModules.Count)
                return;
            ViewModel.RemoveEquippedBeaconModule(ViewModel.EquippedBeaconModules[index]);
            InspectorChoiceRows.RetargetArmAfterDelete(equippedBeaconGrid);
        }

        private void BeaconModuleOptionsGrid_CellClicked(object? sender, int index) {
            if (ViewModel is null || index < 0 || index >= ViewModel.BeaconModuleOptions.Count)
                return;
            ViewModel.EquipBeaconModuleAt(ViewModel.BeaconModuleOptions[index], equippedBeaconGrid.SelectedIndex);
            equippedBeaconGrid.SelectedIndex = -1;
        }

        //A live {Binding HasBeacon} would re-push on every RefreshComputed and undo a manual collapse.
        private void OnRecipeViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e) {
            if (ViewModel is not null) {
                InspectorChoiceRows.SyncSlots(equippedGrid, ViewModel.EquippedModules, ViewModel.ModuleSlotCount);
                InspectorChoiceRows.SyncSlots(moduleOptionsGrid, ViewModel.ModuleOptions, ViewModel.ModuleOptions.Count);
                InspectorChoiceRows.SyncSlots(equippedBeaconGrid, ViewModel.EquippedBeaconModules, ViewModel.BeaconModuleSlotCount);
                InspectorChoiceRows.SyncSlots(beaconModuleOptionsGrid, ViewModel.BeaconModuleOptions, ViewModel.BeaconModuleOptions.Count);
                InspectorChoiceRows.UpdateOptionsAvailability(equippedGrid, moduleOptionsGrid);
                InspectorChoiceRows.UpdateOptionsAvailability(equippedBeaconGrid, beaconModuleOptionsGrid);
                UpdateChoiceRows();
            }
            if (e.PropertyName != nameof(RecipeSegmentViewModel.HasBeacon) || ViewModel is null || ViewModel.HasBeacon == lastHasBeacon)
                return;
            lastHasBeacon = ViewModel.HasBeacon;
            beaconGroup.IsExpanded = lastHasBeacon;
        }

        private void UpdateChoiceRows() {
            if (ViewModel is null)
                return;
            recipeQualityIcon.Source = ViewModel.RecipeQualityIcon is SKBitmap qualityIcon ? IconBaker.GetOrBake(qualityIconCache, qualityIcon, QualityIconSize) : null;
            InspectorChoiceRows.UpdateChoiceRow(this, assemblerRow, assemblerChoiceGrid, assemblerValueLine, assemblerValueLineIcon, assemblerValueLineText,
                assemblerFallbackPopUp, ViewModel.AssemblerOptions, ViewModel.SelectedAssembler,
                "No enabled building crafts this recipe.", includeNone: false, statsSuffix: ViewModel.AssemblerStats,
                oneCandidateNote: "The only building that crafts this recipe.");
            InspectorChoiceRows.UpdateChoiceRow(this, fuelRow, fuelChoiceGrid, fuelValueLine, fuelValueLineIcon, fuelValueLineText,
                fuelFallbackPopUp, ViewModel.FuelOptions, ViewModel.SelectedFuel,
                "No enabled fuel burns in this building.", includeNone: false);
            InspectorChoiceRows.UpdateChoiceRow(this, beaconRow, beaconChoiceGrid, beaconValueLine, beaconValueLineIcon, beaconValueLineText,
                beaconFallbackPopUp, ViewModel.BeaconOptions, ViewModel.SelectedBeacon,
                "No beacon is enabled in this preset.", includeNone: true, noneName: NoBeaconName);
        }

        private void OnNodeValuesUpdated(object? sender, EventArgs e) => Refresh();

        private void Detach() {
            if (boundViewer is not null)
                boundViewer.Session.NodeValuesUpdated -= OnNodeValuesUpdated;
            boundViewer = null;
            if (ViewModel is not null) {
                ViewModel.PropertyChanged -= OnRecipeViewModelPropertyChanged;
                ViewModel.InsertersRefreshed -= OnInsertersRefreshed;
                if (ViewModel.Silo is { } siloViewModel)
                    siloViewModel.Refreshed -= OnSiloRefreshed;
                ViewModel.Detach();
            }
            ClearInserterRows();
        }

        private void ClearInserterRows() {
            foreach (InputInserterRow row in inserterRowViews)
                row.Unbind();
            inserterRowViews.Clear();
            inserterRows.Children.Clear();
        }

        private void OnInsertersRefreshed(object? sender, EventArgs e) => SyncInserters();

        internal InspectorGroup InserterGroup => inserterGroup;
        internal IReadOnlyList<InputInserterRow> InserterRows => inserterRowViews;
        internal StatePanel InserterNoDataPanel => inserterNoDataPanel;
        internal TextBlock InserterFootnote => inserterFootnote;

        private void SyncInserters() {
            if (ViewModel is null)
                return;
            IReadOnlyList<InputInserterViewModel> inputs = ViewModel.InserterInputs;
            bool visible = inputs.Count > 0;
            inserterGroup.IsVisible = visible;
            inserterRule.IsVisible = visible;
            if (!inserterRowViews.Select(r => r.ViewModel).SequenceEqual(inputs)) {
                ClearInserterRows();
                foreach (InputInserterViewModel input in inputs) {
                    var row = new InputInserterRow(input);
                    inserterRowViews.Add(row);
                    inserterRows.Children.Add(row);
                }
            }
            bool noData = visible && inputs[0].ShowsNoData;
            inserterNoDataPanel.IsVisible = noData;
            inserterFootnote.IsVisible = !noData;
            if (noData) {
                inserterNoDataPanel.Headline = inputs[0].NoDataHeadline;
                inserterNoDataPanel.Sentence = inputs[0].NoDataSentence;
            }
            foreach (InputInserterRow row in inserterRowViews) {
                row.IsVisible = !noData;
                row.Apply();
            }
        }

        private static ControlTheme KitTheme(string key) {
            Application.Current!.TryGetResource(key, null, out object? theme);
            return theme as ControlTheme ?? throw new InvalidOperationException($"RecipeSegmentView: kit theme '{key}' not found.");
        }
    }
}
