using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using CommunityToolkit.Mvvm.Input;
using Foreman.Kit;
using Foreman.Kit.Composites;
using Foreman.Kit.Controls;
using Foreman.App.Services;
using Foreman.App.ViewModels;
using Foreman.App.Views.Inspector;
using Foreman.App.Menus;
using Foreman.Kit.Platform;
using System;
using System.Collections.Generic;
using System.Linq;
using KitPickGrid = Foreman.Kit.Composites.PickGrid;

namespace Foreman.App.Views.Networks {
    internal sealed class StationChoiceRow {
        private readonly KitPickGrid grid;
        private readonly StackPanel valueLine;
        private readonly Image valueLineIcon;
        private readonly TextBlock valueLineText;
        private readonly PopUp fallback;
        private readonly RevertButton revert;
        private readonly Ellipse dot;
        private IReadOnlyList<PickGridItem> cells = [];
        private bool overridden;

        public StationChoiceRow(string label, string gridName) {
            grid = new KitPickGrid { Theme = NetworkGlyphs.KitTheme("Kit.PickGrid"), IsChoiceMode = true, NamesSlots = false, GroupLabel = gridName };
            AutomationProperties.SetName(grid, gridName);
            valueLineIcon = new Image { Width = 18, Height = 18, Stretch = Stretch.Uniform };
            valueLineText = new TextBlock { Theme = NetworkGlyphs.KitTheme("Kit.Text") };
            valueLine = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 7, IsVisible = false, Children = { valueLineIcon, valueLineText } };
            fallback = new PopUp { Theme = NetworkGlyphs.KitTheme("Kit.PopUp"), IsVisible = false };
            AutomationProperties.SetName(fallback, gridName);
            revert = new RevertButton { Theme = NetworkGlyphs.KitTheme("Kit.RevertButton"), IsReserved = true, Margin = new Thickness(7, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center, Transitions = Motion.SplitGripTransitions };
            dot = new Ellipse { Width = 6, Height = 6, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(-9, 0, 0, 0), IsHitTestVisible = false, Opacity = 0, Transitions = Motion.SplitGripTransitions };
            LiveBrush.Bind(dot, Shape.FillProperty, "Foreman.Color.Accent");
            var entity = new Panel { Children = { grid, valueLine, fallback } };
            Row = new FormRow {
                Theme = NetworkGlyphs.KitTheme("Kit.FormRow"), Label = label, LabelColumn = FormRowLabelColumn.Inspector,
                Content = new Panel { Children = { new StackPanel { Orientation = Orientation.Horizontal, Children = { entity, revert } }, dot } },
            };

            grid.ChooseRequested += (_, index) => {
                if (index >= 0 && index < cells.Count)
                    Chosen?.Invoke(this, cells[index]);
            };
            fallback.Command = new RelayCommand<string>(name => {
                PickGridItem? item = cells.FirstOrDefault(c => c.Name == name);
                if (item is not null)
                    Chosen?.Invoke(this, item);
            });
            revert.Click += (_, _) => {
                RevertRequested?.Invoke(this, EventArgs.Empty);
                Focus();
            };
            Row.AddHandler(InputElement.KeyDownEvent, (object? _, KeyEventArgs e) => {
                if (!LocalChords.IsRevertRow(e, Chrome.Current) || !overridden)
                    return;
                RevertRequested?.Invoke(this, EventArgs.Empty);
                e.Handled = true;
            }, RoutingStrategies.Tunnel);
        }

        public FormRow Row { get; }
        public KitPickGrid Grid => grid;
        public RevertButton Revert => revert;
        public Ellipse Dot => dot;

        public event EventHandler<PickGridItem>? Chosen;
        public event EventHandler? RevertRequested;

        public bool Focus() {
            InputElement? target = grid.IsEffectivelyVisible ? grid : fallback.IsEffectivelyVisible ? fallback : null;
            return target?.Focus(NavigationMethod.Tab) == true;
        }

        public void Clear() {
            cells = [];
            grid.Slots.Clear();
            valueLineIcon.Source = null;
            fallback.Icon = null;
            fallback.Items.Clear();
            fallback.ItemIcons.Clear();
        }

        public void Apply(Control owner, IReadOnlyList<PickGridItem> options, PickGridItem? selected, string? warning, string note, bool isOverridden, string revertName, string revertHelp) {
            cells = options;
            overridden = isOverridden;
            InspectorChoiceRows.UpdateChoiceRow(owner, Row, grid, valueLine, valueLineIcon, valueLineText, fallback,
                options, selected, warning ?? "", includeNone: false, spokenName: item => item.Name + ", " + item.Subtitle);
            if (options.Count == 0)
                valueLineText.Text = "None";
            Row.Note = note;
            Row.NoteSuffix = null;
            Row.IsEmphasized = isOverridden;
            dot.Opacity = isOverridden ? 1 : 0;
            revert.IsReserved = !isOverridden;
            AutomationProperties.SetName(revert, revertName);
            AutomationProperties.SetHelpText(revert, revertHelp);
        }
    }
}
