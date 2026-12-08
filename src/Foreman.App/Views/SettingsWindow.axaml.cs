using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Markup.Xaml;
using Avalonia.Markup.Xaml.MarkupExtensions;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Styling;
using Avalonia.Platform;
using Avalonia.VisualTree;
using Foreman;
using Foreman.DataCaching;
using Foreman.DataCaching.DataTypes;
using Foreman.DataCaching.Storage;
using Foreman.App;
using Foreman.App.Canvas;
using Foreman.App.Canvas.Elements;
using Foreman.Kit.Appearance;
using Foreman.Kit.Composites;
using Foreman.Kit.Controls;
using Foreman.App.Services;
using Foreman.App.ViewModels;
using Foreman.App.Views.Sheets;
using Foreman.Models;
using SkiaSharp;
using Foreman.Kit.Platform;
using Foreman.App.Menus;
using Foreman.App.Platform;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using DrawingPoint = System.Drawing.Point;
using TabStrip = Foreman.Kit.Controls.TabStrip;
using TabStripItem = Foreman.Kit.Controls.TabStripItem;

namespace Foreman.App.Views {
    public partial class SettingsWindow : Window, IThemeAware {
        public sealed class SettingsWindowOptions(DataCache cache) {
            public DataCache DCache { get; } = cache;
            public List<Preset>? Presets { get; set; } = [];
            public Preset? SelectedPreset { get; set; }
            public HashSet<IDataObjectBase> EnabledObjects { get; set; } = [];

            public string? LastSaveFileLocation { get; set; }
        }

        private readonly Settings.PresetsTab presetsTab = new();
        private readonly Settings.EnabledObjectsTab enabledObjectsTab = new();
        private readonly Settings.GeneralTab generalTab = new();
        private readonly Settings.AdvancedTab advancedTab = new();
        private readonly Settings.AnnotationsTab annotationsTab = new();
        private readonly Settings.AppearanceTab appearanceTab = new();

        private static readonly string[] PaneNames = ["Presets", "Enabled Objects", "General", "Advanced", "Annotations", "Appearance"];
        private static readonly string[] PaneGlyphKeys = [
            "Kit.Glyph.Settings.Presets.18", "Kit.Glyph.Settings.EnabledObjects.18", "Kit.Glyph.Settings.General.18",
            "Kit.Glyph.Settings.Advanced.18", "Kit.Glyph.Settings.Annotations.18", "Kit.Glyph.Settings.Appearance.18",
        ];

        private readonly TabStrip paneStrip;
        private readonly UserControl[] tabControls;
        private readonly ContentControl tabBody;
        private readonly TextBlock footerText;
        private readonly DockPanel footerRow;
        private readonly Button restoreDefaultsButton;
        private int activeTabIndex = -1;

        private readonly List<EnabledObjectsListItem> unfilteredAssemblerList = [];
        private readonly List<EnabledObjectsListItem> unfilteredMinerList = [];
        private readonly List<EnabledObjectsListItem> unfilteredPowerList = [];
        private readonly List<EnabledObjectsListItem> unfilteredBeaconList = [];
        private readonly List<EnabledObjectsListItem> unfilteredModuleList = [];
        private readonly List<EnabledObjectsListItem> unfilteredRecipeList = [];
        private readonly List<EnabledObjectsListItem> unfilteredQualityList = [];

        //Dedups baked icons by source SKBitmap reference, same intent as upstream's EnabledObjectsIconIndex
        //(reference §5) - many recipes/items share the one prototype bitmap.
        private readonly Dictionary<SKBitmap, Bitmap> bakedIconCache = [];

        private const double FixedWidth = 520, FixedHeight = 480, MaxResizableWidth = 900, MaxResizableHeight = 760;
        private const double LinuxMinWidth = 688, LinuxMinHeight = 480, LinuxMaxWidth = 1068, LinuxMaxHeight = 760, SidebarCaptionGap = 8;
        private readonly UiChrome chrome = Chrome.Current;
        private readonly List<SidebarRow> sidebarRows = [];
        private readonly List<TextBlock> sidebarCaptions = [];
        private double appliedScale = 1;
        private AppSettings? appSettings;

        private bool IsLinux => chrome != UiChrome.Mac;

        public SettingsWindowOptions Options { get; }

        public SettingsViewModel ViewModel { get; }

        //Injectable seam for "Load from save" (mirrors MainWindow.SettingsService): defaults to the real
        //settings.json when unset, so tests can point it at a temp-directory-scoped instance instead.
        public SettingsService? SettingsService { get; set; }

        public AppSettings? Settings {
            get => appSettings;
            set {
                appSettings = value;
                if (IsLinux)
                    ApplyLinuxSize();
            }
        }

        public SettingsSession? Session { get; set; }

        internal event Action? ReloadRequested;
        internal void RequestReload() => ReloadRequested?.Invoke();

        //Test-only seam: lets a test supply the delete confirmation answer without a real modal dialog.
        internal Func<Preset, Task<bool>>? DeleteConfirmationStub { get; set; }

        public SettingsWindow() : this(new SettingsWindowOptions(new DataCache(false))) {
        }

        public SettingsWindow(SettingsWindowOptions options) {
            InitializeComponent();
            ChromeClasses.Apply(this);
            if (IsLinux)
                FrameBarControl = WindowFrame.Install(this, chrome == UiChrome.Gnome ? "Preferences" : "Configure", PaneNames[0], growWindow: false);
            Options = options;
            ViewModel = new SettingsViewModel();
            DataContext = ViewModel;

            tabBody = this.FindControl<ContentControl>("TabBody")!;
            footerText = this.FindControl<TextBlock>("FooterText")!;
            footerText.Text = "Foreman 2 · " + AppVersion.VersionedDisplay;
            footerRow = this.FindControl<DockPanel>("FooterRow")!;
            tabBody.AddHandler<FocusChangedEventArgs>(GotFocusEvent, BringFocusedRowIntoView);
            restoreDefaultsButton = this.FindControl<Button>("RestoreDefaultsButton")!;

            paneStrip = this.FindControl<TabStrip>("PaneStrip")!;
            if (IsLinux)
                BuildSidebar();
            else
                for (int i = 0; i < PaneNames.Length; i++)
                    paneStrip.Items.Add(new TabStripItem {
                        Text = PaneNames[i],
                        Glyph = (Geometry)this.FindResource(PaneGlyphKeys[i])!,
                        ToolTip = $"{PaneNames[i]} — ⌘{i + 1}",
                    });
            paneStrip.SelectionChanged += (_, _) => SelectTab(paneStrip.SelectedIndex);
            restoreDefaultsButton.Click += (_, _) => Async.Fire(RestoreDefaultsAsync(), nameof(RestoreDefaultsAsync));
            ViewModel.PropertyChanged += (_, _) => UpdateRestoreDefaults();
            tabControls = [presetsTab, enabledObjectsTab, generalTab, advancedTab, annotationsTab, appearanceTab];

            //DataContext reaches a tab by inheritance only once TabBody.Content attaches it, so an unselected tab needs it set here.
            enabledObjectsTab.DataContext = ViewModel;
            generalTab.DataContext = ViewModel;
            advancedTab.DataContext = ViewModel;
            annotationsTab.DataContext = ViewModel;
            appearanceTab.DataContext = ViewModel;
            generalTab.BindLogistics(Options.DCache, Options.SelectedPreset?.Name ?? Options.DCache.PresetName);

            WirePresetsTab();
            WireEnabledObjectsTab();

            SelectTab(0);
            if (IsLinux)
                ApplyLinuxSize();

            currentPresetLabel.Text = Options.SelectedPreset?.Name;
            TextBlock currentVersion = presetsTab.CurrentPresetVersionTextControl;
            PresetCaption.SetNameTarget(currentVersion, currentPresetLabel);
            PresetCaption.SetPreset(currentVersion, Options.SelectedPreset);

            RefreshPresetList();
            RefreshModList();
            LoadUnfilteredLists();
            SheetHost.For(this);

            AppearanceHub.Current?.Subscribe(this);
            Closed += (_, _) => AppearanceHub.Current?.Unsubscribe(this);
        }

        private void InitializeComponent() => AvaloniaXamlLoader.Load(this);

        public void RefreshTheme() {
            if (WindowScaler.CurrentScale != appliedScale) {
                RecordPaneSize(appliedScale);
                ApplyPaneSize();
            }
        }

        private void SelectTab(int index) {
            if (activeTabIndex == index)
                return;
            if (activeTabIndex >= 0 && !IsLinux)
                RecordPaneSize(appliedScale);
            activeTabIndex = index;
            if (IsLinux)
                SyncSidebar(index);
            else
                paneStrip.SelectedIndex = index;
            tabBody.Content = tabControls[index];
            if (tabControls[index].Content is ScrollViewer paneScroller)
                paneScroller.Offset = default;
            if (FrameBarControl is { } frameBar)
                frameBar.Title = PaneNames[index];
            else if (!IsLinux)
                Title = PaneNames[index];
            if (!IsLinux)
                ApplyPaneSize();
            UpdateRestoreDefaults();
        }

        private void BringFocusedRowIntoView(object? sender, FocusChangedEventArgs e) {
            if (e.NavigationMethod is NavigationMethod.Tab or NavigationMethod.Directional
                && tabBody.Content is UserControl { Content: ScrollViewer } && e.Source is Visual source)
                source.FindAncestorOfType<Kit.Composites.FormRow>(includeSelf: true)?.BringIntoView();
        }

        private static bool IsResizable(int index) => (SettingsPane)index is SettingsPane.EnabledObjects or SettingsPane.Advanced;

        private (double Width, double Height) RememberedSize(int index) {
            (double? width, double? height) = (SettingsPane)index == SettingsPane.EnabledObjects
                ? (Settings?.SettingsEnabledObjectsWidth, Settings?.SettingsEnabledObjectsHeight)
                : (Settings?.SettingsAdvancedWidth, Settings?.SettingsAdvancedHeight);
            return (Math.Clamp(width ?? FixedWidth, FixedWidth, MaxResizableWidth), Math.Clamp(height ?? FixedHeight, FixedHeight, MaxResizableHeight));
        }

        private double HeaderExtraAt(double scale) => chrome == UiChrome.Gnome ? WindowFrame.HeaderBarHeight * scale : 0;

        private (double Width, double Height) RememberedLinuxSize() =>
            (Math.Clamp(appSettings?.LinuxSettingsWidth ?? LinuxMinWidth, LinuxMinWidth, LinuxMaxWidth), Math.Clamp(appSettings?.LinuxSettingsHeight ?? LinuxMinHeight, LinuxMinHeight, LinuxMaxHeight));

        private void ApplyLinuxSize() {
            appliedScale = WindowScaler.CurrentScale;
            double extra = HeaderExtraAt(appliedScale);
            (double width, double height) = RememberedLinuxSize();
            CanResize = true;
            MinWidth = LinuxMinWidth * appliedScale;
            MinHeight = LinuxMinHeight * appliedScale + extra;
            MaxWidth = LinuxMaxWidth * appliedScale;
            MaxHeight = LinuxMaxHeight * appliedScale + extra;
            Width = width * appliedScale;
            Height = height * appliedScale + extra;
        }

        private void RecordLinuxSize(double scale) {
            if (appSettings is not AppSettings settings || ClientSize.Width <= 0 || ClientSize.Height <= 0)
                return;
            double width = Math.Clamp(ClientSize.Width / scale, LinuxMinWidth, LinuxMaxWidth);
            double height = Math.Clamp((ClientSize.Height - HeaderExtraAt(scale)) / scale, LinuxMinHeight, LinuxMaxHeight);
            if ((width, height) == RememberedLinuxSize())
                return;
            (settings.LinuxSettingsWidth, settings.LinuxSettingsHeight) = (width, height);
            Session?.Apply("SettingsPaneSize");
        }

        private void ApplyPaneSize() {
            if (IsLinux) {
                ApplyLinuxSize();
                return;
            }
            appliedScale = WindowScaler.CurrentScale;
            bool resizable = IsResizable(activeTabIndex);
            (double width, double height) = resizable ? RememberedSize(activeTabIndex) : (FixedWidth, FixedHeight);
            CanResize = resizable;
            MinWidth = FixedWidth * appliedScale;
            MinHeight = FixedHeight * appliedScale;
            MaxWidth = (resizable ? MaxResizableWidth : FixedWidth) * appliedScale;
            MaxHeight = (resizable ? MaxResizableHeight : FixedHeight) * appliedScale;
            Width = width * appliedScale;
            Height = height * appliedScale;
        }

        private void RecordPaneSize(double scale) {
            if (IsLinux) {
                RecordLinuxSize(scale);
                return;
            }
            if (!IsResizable(activeTabIndex) || Settings is not AppSettings settings || ClientSize.Width <= 0 || ClientSize.Height <= 0)
                return;
            double width = Math.Clamp(ClientSize.Width / scale, FixedWidth, MaxResizableWidth);
            double height = Math.Clamp(ClientSize.Height / scale, FixedHeight, MaxResizableHeight);
            if ((width, height) == RememberedSize(activeTabIndex))
                return;
            if ((SettingsPane)activeTabIndex == SettingsPane.EnabledObjects)
                (settings.SettingsEnabledObjectsWidth, settings.SettingsEnabledObjectsHeight) = (width, height);
            else
                (settings.SettingsAdvancedWidth, settings.SettingsAdvancedHeight) = (width, height);
            Session?.Apply("SettingsPaneSize");
        }

        private void BuildSidebar() {
            this.FindControl<Border>("PaneStripBar")!.IsVisible = false;
            Border sidebar = this.FindControl<Border>("PaneSidebar")!;
            sidebar.IsVisible = true;
            var list = this.FindControl<StackPanel>("PaneSidebarList")!;
            list.AddHandler(KeyDownEvent, OnSidebarKeyDown);
            var rowTheme = (ControlTheme)this.FindResource("Kit.SidebarRow")!;
            var textTheme = (ControlTheme)this.FindResource("Kit.Text")!;
            for (int i = 0; i < PaneNames.Length; i++) {
                int index = i;
                string chord = ShortcutText.Format(new KeyGesture(Key.D1 + i, LocalChords.PaneDigit(chrome)), chrome);
                var row = new SidebarRow {
                    Theme = rowTheme,
                    Label = PaneNames[i],
                    Glyph = (Geometry)this.FindResource(PaneGlyphKeys[i].Replace(".18", ".16", StringComparison.Ordinal))!,
                };
                ToolTip.SetTip(row, $"{PaneNames[i]} ({chord})");
                row.GotFocus += (_, _) => SelectTab(index);
                var caption = new TextBlock { Theme = textTheme, Text = chord, HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Right, VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center, Margin = new Thickness(0, 0, 16, 0), IsHitTestVisible = false };
                caption.Classes.Add("caption");
                caption.Classes.Add("tertiary");
                AutomationProperties.SetAccessibilityView(caption, AccessibilityView.Raw);
                TextBlock? rowLabel = null;
                void Reserve() {
                    if (rowLabel is not null)
                        rowLabel.Margin = new Thickness(0, 0, caption.Bounds.Width + SidebarCaptionGap, 0);
                }
                caption.PropertyChanged += (_, a) => {
                    if (a.Property == BoundsProperty)
                        Reserve();
                };
                row.TemplateApplied += (_, e) => {
                    rowLabel = e.NameScope.Find<TextBlock>("PART_Label");
                    Reserve();
                };
                sidebarRows.Add(row);
                sidebarCaptions.Add(caption);
                list.Children.Add(new Grid { Children = { row, caption } });
            }
            if (FrameBarControl is { } bar) {
                bar.SidebarTitle = "Preferences";
                bar.Bind(HeaderBar.SidebarWidthProperty, new DynamicResourceExtension("Foreman.Size.BrowserSidebar"));
            }
        }

        private void SyncSidebar(int index) {
            for (int i = 0; i < sidebarRows.Count; i++) {
                sidebarRows[i].IsSelected = i == index;
                KeyboardNavigation.SetIsTabStop(sidebarRows[i], i == index);
            }
        }

        private void OnSidebarKeyDown(object? sender, KeyEventArgs e) {
            if (e.Key is not (Key.Up or Key.Down) || e.KeyModifiers != KeyModifiers.None)
                return;
            e.Handled = true;
            int next = Math.Clamp(activeTabIndex + (e.Key == Key.Down ? 1 : -1), 0, sidebarRows.Count - 1);
            if (next != activeTabIndex)
                sidebarRows[next].Focus(NavigationMethod.Directional);
        }

        private void UpdateRestoreDefaults() {
            var pane = (SettingsPane)activeTabIndex;
            restoreDefaultsButton.IsVisible = SettingsViewModel.HasDefaults(pane);
            restoreDefaultsButton.IsEnabled = !ViewModel.IsAtDefaults(pane);
        }

        private async Task RestoreDefaultsAsync() {
            var pane = (SettingsPane)activeTabIndex;
            if (!await Dialogs.ShowDestructiveConfirmAsync(this, $"Restore the default {PaneNames[activeTabIndex]} settings?",
                    "Every setting in this pane goes back to its original value. You can’t undo this action.", "Restore _Defaults").ConfigureAwait(true))
                return;

            ViewModel.RestoreDefaults(pane);
            UpdateRestoreDefaults();
            if (restoreDefaultsButton.IsEnabled)
                restoreDefaultsButton.Focus();
            else if (tabControls[activeTabIndex].GetVisualDescendants().OfType<InputElement>()
                         .FirstOrDefault(c => c.Focusable && c.IsEffectivelyEnabled && c.IsEffectivelyVisible) is { } first)
                FocusWithoutScrolling(first);
        }

        private static void FocusWithoutScrolling(InputElement target) {
            //Focus raises RequestBringIntoView on the focused control; handling it at the source keeps the offset.
            EventHandler<RequestBringIntoViewEventArgs> keep = static (_, e) => e.Handled = true;
            target.AddHandler(RequestBringIntoViewEvent, keep);
            try {
                target.Focus();
            } finally {
                target.RemoveHandler(RequestBringIntoViewEvent, keep);
            }
        }

        internal void SelectPresetsPane() => SelectTab(0);

        internal void ShowPresetLoadFailure(string presetName) {
            SelectTab(0);
            presetListBox.SelectedItem = Options.Presets?.FirstOrDefault(p => p.Name == presetName);
            modListReadGeneration++;
            modSelectionBox.ItemsSource = null;
            presetsTab.ShowModListFailure(presetName);
        }

        internal TabStrip PaneStripControl => paneStrip;
        internal Border PaneSidebarControl => this.FindControl<Border>("PaneSidebar")!;
        internal IReadOnlyList<SidebarRow> SidebarRows => sidebarRows;
        internal IReadOnlyList<TextBlock> SidebarCaptions => sidebarCaptions;
        internal HeaderBar? FrameBarControl { get; private set; }
        internal int ActiveTabIndex => activeTabIndex;
        internal TextBlock FooterTextControl => footerText;
        internal DockPanel FooterRowControl => footerRow;
        internal Button RestoreDefaultsButtonControl => restoreDefaultsButton;
        internal ContentControl TabBodyControl => tabBody;
        internal void SimulateTabClick(int index) => SelectTab(index);

        internal Settings.GeneralTab GeneralTabControl => generalTab;
        internal Settings.AdvancedTab AdvancedTabControl => advancedTab;
        internal Settings.AnnotationsTab AnnotationsTabControl => annotationsTab;
        internal Settings.AppearanceTab AppearanceTabControl => appearanceTab;
        internal Settings.EnabledObjectsTab EnabledObjectsTabControl => enabledObjectsTab;
        internal Settings.PresetsTab PresetsTabControl => presetsTab;

        protected override void OnKeyDown(KeyEventArgs e) {
            if (e.KeyModifiers == KeyModifiers.Meta && e.Key is >= Key.D1 and <= Key.D6) {
                e.Handled = true;
                if (!SheetHost.For(this).IsOpen)
                    SelectTab(e.Key - Key.D1);
                return;
            }
            if (IsLinux && LocalChords.IsPaneDigit(e.KeyModifiers, chrome) && e.Key is >= Key.D1 and <= Key.D6) {
                e.Handled = true;
                if (!SheetHost.For(this).IsOpen)
                    SelectTab(e.Key - Key.D1);
                return;
            }
            if (e.Key == Key.Escape || (e.Key == Key.W && e.KeyModifiers.HasFlag(KeyModifiers.Meta))) {
                e.Handled = true;
                Close();
                return;
            }
            base.OnKeyDown(e);
        }

        private bool closeConfirmed;

        protected override void OnClosing(WindowClosingEventArgs e) {
            RecordPaneSize(appliedScale);
            if (!closeConfirmed && Session is not null) {
                e.Cancel = true;
                Async.Fire(FlushThenCloseAsync(), nameof(FlushThenCloseAsync));
                return;
            }
            base.OnClosing(e);
        }

        private async Task FlushThenCloseAsync() {
            await Session!.FlushAsync().ConfigureAwait(true);
            closeConfirmed = true;
            Close();
        }

        private TextBlock currentPresetLabel = null!;
        private ListBox modSelectionBox = null!;
        private ListBox presetListBox = null!;

        private void WirePresetsTab() {
            currentPresetLabel = presetsTab.CurrentPresetLabelControl;
            modSelectionBox = presetsTab.ModSelectionBoxControl;
            presetListBox = presetsTab.PresetListBoxControl;

            currentPresetLabel.PointerPressed += (_, _) => presetListBox.SelectedItem = null;

            //Ports UpdatePresetLabel's bold toggle (reference SettingsForm.cs:263-265): bold means "this is
            //still the active preset" - it drops the moment the list picks out a different candidate.
            presetListBox.SelectionChanged += (_, _) => {
                RefreshModList();
                currentPresetLabel.FontWeight = presetListBox.SelectedItem is null ? FontWeight.Bold : FontWeight.Normal;
            };
            presetListBox.DoubleTapped += (_, _) => {
                if (presetListBox.SelectedItem is Preset preset)
                    SelectPreset(preset);
            };
            presetListBox.AddHandler(Control.ContextRequestedEvent, OnPresetListBoxContextRequested);
            presetListBox.AddHandler(InputElement.KeyDownEvent, OnPresetListBoxKeyDown);

            presetsTab.SelectPresetMenuItemControl.Click += (_, _) => {
                if (presetListBox.SelectedItem is Preset preset)
                    SelectPreset(preset);
            };
            presetsTab.UpdatePresetMenuItemControl.Click += (_, _) => {
                if (presetListBox.SelectedItem is Preset preset)
                    Async.Fire(UpdatePresetAsync(preset), nameof(UpdatePresetAsync));
            };
            presetsTab.DeletePresetMenuItemControl.Click += (_, _) => {
                if (presetListBox.SelectedItem is Preset preset)
                    Async.Fire(DeletePresetAsync(preset), nameof(DeletePresetAsync));
            };

            presetsTab.ImportPresetButtonControl.Click += (_, _) => Async.Fire(ShowImportPresetAsync(), nameof(ShowImportPresetAsync));
            presetsTab.ComparePresetsButtonControl.Click += (_, _) => Async.Fire(ShowComparePresetsAsync(), nameof(ShowComparePresetsAsync));
            presetsTab.RetryPresetReadButtonControl.Click += (_, _) => RefreshModList();
        }

        private void RefreshPresetList() {
            presetListBox.ItemsSource = (Options.Presets ?? []).Where(p => !p.IsCurrentlySelected).ToList();
            bool canCompare = PresetComparatorWindow.CanCompare(Options.Presets);
            Button compare = presetsTab.ComparePresetsButtonControl;
            compare.IsEnabled = canCompare;
            ToolTip.SetTip(compare, canCompare ? null : "Import another preset to compare it with this one.");
        }

        private void SelectPreset(Preset preset) {
            Options.SelectedPreset = preset;
            Session?.Apply("PresetSwitch");
            RequestReload();
        }

        internal Func<Preset, Task<PresetInfo>>? PresetInfoReaderStub { get; set; }

        internal Task ModListRead { get; private set; } = Task.CompletedTask;
        private int modListReadGeneration;

        private const string PresetReadErrorMod = "ERROR READING PRESET!";

        private void RefreshModList() => ModListRead = ReadModListAsync(++modListReadGeneration);

        private async Task ReadModListAsync(int generation) {
            Preset? selected = presetListBox.SelectedItem as Preset ?? Options.SelectedPreset;
            modSelectionBox.ItemsSource = null;
            if (selected is null) {
                presetsTab.ShowModList();
                return;
            }

            presetsTab.ShowModListReading();
            PresetInfo info = await (PresetInfoReaderStub?.Invoke(selected) ?? Task.Run(() => PresetProcessor.ReadPresetInfo(selected))).ConfigureAwait(true);
            if (generation != modListReadGeneration)
                return;

            if (info.ModList is null || info.ModList.ContainsKey(PresetReadErrorMod)) {
                presetsTab.ShowModListFailure(selected.Name);
                return;
            }

            var modList = info.ModList.Select(kvp => kvp.Key + "_" + kvp.Value).ToList();
            modList.Sort(StringComparer.Ordinal);
            modSelectionBox.ItemsSource = modList;
            presetsTab.ShowModList();
        }

        private void OnPresetListBoxContextRequested(object? sender, ContextRequestedEventArgs e) {
            if ((e.Source as Visual)?.FindAncestorOfType<ListBoxItem>() is not { DataContext: Preset preset }) {
                e.Handled = true;
                return;
            }

            presetListBox.SelectedItem = preset;
            UpdatePresetMenuCaptionsFor(preset);
        }

        private void OnPresetListBoxKeyDown(object? sender, KeyEventArgs e) {
            if (e.Key != Key.F10 || !e.KeyModifiers.HasFlag(KeyModifiers.Shift) || presetListBox.ContextMenu is not { } menu)
                return;
            if ((e.Source as Visual)?.FindAncestorOfType<ListBoxItem>(includeSelf: true) is not { DataContext: Preset preset } row)
                return;

            e.Handled = true;
            if (menu.IsOpen)
                return;
            presetListBox.SelectedItem = preset;
            UpdatePresetMenuCaptionsFor(preset);
            menu.PlacementTarget = row;
            menu.Open(presetListBox);
        }

        internal void UpdatePresetMenuCaptionsFor(Preset preset) {
            MenuItem selectPresetMenuItem = presetsTab.SelectPresetMenuItemControl;
            MenuItem deletePresetMenuItem = presetsTab.DeletePresetMenuItemControl;
            MenuItem updatePresetMenuItem = presetsTab.UpdatePresetMenuItemControl;
            selectPresetMenuItem.Header = "Use Preset";
            selectPresetMenuItem.IsEnabled = !preset.IsCurrentlySelected;
            updatePresetMenuItem.Header = "Update From Factorio…";
            bool bundled = PresetResolver.BundledPresetNameMatching(preset.Name) is not null;
            updatePresetMenuItem.IsEnabled = !bundled;
            AutomationProperties.SetHelpText(updatePresetMenuItem, bundled ? "Built-in presets update with Foreman." : null);
            deletePresetMenuItem.Header = "Delete Preset";
            deletePresetMenuItem.IsEnabled = !preset.IsDefaultPreset && !preset.IsCurrentlySelected && IsDeletable(preset.Name);
        }

        private static bool IsDeletable(string presetName) =>
            PresetResolver.BundledPresetNameMatching(presetName) is null
            || File.Exists(PresetProcessor.GetUserPresetPath(presetName, ".pjson"));

        private async Task DeletePresetAsync(Preset preset) {
            bool confirmed = await ConfirmDeleteAsync(preset).ConfigureAwait(true);
            if (!confirmed)
                return;

            //File-location policy (docs/upstream-divergences.md): delete only ever targets the user's
            //writable Presets directory - a bundle-shipped preset (read via GetPresetPath's fallback) is
            //never touched here.
            foreach (string extension in new[] { ".pjson", ".json", ".dat" }) {
                string path = PresetProcessor.GetUserPresetPath(preset.Name, extension);
                if (File.Exists(path))
                    File.Delete(path);
            }

            DeletePresetDbRows(preset.Name);

            Options.Presets?.Remove(preset);
            RefreshPresetList();
        }

        private static void DeletePresetDbRows(string presetName) {
            using ForemanDbContext db = ForemanDbContext.Open(StoragePaths.DbPath(PresetProcessor.ResolveUserDataDirectory()));

            if (db.Presets.Find(presetName) is PresetDataRow dataRow)
                db.Presets.Remove(dataRow);

            List<PresetIconRow> iconRows = [.. db.PresetIcons.Where(row => row.PresetName == presetName)];
            db.PresetIcons.RemoveRange(iconRows);
            db.SaveChanges();

            IconStore.RemoveOrphanedBlobs(db);
        }

        private Task<bool> ConfirmDeleteAsync(Preset preset) =>
            DeleteConfirmationStub?.Invoke(preset) ?? Dialogs.ShowDestructiveConfirmAsync(this, $"Delete the preset “{Dialogs.MiddleTruncate(preset.Name)}”?",
                "Its items, recipes, and icons are removed from Foreman. You can’t undo this action.", "_Delete");

        //Test-only seam: lets a test capture a warning dialog's title/message without a real modal window.
        internal Func<string, string, Task>? WarningDialogStub { get; set; }

        private Task ShowWarningAsync(string title, string message) =>
            WarningDialogStub?.Invoke(title, message) ?? Dialogs.ShowWarningAsync(this, title, message);

        internal Func<PresetImportSheet, Task>? ImportPresetDialogStub { get; set; }

        private async Task UpdatePresetAsync(Preset preset) {
            if (!await PresetUpdateFlow.RunAsync(this, preset, ImportPresetDialogStub).ConfigureAwait(true))
                return;

            PresetCaption.RefreshAll(presetsTab);
            RefreshModList();
            if (preset.IsCurrentlySelected)
                RequestReload();
        }

        private async Task ShowImportPresetAsync() {
            var sheet = new PresetImportSheet(Options.Presets ?? []);

            await (ImportPresetDialogStub?.Invoke(sheet) ?? SheetHost.For(this).ShowAsync(sheet)).ConfigureAwait(true);

            if (sheet.ImportStarted)
                GC.Collect(); //a preset export opens a lot of zip files and processes a lot of bitmaps - large mod packs can leave 2GB+ of memory stuck in garbage otherwise.

            if (sheet.DialogResultValue != true || string.IsNullOrEmpty(sheet.NewPresetName))
                return;

            Preset? newPreset = Options.Presets?.FirstOrDefault(p => string.Equals(p.Name, sheet.NewPresetName, StringComparison.OrdinalIgnoreCase));
            if (newPreset is null) {
                newPreset = new Preset(sheet.NewPresetName, isCurrentlySelected: false, isDefaultPreset: false);
                Options.Presets?.Add(newPreset);
                RefreshPresetList();
            }

            if (ReferenceEquals(newPreset, Options.Presets is { Count: > 0 } presets ? presets[0] : null)) {
                Options.SelectedPreset = newPreset;
                RequestReload();
            } else if (await ShowSwitchToImportedPresetConfirmAsync(newPreset).ConfigureAwait(true)) {
                SelectPreset(newPreset);
            }
        }

        //Test-only seam: lets a test supply the "switch to the new preset?" answer without a real modal
        //dialog.
        internal Func<Task<bool>>? ImportSwitchConfirmationStub { get; set; }

        private Task<bool> ShowSwitchToImportedPresetConfirmAsync(Preset preset) =>
            ImportSwitchConfirmationStub?.Invoke() ?? Dialogs.ShowConfirmAsync(this, $"Switch to the new preset “{Dialogs.MiddleTruncate(preset.Name)}”?",
                "The import is saved either way; switching reloads the open graph with this preset’s items and recipes.", "Switch Preset");

        internal Func<List<Preset>, Task>? ComparePresetsDialogStub { get; set; }

        private PresetComparatorWindow? comparatorWindow;

        private Task ShowComparePresetsAsync() {
            if (!presetsTab.ComparePresetsButtonControl.IsEnabled)
                return Task.CompletedTask;

            return ComparePresetsDialogStub?.Invoke(Options.Presets ?? []) ?? RealShowComparePresetsAsync();
        }

        private Task RealShowComparePresetsAsync() {
            if (comparatorWindow is { } existing) {
                existing.Show(this);
                existing.Activate();
                return Task.CompletedTask;
            }

            var window = new PresetComparatorWindow(Options.Presets ?? []) {
                WindowStartupLocation = WindowStartupLocation.Manual,
                Position = Position + new PixelPoint(50, 50),
            };
            window.Closed += (_, _) => {
                if (ReferenceEquals(comparatorWindow, window))
                    comparatorWindow = null;
            };
            comparatorWindow = window;
            window.Show(this);
            return Task.CompletedTask;
        }

        private void WireEnabledObjectsTab() {
            enabledObjectsTab.LoadEnabledFromSaveButtonControl.Click += (_, _) => Async.Fire(ShowLoadFromSaveAsync(), nameof(ShowLoadFromSaveAsync));
            enabledObjectsTab.SetEnabledFromSciencePacksButtonControl.Click += (_, _) => Async.Fire(ShowAssignFromSciencePacksAsync(), nameof(ShowAssignFromSciencePacksAsync));
            enabledObjectsTab.EnableAllButtonControl.Click += (_, _) => EnableAll();
        }

        private IEnumerable<List<EnabledObjectsListItem>> AllUnfilteredLists {
            get {
                yield return unfilteredAssemblerList;
                yield return unfilteredMinerList;
                yield return unfilteredPowerList;
                yield return unfilteredBeaconList;
                yield return unfilteredModuleList;
                yield return unfilteredRecipeList;
                yield return unfilteredQualityList;
            }
        }

        private void LoadUnfilteredLists() {
            LoadUnfilteredList(Options.DCache.Assemblers.Values.Where(PlantTowerRules.IsAssemblerListEntry), unfilteredAssemblerList);
            LoadUnfilteredList(Options.DCache.Assemblers.Values.Where(a => a.EntityType is EntityType.Miner or EntityType.OffshorePump), unfilteredMinerList);
            LoadUnfilteredList(Options.DCache.Assemblers.Values.Where(a => a.EntityType is EntityType.Boiler or EntityType.BurnerGenerator or EntityType.Generator or EntityType.Reactor), unfilteredPowerList);
            LoadUnfilteredList(Options.DCache.Beacons.Values, unfilteredBeaconList);
            LoadUnfilteredList(Options.DCache.Modules.Values, unfilteredModuleList);
            LoadUnfilteredList(Options.DCache.Recipes.Values, unfilteredRecipeList);
            LoadUnfilteredList(Options.DCache.Qualities.Values, unfilteredQualityList, sortByQualityOrder: true);

            foreach (EnabledObjectsListItem item in unfilteredRecipeList)
                if (item.DataObject is IRecipe recipe)
                    item.TooltipContent = new Image { Source = BakeRecipeTooltip(recipe) };

            ViewModel.LoadUnfilteredLists(unfilteredAssemblerList, unfilteredMinerList, unfilteredPowerList,
                unfilteredBeaconList, unfilteredModuleList, unfilteredRecipeList, unfilteredQualityList);
        }

        private void LoadUnfilteredList<T>(IEnumerable<T> origin, List<EnabledObjectsListItem> destination, bool sortByQualityOrder = false) where T : IDataObjectBase {
            IEnumerable<T> ordered = sortByQualityOrder
                ? origin.OrderByDescending(o => o.Available).ThenBy(o => (IDataObjectBase)o)
                : origin.OrderByDescending(o => o.Available).ThenBy(o => o.FriendlyName);

            foreach (T dataObject in ordered) {
                var item = new EnabledObjectsListItem(dataObject, GetOrBakeIcon(dataObject.Icon)) {
                    IsChecked = dataObject.Enabled
                };
                item.PropertyChanged += (_, e) => {
                    if (e.PropertyName == nameof(EnabledObjectsListItem.IsChecked))
                        SetEnabledMembership(item, enabledObjectsTab.ObjectListControl);
                };
                destination.Add(item);
            }
        }

        //Ports the live-toggle half of ListView_MouseClick/MouseDoubleClick (reference SettingsForm.cs:349-402):
        //writes straight onto the live DataCache object, then reacts through SettingsSession. Also
        //ports both methods' selected-rows bulk toggle: a row that's part of the active multi-selection
        //carries its own new checked state onto every other selected row.
        private void SetEnabledMembership(EnabledObjectsListItem item, ListBox list) {
            if (item.IsChecked)
                Options.EnabledObjects.Add(item.DataObject);
            else
                Options.EnabledObjects.Remove(item.DataObject);
            item.DataObject.Enabled = item.IsChecked;

            if (item.DataObject is IAssembler { Name: "rocket-silo" })
                Options.DCache.RocketAssembler?.Enabled = item.IsChecked;

            if (list.SelectedItems is { } selected && selected.Contains(item))
                foreach (object? selectedObj in selected)
                    if (selectedObj is EnabledObjectsListItem selectedItem && selectedItem != item)
                        selectedItem.IsChecked = item.IsChecked;

            Session?.Apply("EnabledObjects");
        }

        private const int EnabledObjectsIconSize = 24;

        private Bitmap GetOrBakeIcon(SKBitmap icon) => IconBaker.GetOrBake(bakedIconCache, icon, EnabledObjectsIconSize);

        private static Bitmap BakeRecipeTooltip(IRecipe recipe) {
            IRecipe[] recipes = [recipe];
            System.Drawing.Size size = RecipePainter.GetSize(recipes, abbreviateSciPacks: false);
            using SKSurface surface = SKSurface.Create(new SKImageInfo(Math.Max(1, size.Width), Math.Max(1, size.Height), SKColorType.Bgra8888, SKAlphaType.Premul));
            RecipePainter.Paint(recipes, surface.Canvas, new DrawingPoint(0, 0), abbreviateSciPacks: false);
            return IconBaker.SnapshotToBitmap(surface);
        }

        private void EnableAll() {
            Options.EnabledObjects.Clear();
            if (Options.DCache.PlayerAssembler is IAssembler playerAssembler)
                Options.EnabledObjects.Add(playerAssembler);

            foreach (IAssembler assembler in Options.DCache.Assemblers.Values.Where(a => a.AssociatedItems.Any(i => i.Available)))
                Options.EnabledObjects.Add(assembler);
            foreach (IBeacon beacon in Options.DCache.Beacons.Values.Where(b => b.AssociatedItems.Any(i => i.Available)))
                Options.EnabledObjects.Add(beacon);
            foreach (IModule module in Options.DCache.Modules.Values.Where(m => m.AssociatedItem.Available))
                Options.EnabledObjects.Add(module);
            foreach (IRecipe recipe in Options.DCache.Recipes.Values.Where(r => r.Available))
                Options.EnabledObjects.Add(recipe);
            foreach (IQuality quality in Options.DCache.Qualities.Values.Where(q => q.Available))
                Options.EnabledObjects.Add(quality);

            ApplyEnabledObjectsLiveFromOptions();
        }

        private void ApplyEnabledObjectsLiveFromOptions() {
            foreach (IRecipe recipe in Options.DCache.Recipes.Values)
                recipe.Enabled = Options.EnabledObjects.Contains(recipe);
            foreach (IAssembler assembler in Options.DCache.Assemblers.Values)
                assembler.Enabled = Options.EnabledObjects.Contains(assembler);
            foreach (IBeacon beacon in Options.DCache.Beacons.Values)
                beacon.Enabled = Options.EnabledObjects.Contains(beacon);
            foreach (IModule module in Options.DCache.Modules.Values)
                module.Enabled = Options.EnabledObjects.Contains(module);
            foreach (IQuality quality in Options.DCache.Qualities.Values)
                quality.Enabled = Options.EnabledObjects.Contains(quality);
            Options.DCache.DefaultQuality?.Enabled = true;
            //Unconditional: a silo-less preset must still force this back to false.
            Options.DCache.RocketAssembler?.Enabled = Options.DCache.Assemblers.TryGetValue("rocket-silo", out IAssembler? silo) && silo?.Enabled == true;

            UpdateEnabledStatus();
            Session?.Apply("EnabledObjects");
        }

        private void UpdateEnabledStatus() {
            foreach (List<EnabledObjectsListItem> list in AllUnfilteredLists)
                foreach (EnabledObjectsListItem item in list)
                    item.IsChecked = Options.EnabledObjects.Contains(item.DataObject);

            ViewModel.RefreshFilteredLists();
        }

        internal Func<SaveFileLoadSheet, Task>? LoadFromSaveDialogStub { get; set; }

        private async Task ShowLoadFromSaveAsync() {
            var settingsService = SettingsService ?? new SettingsService();
            AppSettings settings = settingsService.Load();
            var sheet = new SaveFileLoadSheet(Options.DCache, Options.EnabledObjects, settings.LastSaveFileLocation);

            await (LoadFromSaveDialogStub?.Invoke(sheet) ?? SheetHost.For(this).ShowAsync(sheet)).ConfigureAwait(true);

            if (sheet.Outcome == SaveFileLoadOutcome.Ok) {
                if (sheet.ResolvedSaveFileLocation is string resolvedLocation) {
                    settings.LastSaveFileLocation = resolvedLocation;
                    settingsService.Save(settings);
                    Options.LastSaveFileLocation = resolvedLocation;
                    if (Settings is not null)
                        Settings.LastSaveFileLocation = resolvedLocation;
                }
                ApplyEnabledObjectsLiveFromOptions();
            } else if (sheet.Outcome == SaveFileLoadOutcome.Abort) {
                await ShowWarningAsync("Couldn’t read the save file.",
                    "Open the save in Factorio, save it again, and then try loading it here.").ConfigureAwait(true);
            }
        }

        internal Func<SciencePacksSheet, Task>? AssignFromSciencePacksDialogStub { get; set; }

        private async Task ShowAssignFromSciencePacksAsync() {
            var sheet = new SciencePacksSheet(Options.DCache, Options.EnabledObjects);

            await (AssignFromSciencePacksDialogStub?.Invoke(sheet) ?? SheetHost.For(this).ShowAsync(sheet)).ConfigureAwait(true);

            if (sheet.Accepted)
                ApplyEnabledObjectsLiveFromOptions();
        }

        internal void SimulateCurrentPresetLabelClick() => presetListBox.SelectedItem = null;
        internal void SimulateDoubleClickPreset(Preset preset) {
            presetListBox.SelectedItem = preset;
            SelectPreset(preset);
        }
        internal void SimulateSelectPresetMenuItemClick(Preset preset) {
            presetListBox.SelectedItem = preset;
            SelectPreset(preset);
        }
        internal Task SimulateDeletePresetMenuItemClickAsync(Preset preset) {
            presetListBox.SelectedItem = preset;
            return DeletePresetAsync(preset);
        }
        internal Task SimulateUpdatePresetMenuItemClickAsync(Preset preset) {
            presetListBox.SelectedItem = preset;
            return UpdatePresetAsync(preset);
        }
        internal Task SimulateComparePresetsClickAsync() => ShowComparePresetsAsync();
        internal void SimulateModListReload() => RefreshModList();
        internal Task SimulateImportPresetClickAsync() => ShowImportPresetAsync();

        internal void SimulateEnableAllClick() => EnableAll();
        internal Task SimulateLoadFromSaveClickAsync() => ShowLoadFromSaveAsync();
        internal Task SimulateAssignFromSciencePacksClickAsync() => ShowAssignFromSciencePacksAsync();
    }
}
