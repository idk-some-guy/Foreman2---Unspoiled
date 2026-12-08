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
using Foreman.App.Views.Networks;
using Foreman.App.Menus;
using Foreman.Kit.Platform;
using System;

namespace Foreman.App.Views.Inspector {
    internal sealed class SiloLaunchRow {
        private bool applying;
        private bool overridden;

        public SiloLaunchRow() {
            Stepper = new Stepper {
                Theme = NetworkGlyphs.KitTheme("Kit.Stepper"), Width = StepperWidths.Total(88), Minimum = 1, Maximum = 600, Decimals = 1, Unit = "s", SpokenUnit = "seconds",
            };
            AutomationProperties.SetName(Stepper, "Launch time");
            Revert = new RevertButton { Theme = NetworkGlyphs.KitTheme("Kit.RevertButton"), IsReserved = true, Margin = new Thickness(7, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center, Transitions = Motion.SplitGripTransitions };
            Dot = new Ellipse { Width = 6, Height = 6, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(-9, 0, 0, 0), IsHitTestVisible = false, Opacity = 0, Transitions = Motion.SplitGripTransitions };
            LiveBrush.Bind(Dot, Shape.FillProperty, "Foreman.Color.Accent");
            Row = new FormRow {
                Theme = NetworkGlyphs.KitTheme("Kit.FormRow"), Label = "Launch time", LabelColumn = FormRowLabelColumn.Inspector,
                Content = new Panel { Children = { new StackPanel { Orientation = Orientation.Horizontal, Children = { Stepper, Revert } }, Dot } },
            };

            Stepper.PropertyChanged += (_, e) => {
                if (!applying && e.Property == Stepper.ValueProperty)
                    Committed?.Invoke(this, Stepper.Value);
            };
            Revert.Click += (_, _) => {
                RevertRequested?.Invoke(this, EventArgs.Empty);
                Stepper.Focus(NavigationMethod.Tab);
            };
            Row.AddHandler(InputElement.KeyDownEvent, (object? _, KeyEventArgs e) => {
                if (!LocalChords.IsRevertRow(e, Chrome.Current) || !overridden)
                    return;
                RevertRequested?.Invoke(this, EventArgs.Empty);
                e.Handled = true;
            }, RoutingStrategies.Tunnel);
        }

        public FormRow Row { get; }
        public Stepper Stepper { get; }
        public RevertButton Revert { get; }
        public Ellipse Dot { get; }

        public event EventHandler<double>? Committed;
        public event EventHandler? RevertRequested;

        public void Apply(double value, string? note, bool isOverridden, string revertName, string revertHelp) {
            applying = true;
            try {
                Stepper.Value = value;
            } finally {
                applying = false;
            }
            overridden = isOverridden;
            Row.Note = note;
            Row.IsEmphasized = isOverridden;
            Dot.Opacity = isOverridden ? 1 : 0;
            Revert.IsReserved = !isOverridden;
            AutomationProperties.SetName(Revert, revertName);
            AutomationProperties.SetHelpText(Revert, revertHelp);
        }
    }
}
