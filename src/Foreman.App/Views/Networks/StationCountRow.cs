using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Foreman.Kit;
using Foreman.Kit.Composites;
using Foreman.Kit.Controls;
using Foreman.App.Services;
using Foreman.App.Views;
using Foreman.App.Menus;
using Foreman.Kit.Platform;
using System;

namespace Foreman.App.Views.Networks {
    internal sealed class StationCountRow {
        private readonly Stepper stepper;
        private readonly RevertButton revert;
        private readonly Ellipse dot;
        private bool applying;
        private bool overridden;

        public StationCountRow(string label, string spokenName, int maximum) {
            stepper = new Stepper { Theme = NetworkGlyphs.KitTheme("Kit.Stepper"), Width = StepperWidths.Total(56), Minimum = 1, Maximum = maximum, Decimals = 0 };
            AutomationProperties.SetName(stepper, spokenName);
            revert = new RevertButton { Theme = NetworkGlyphs.KitTheme("Kit.RevertButton"), IsReserved = true, Margin = new Thickness(7, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center, Transitions = Motion.SplitGripTransitions };
            dot = new Ellipse { Width = 6, Height = 6, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(-9, 0, 0, 0), IsHitTestVisible = false, Opacity = 0, Transitions = Motion.SplitGripTransitions };
            LiveBrush.Bind(dot, Shape.FillProperty, "Foreman.Color.Accent");
            Row = new FormRow {
                Theme = NetworkGlyphs.KitTheme("Kit.FormRow"), Label = label, LabelColumn = FormRowLabelColumn.Inspector,
                Content = new Panel { Children = { new StackPanel { Orientation = Orientation.Horizontal, Children = { stepper, revert } }, dot } },
            };

            stepper.PropertyChanged += (_, e) => {
                if (!applying && e.Property == Stepper.ValueProperty)
                    Committed?.Invoke(this, (int)Math.Round(stepper.Value));
            };
            revert.Click += (_, _) => {
                RevertRequested?.Invoke(this, EventArgs.Empty);
                stepper.Focus(NavigationMethod.Tab);
            };
            Row.AddHandler(InputElement.KeyDownEvent, (object? _, KeyEventArgs e) => {
                if (!LocalChords.IsRevertRow(e, Chrome.Current) || !overridden)
                    return;
                RevertRequested?.Invoke(this, EventArgs.Empty);
                e.Handled = true;
            }, RoutingStrategies.Tunnel);
        }

        public FormRow Row { get; }
        public Stepper Stepper => stepper;
        public RevertButton Revert => revert;
        public Ellipse Dot => dot;

        public event EventHandler<int>? Committed;
        public event EventHandler? RevertRequested;

        public void Apply(int value, string? note, bool isOverridden, string revertName, string revertHelp) {
            applying = true;
            try {
                stepper.Value = value;
            } finally {
                applying = false;
            }
            overridden = isOverridden;
            Row.Note = note;
            Row.IsEmphasized = isOverridden;
            dot.Opacity = isOverridden ? 1 : 0;
            revert.IsReserved = !isOverridden;
            AutomationProperties.SetName(revert, revertName);
            AutomationProperties.SetHelpText(revert, revertHelp);
        }
    }
}
