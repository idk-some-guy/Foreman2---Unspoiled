using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Markup.Xaml;
using Avalonia.Threading;
using Foreman.Graph;
using Foreman.Kit;
using Foreman.Kit.Appearance;
using Foreman.Kit.Composites;
using Foreman.Kit.Controls;
using Foreman.App.Menus;
using Foreman.App.Platform;
using Foreman.App.Services;
using Foreman.App.ViewModels;
using Foreman.Models.Research;
using Foreman.Kit.Platform;
using System;
using System.Linq;

namespace Foreman.App.Views.Research {
    public sealed partial class ResearchWindow : Window, IThemeAware {
        private static readonly string[] SegmentLabels = ["Bonuses", "Recipes", "Technologies"];

        private readonly Segmented segmentControl;
        private readonly Border toolbarRow;
        private readonly Border bodyHost;
        private readonly ResearchSourceBar sourceBar = new();
        private readonly WindowMinSizeScale minSizeScale;
        private readonly Panel recipesHost = new();
        private readonly Panel technologiesHost = new();

        private IProductionGraphSession? session;
        private ResearchWindowHost host = null!;
        private ResearchSyncFlow? flow;
        private ResearchViewModel viewModel = null!;
        private ResearchBonusesView bonuses = null!;
        private ResearchRecipesView recipes = null!;
        private ResearchTechnologiesView technologies = null!;
        private readonly ScrollViewer body;
        private readonly PopoverHost popoverLayer;
        private int segment;
        private bool selecting;
        private bool saveMissing;

        public ResearchWindow() {
            InitializeComponent();
            ChromeClasses.Apply(this);
            HeaderBar? frameBar = WindowFrame.Install(this, "Research", growWindow: false);
            segmentControl = this.FindControl<Segmented>("SegmentControl")!;
            toolbarRow = this.FindControl<Border>("ToolbarRow")!;
            bodyHost = this.FindControl<Border>("BodyHost")!;
            body = this.FindControl<ScrollViewer>("Body")!;
            popoverLayer = this.FindControl<PopoverHost>("PopoverLayer")!;
            this.FindControl<Panel>("SourceBarHost")!.Children.Add(sourceBar);

            segmentControl.Items.AddRange(SegmentLabels);
            if (Chrome.Current != UiChrome.Mac)
                segmentControl.Tooltips.AddRange(SegmentLabels.Select((label, i) => $"{label} ({ShortcutText.Format(new KeyGesture(Key.D1 + i, LocalChords.PaneDigit(Chrome.Current)), Chrome.Current)})"));
            if (frameBar is not null) {
                (toolbarRow.Parent as Panel)?.Children.Remove(toolbarRow);
                toolbarRow.Child = null;
                frameBar.CenterContent = segmentControl;
            }
            AutomationProperties.SetName(segmentControl, "Research view");
            segmentControl.PropertyChanged += (_, e) => {
                if (e.Property == Segmented.SelectedIndexProperty && !selecting)
                    SelectSegment(segmentControl.SelectedIndex);
            };

            sourceBar.ChooseButton.Click += (_, _) => RunSync(chooseAnother: true);
            sourceBar.SyncButton.Click += (_, _) => RunSync(chooseAnother: false);
            sourceBar.RevertAllButton.Click += (_, _) => {
                viewModel.RevertAll();
                Refresh();
            };

            AddHandler(KeyDownEvent, OnWindowKeyDown, Avalonia.Interactivity.RoutingStrategies.Tunnel);
            minSizeScale = new WindowMinSizeScale(this);
            Opened += (_, _) => AppearanceHub.Current?.Subscribe(this);
            Activated += (_, _) => CheckSource();
            Closing += (_, _) => ResearchPlacement.Remember(this, host?.Settings, segment);
            Closed += (_, _) => {
                AppearanceHub.Current?.Unsubscribe(this);
                Detach();
            };
        }

        internal static ResearchWindow Create(IProductionGraphSession session, ResearchWindowHost host) {
            var window = new ResearchWindow();
            window.Attach(session, host);
            return window;
        }

        private void InitializeComponent() => AvaloniaXamlLoader.Load(this);

        private void Attach(IProductionGraphSession session, ResearchWindowHost host) {
            this.session = session;
            this.host = host;
            flow = host.Sync();
            flow.RunningChanged += OnRunningChanged;
            session.NodeValuesUpdated += OnNodeValuesUpdated;
            viewModel = new ResearchViewModel(session.Graph);
            bonuses = new ResearchBonusesView(viewModel, () => SelectSegment(1));
            bonuses.Changed += (_, _) => Refresh();
            recipes = new ResearchRecipesView(viewModel, host.Cache, popoverLayer);
            recipes.Changed += (_, _) => Refresh();
            recipesHost.Children.Add(recipes);
            technologies = new ResearchTechnologiesView(viewModel, host.Cache, host.Settings, () => sourceBar.ChooseButton.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent)));
            technologiesHost.Children.Add(technologies);
            segment = Math.Clamp(host.Settings?.ResearchSegment ?? 0, 0, 2);
            ResearchPlacement.Apply(this, host.Settings);
            ShowSegment();
            CheckSource();
            Refresh();
        }

        private void Detach() {
            if (session is not null)
                session.NodeValuesUpdated -= OnNodeValuesUpdated;
            session = null;
            if (flow is not null)
                flow.RunningChanged -= OnRunningChanged;
            flow = null;
        }

        private void OnRunningChanged(object? sender, EventArgs e) => Refresh();

        private void OnNodeValuesUpdated(object? sender, EventArgs e) {
            if (Dispatcher.UIThread.CheckAccess())
                Refresh();
            else
                Dispatcher.UIThread.Post(Refresh);
        }

        private void RunSync(bool chooseAnother) {
            if (flow is not null)
                Async.Fire(flow.RunAsync(this, chooseAnother), nameof(ResearchSyncFlow.RunAsync));
        }

        internal void SetTitle(string graphName) =>
            Title = Chrome.Current == UiChrome.Mac ? $"Research — {Dialogs.MiddleTruncate(graphName, 40)}" : WindowTitles.Research(graphName, Chrome.Current);

        internal void Refresh() {
            if (session is null)
                return;
            bonuses.Refresh();
            recipes.Refresh();
            technologies.Refresh();
            UpdateSourceBar();
        }

        internal void CheckSource() {
            if (session is null)
                return;
            string? path = session.Graph.Research.Source?.SavePath;
            saveMissing = path is not null && !host.SaveExists(path);
            UpdateSourceBar();
        }

        private void UpdateSourceBar() =>
            sourceBar.Update(session!.Graph.Research, flow?.IsRunning == true, saveMissing, host.Clock.GetLocalNow().DateTime);

        internal void SelectSegment(int index) {
            segment = Math.Clamp(index, 0, 2);
            if (host?.Settings is AppSettings settings)
                settings.ResearchSegment = segment;
            ShowSegment(animate: true);
        }

        private void ShowSegment(bool animate = false) {
            if (segmentControl.SelectedIndex != segment) {
                selecting = true;
                segmentControl.SelectedIndex = segment;
                selecting = false;
            }
            body.VerticalScrollBarVisibility = segment == 0 ? ScrollBarVisibility.Auto : ScrollBarVisibility.Disabled;
            Control next = segment switch {
                1 => recipesHost,
                2 => technologiesHost,
                _ => bonuses,
            };
            if (animate && !Motion.ReduceMotion && !ReferenceEquals(bodyHost.Child, next)) {
                bodyHost.Transitions = null;
                bodyHost.Opacity = 0;
                bodyHost.Child = next;
                bodyHost.Transitions = Motion.Transition(TransitionKind.CrossFade, Motion.CrossFadeDuration);
                Dispatcher.UIThread.Post(() => bodyHost.Opacity = 1, DispatcherPriority.Render);
            } else {
                bodyHost.Transitions = null;
                bodyHost.Opacity = 1;
                bodyHost.Child = next;
            }
        }

        public void RefreshTheme() => minSizeScale.Apply();

        private void OnWindowKeyDown(object? sender, KeyEventArgs e) {
            UiChrome chrome = Chrome.Current;
            bool primary = e.KeyModifiers.HasFlag(PlatformModifiers.Primary);
            bool alt = e.KeyModifiers.HasFlag(KeyModifiers.Alt);
            bool shift = e.KeyModifiers.HasFlag(KeyModifiers.Shift);
            if (primary && e.Key == Key.W) {
                Close();
                e.Handled = true;
            } else if (LocalChords.IsPaneDigit(e.KeyModifiers, chrome) && !shift && e.Key is >= Key.D1 and <= Key.D3) {
                SelectSegment(e.Key - Key.D1);
                e.Handled = true;
            } else if (LocalChords.IsSubPaneDigit(e.KeyModifiers, chrome) && !shift && e.Key is >= Key.D1 and <= Key.D3 && segment == 2) {
                technologies.SelectStateFilter(e.Key - Key.D1);
                e.Handled = true;
            } else if (primary && !alt && e.Key == Key.F && segment is 1 or 2) {
                if (segment == 1)
                    recipes.FocusFilter();
                else
                    technologies.FocusFilter();
                e.Handled = true;
            } else if (e.Key == Key.Escape && e.KeyModifiers == KeyModifiers.None && !popoverLayer.Surface.Children.OfType<PopoverFrame>().Any(f => f.IsOpen) && (FocusManager?.GetFocusedElement() is not TextBox field || field is SearchField)) {
                if (segment == 1 && recipes.HasFilter)
                    recipes.Filter.Text = "";
                else if (segment == 2 && technologies.HasFilter)
                    technologies.Filter.Text = "";
                else
                    Close();
                e.Handled = true;
            }
        }

        internal Segmented SegmentControl => segmentControl;
        internal Border ToolbarRowControl => toolbarRow;
        internal ResearchSourceBar SourceBar => sourceBar;
        internal ResearchBonusesView BonusesView => bonuses;
        internal Panel RecipesHost => recipesHost;
        internal ResearchRecipesView RecipesView => recipes;
        internal Panel TechnologiesHost => technologiesHost;
        internal ResearchTechnologiesView TechnologiesView => technologies;
        internal Border BodyHostControl => bodyHost;
        internal ResearchViewModel ViewModel => viewModel;
        internal ResearchBonusRow BonusRow(ResearchField field) => bonuses.BonusRow(field);
        internal ResearchRecipeProductivityRow RecipeProductivityRow => bonuses.RecipeProductivityRow;
    }
}
