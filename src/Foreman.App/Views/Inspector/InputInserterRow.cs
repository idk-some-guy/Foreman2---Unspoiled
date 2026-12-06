using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.VisualTree;
using CommunityToolkit.Mvvm.Input;
using Foreman.Kit;
using Foreman.Kit.Composites;
using Foreman.Kit.Controls;
using Foreman.App.Services;
using Foreman.App.ViewModels;
using Foreman.App.Menus;
using Foreman.App.Views.Networks;
using Foreman.Kit.Platform;
using System;
using System.Linq;
using KitPickGrid = Foreman.Kit.Composites.PickGrid;

namespace Foreman.App.Views.Inspector {
    internal sealed class InputInserterRow : StackPanel {
        private readonly InputInserterViewModel viewModel;
        private readonly Image headingIcon;
        private readonly TextBlock headingName, headingRate;
        private readonly FormRow inserterRow, modeRow, limitedRow;
        private readonly KitPickGrid grid;
        private readonly StackPanel valueLine;
        private readonly Image valueLineIcon;
        private readonly TextBlock valueLineText, limitedLabel, limitedSentence;
        private readonly PopUp popUp;
        private readonly RevertButton revert;
        private readonly Ellipse dot;
        private readonly Segmented mode;
        private readonly Stepper stepper;
        private bool applying;

        public InputInserterRow(InputInserterViewModel viewModel) {
            this.viewModel = viewModel;
            Spacing = 0;

            headingIcon = new Image { Width = 16, Height = 16, Stretch = Stretch.Uniform, VerticalAlignment = VerticalAlignment.Center };
            headingName = new TextBlock { Theme = KitTheme("Kit.Text"), Classes = { "callout" }, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis };
            headingRate = new TextBlock { Theme = KitTheme("Kit.Text"), Classes = { "caption", "secondary" }, VerticalAlignment = VerticalAlignment.Center, FontFeatures = FontFeatureCollection.Parse("tnum") };
            var heading = new Grid { ColumnDefinitions = ColumnDefinitions.Parse("Auto,*,Auto"), ColumnSpacing = 6, Margin = new Thickness(12, 8, 12, 2), Children = { headingIcon, headingName, headingRate } };
            Grid.SetColumn(headingName, 1);
            Grid.SetColumn(headingRate, 2);
            AutomationProperties.SetAccessibilityView(heading, AccessibilityView.Raw);

            grid = new KitPickGrid { Theme = KitTheme("Kit.PickGrid"), IsChoiceMode = true, NamesSlots = false };
            valueLineIcon = new Image { Width = 18, Height = 18, Stretch = Stretch.Uniform };
            valueLineText = new TextBlock { Theme = KitTheme("Kit.Text") };
            valueLine = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 7, IsVisible = false, Children = { valueLineIcon, valueLineText } };
            popUp = new PopUp { Theme = KitTheme("Kit.PopUp"), IsVisible = false };
            revert = new RevertButton { Theme = KitTheme("Kit.RevertButton"), IsReserved = true, Margin = new Thickness(7, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center, Transitions = Motion.SplitGripTransitions };
            dot = new Ellipse { Width = 6, Height = 6, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(-9, 0, 0, 0), IsHitTestVisible = false, Opacity = 0, Transitions = Motion.SplitGripTransitions };
            LiveBrush.Bind(dot, Shape.FillProperty, "Foreman.Color.Accent");
            var entity = new Panel { Children = { grid, valueLine, popUp } };
            inserterRow = new FormRow {
                Theme = KitTheme("Kit.FormRow"), Label = "Inserter", LabelColumn = FormRowLabelColumn.Inspector,
                Content = new Panel { Children = { new StackPanel { Orientation = Orientation.Horizontal, Children = { entity, revert } }, dot } },
            };

            mode = new Segmented { Theme = KitTheme("Kit.Segmented"), Classes = { "mini" }, Items = { "Auto", "Fixed" } };
            stepper = new Stepper { Theme = KitTheme("Kit.Stepper"), Width = NetworkGlyphs.FixedStepperWidth, Minimum = 1, Maximum = InputInserterViewModel.CountMaximum, Decimals = 0, IsVisible = false };
            modeRow = new FormRow {
                Theme = KitTheme("Kit.FormRow"), Label = "Per machine", LabelColumn = FormRowLabelColumn.Inspector,
                Content = new WrapPanel { Orientation = Orientation.Horizontal, ItemSpacing = 7, LineSpacing = 4, Children = { mode, stepper } },
            };

            limitedLabel = new TextBlock { Theme = KitTheme("Kit.Text"), Classes = { "caption" }, FontWeight = FontWeight.SemiBold, Text = InputInserterViewModel.LimitedLabel };
            LiveBrush.Bind(limitedLabel, TextBlock.ForegroundProperty, "Foreman.Color.AccentText");
            limitedSentence = new TextBlock { Theme = KitTheme("Kit.Text"), Classes = { "caption", "tertiary" }, TextWrapping = TextWrapping.Wrap };
            limitedRow = new FormRow {
                Theme = KitTheme("Kit.FormRow"), LabelColumn = FormRowLabelColumn.Inspector, IsVisible = false,
                Content = new WrapPanel { Orientation = Orientation.Horizontal, ItemSpacing = 4, Children = { limitedLabel, limitedSentence } },
            };

            Children.Add(heading);
            Children.Add(new FormGroup { Theme = KitTheme("Kit.FormGroup"), Items = { inserterRow, modeRow, limitedRow } });

            grid.ChooseRequested += (_, index) => {
                if (index >= 0 && index < viewModel.InserterCells.Count)
                    viewModel.PickInserter(viewModel.InserterCells[index]);
            };
            popUp.Command = new RelayCommand<string>(name => {
                PickGridItem? item = viewModel.InserterCells.FirstOrDefault(i => i.Name == name);
                if (item is not null)
                    viewModel.PickInserter(item);
            });
            mode.PropertyChanged += (_, e) => {
                if (!applying && e.Property == Segmented.SelectedIndexProperty)
                    viewModel.ModeIndex = mode.SelectedIndex;
            };
            stepper.PropertyChanged += (_, e) => {
                if (!applying && e.Property == Stepper.ValueProperty)
                    viewModel.FixedCount = (int)Math.Round(stepper.Value);
            };
            revert.Click += (_, _) => RevertAndFocus();
            inserterRow.AddHandler(InputElement.KeyDownEvent, (object? _, KeyEventArgs e) => {
                if (!LocalChords.IsRevertRow(e, Chrome.Current) || !viewModel.IsOverridden)
                    return;
                viewModel.RevertCommand.Execute(null);
                e.Handled = true;
            }, RoutingStrategies.Tunnel);
            viewModel.Refreshed += OnRefreshed;
        }

        internal InputInserterViewModel ViewModel => viewModel;
        internal FormRow InserterRow => inserterRow;
        internal FormRow ModeRow => modeRow;
        internal FormRow LimitedRow => limitedRow;
        internal KitPickGrid ChoiceGrid => grid;
        internal TextBlock ValueLineText => valueLineText;
        internal PopUp PopUp => popUp;
        internal RevertButton Revert => revert;
        internal Ellipse Dot => dot;
        internal Segmented Mode => mode;
        internal Stepper Stepper => stepper;
        internal TextBlock HeadingName => headingName;
        internal TextBlock HeadingRate => headingRate;
        internal TextBlock LimitedLabel => limitedLabel;
        internal TextBlock LimitedSentence => limitedSentence;

        internal void Unbind() {
            viewModel.Refreshed -= OnRefreshed;
            grid.Slots.Clear();
            valueLineIcon.Source = null;
            headingIcon.Source = null;
            popUp.Icon = null;
            popUp.Items.Clear();
            popUp.ItemIcons.Clear();
        }

        internal bool FocusGrid() {
            InputElement? target = grid.Focusable ? grid
                : grid.GetVisualDescendants().OfType<InputElement>().FirstOrDefault(c => c.Focusable);
            return target?.Focus(NavigationMethod.Tab) == true;
        }

        private void RevertAndFocus() {
            viewModel.RevertCommand.Execute(null);
            FocusGrid();
        }

        private void OnRefreshed(object? sender, EventArgs e) => Apply();

        internal void Apply() {
            InputInserterViewModel vm = viewModel;
            applying = true;
            try {
                AutomationProperties.SetName(this, vm.GroupName);
                headingIcon.Source = vm.ItemIcon;
                headingName.Text = vm.ItemName;
                headingRate.Text = vm.RateText;

                grid.GroupLabel = vm.GridName;
                AutomationProperties.SetName(grid, vm.GridName);
                InspectorChoiceRows.UpdateChoiceRow(this, inserterRow, grid, valueLine, valueLineIcon, valueLineText, popUp,
                    vm.InserterCells, vm.SelectedInserter, vm.InserterWarning ?? "", includeNone: false, spokenName: item => item.Name + ", " + item.Subtitle);
                if (vm.InserterCells.Count == 0)
                    valueLineText.Text = "None";
                inserterRow.Note = vm.InserterNote;
                inserterRow.NoteSuffix = null;
                inserterRow.IsEmphasized = vm.IsOverridden;
                dot.Opacity = vm.IsOverridden ? 1 : 0;
                revert.IsReserved = !vm.IsOverridden;
                AutomationProperties.SetName(revert, vm.RevertName);
                AutomationProperties.SetHelpText(revert, vm.RevertHelp);

                modeRow.IsVisible = vm.ShowsCount;
                modeRow.SpokenLabel = vm.ModeName;
                mode.SelectedIndex = vm.ModeIndex;
                AutomationProperties.SetName(mode, vm.ModeName);
                AutomationProperties.SetName(stepper, vm.ModeName);
                stepper.IsVisible = vm.IsFixed;
                stepper.Maximum = InputInserterViewModel.CountMaximum;
                stepper.Value = vm.FixedCount;
                modeRow.Note = vm.CountNote;
                modeRow.Error = vm.ShortText;
                modeRow.ErrorIsWarning = false;
                modeRow.ErrorGlyphKey = "Kit.Glyph.Node.Short.12";
                AutomationProperties.SetHelpText(mode, vm.SpokenHelp);
                AutomationProperties.SetHelpText(stepper, vm.SpokenHelp);

                limitedRow.IsVisible = vm.ShowsCount && vm.LimitedSentence is not null;
                limitedSentence.Text = vm.LimitedSentence;
            } finally {
                applying = false;
            }
        }

        private static ControlTheme KitTheme(string key) {
            Application.Current!.TryGetResource(key, null, out object? theme);
            return theme as ControlTheme ?? throw new InvalidOperationException($"InputInserterRow: kit theme '{key}' not found.");
        }
    }
}
