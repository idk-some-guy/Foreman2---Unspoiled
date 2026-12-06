using Avalonia;
using Avalonia.Controls;
using Foreman.Kit.Controls;
using System;
using System.Linq;

namespace Foreman.Kit.Composites {
    public sealed class FormRowControlPanel : Panel {
        public static readonly StyledProperty<bool> FillProperty =
            AvaloniaProperty.Register<FormRowControlPanel, bool>(nameof(Fill));

        public static readonly StyledProperty<double> GapProperty =
            AvaloniaProperty.Register<FormRowControlPanel, double>(nameof(Gap), 8);

        public static readonly StyledProperty<bool> WrapsSegmentedStepperProperty =
            AvaloniaProperty.Register<FormRowControlPanel, bool>(nameof(WrapsSegmentedStepper));

        private const double WrappedLineSpacing = 6;

        static FormRowControlPanel() => AffectsMeasure<FormRowControlPanel>(FillProperty, GapProperty, WrapsSegmentedStepperProperty);

        public bool Fill {
            get => GetValue(FillProperty);
            set => SetValue(FillProperty, value);
        }

        public double Gap {
            get => GetValue(GapProperty);
            set => SetValue(GapProperty, value);
        }

        public bool WrapsSegmentedStepper {
            get => GetValue(WrapsSegmentedStepperProperty);
            set => SetValue(WrapsSegmentedStepperProperty, value);
        }

        private bool forcesWrap;
        private WrapPanel? spacedRow;
        private double originalLineSpacing;

        private void RestoreLineSpacing() {
            spacedRow?.SetCurrentValue(WrapPanel.LineSpacingProperty, originalLineSpacing);
            spacedRow = null;
        }

        private Control? Host => Children.Count > 0 ? Children[0] : null;
        private Control? Unit => Children.Count > 1 ? Children[1] : null;

        private double UnitSpan => Unit is { IsVisible: true } unit ? unit.DesiredSize.Width + Gap : 0;

        protected override Size MeasureOverride(Size availableSize) {
            Unit?.Measure(new Size(double.PositiveInfinity, availableSize.Height));
            double unitSpan = UnitSpan;
            Control? host = Host;
            double hostRoom = Math.Max(0, availableSize.Width - unitSpan);
            forcesWrap = false;
            if (WrapsSegmentedStepper && SegmentedStepperRow() is { } wrapped) {
                forcesWrap = true;
                if (spacedRow != wrapped) {
                    RestoreLineSpacing();
                    spacedRow = wrapped;
                    originalLineSpacing = wrapped.LineSpacing;
                }
                wrapped.SetCurrentValue(WrapPanel.LineSpacingProperty, WrappedLineSpacing);
                hostRoom = Math.Min(hostRoom, WidestItem(wrapped));
            } else
                RestoreLineSpacing();
            host?.Measure(new Size(hostRoom, availableSize.Height));
            double hostWidth = host?.DesiredSize.Width ?? 0;
            double width = Fill && !double.IsInfinity(availableSize.Width) ? availableSize.Width : hostWidth + unitSpan;
            double height = Math.Max(host?.DesiredSize.Height ?? 0, Unit is { IsVisible: true } unit ? unit.DesiredSize.Height : 0);
            return new Size(width, height);
        }

        private static double WidestItem(WrapPanel wrap) {
            double widest = 0;
            foreach (Control item in wrap.Children.Where(c => c.IsVisible)) {
                item.Measure(Size.Infinity);
                widest = Math.Max(widest, item.DesiredSize.Width);
            }
            return widest;
        }

        private WrapPanel? SegmentedStepperRow() =>
            TemplatedParent is FormRow { Content: WrapPanel wrap } && wrap.Children.OfType<Segmented>().Any() && wrap.Children.OfType<Stepper>().Any() ? wrap : null;

        protected override Size ArrangeOverride(Size finalSize) {
            double unitSpan = UnitSpan;
            double room = Math.Max(0, finalSize.Width - unitSpan);
            double hostWidth = Fill && !forcesWrap ? room : Math.Min(Host?.DesiredSize.Width ?? 0, room);
            Host?.Arrange(new Rect(0, 0, hostWidth, finalSize.Height));
            if (Unit is { } unit)
                unit.Arrange(new Rect(hostWidth + Gap, 0, unit.DesiredSize.Width, finalSize.Height));
            return finalSize;
        }
    }
}
