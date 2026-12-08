using Avalonia;
using Avalonia.Automation;
using Avalonia.Automation.Peers;
using Avalonia.Automation.Provider;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Foreman.Kit.Platform;
using System;
using System.Collections.Generic;
using System.Globalization;

namespace Foreman.Kit.Controls {
    public class Stepper : TemplatedControl {
        protected override Type StyleKeyOverride => typeof(Stepper);

        private const int PageSteps = 10;

        public static readonly StyledProperty<double> ValueProperty =
            AvaloniaProperty.Register<Stepper, double>(nameof(Value), coerce: CoerceValue);

        public static readonly StyledProperty<double> MinimumProperty =
            AvaloniaProperty.Register<Stepper, double>(nameof(Minimum), 0);

        public static readonly StyledProperty<double> MaximumProperty =
            AvaloniaProperty.Register<Stepper, double>(nameof(Maximum), 100);

        public static readonly StyledProperty<double> IncrementProperty =
            AvaloniaProperty.Register<Stepper, double>(nameof(Increment), 1);

        public static readonly StyledProperty<string?> UnitProperty =
            AvaloniaProperty.Register<Stepper, string?>(nameof(Unit));

        public static readonly StyledProperty<string?> SpokenUnitProperty =
            AvaloniaProperty.Register<Stepper, string?>(nameof(SpokenUnit));

        public static readonly StyledProperty<int> DecimalsProperty =
            AvaloniaProperty.Register<Stepper, int>(nameof(Decimals), 0);

        public static readonly StyledProperty<bool> IsEmptyProperty =
            AvaloniaProperty.Register<Stepper, bool>(nameof(IsEmpty), defaultBindingMode: Avalonia.Data.BindingMode.TwoWay);

        public static readonly StyledProperty<string?> PlaceholderProperty =
            AvaloniaProperty.Register<Stepper, string?>(nameof(Placeholder));

        public static readonly StyledProperty<string?> SpokenPlaceholderProperty =
            AvaloniaProperty.Register<Stepper, string?>(nameof(SpokenPlaceholder));

        public static readonly StyledProperty<bool> IsClearableProperty =
            AvaloniaProperty.Register<Stepper, bool>(nameof(IsClearable));

        public static readonly StyledProperty<bool> ShowsPlusSignProperty =
            AvaloniaProperty.Register<Stepper, bool>(nameof(ShowsPlusSign));

        public static readonly StyledProperty<bool> IsWideProperty =
            AvaloniaProperty.Register<Stepper, bool>(nameof(IsWide));

        public double Value {
            get => GetValue(ValueProperty);
            set => SetValue(ValueProperty, value);
        }

        public double Minimum {
            get => GetValue(MinimumProperty);
            set => SetValue(MinimumProperty, value);
        }

        public double Maximum {
            get => GetValue(MaximumProperty);
            set => SetValue(MaximumProperty, value);
        }

        public double Increment {
            get => GetValue(IncrementProperty);
            set => SetValue(IncrementProperty, value);
        }

        public string? Unit {
            get => GetValue(UnitProperty);
            set => SetValue(UnitProperty, value);
        }

        public string? SpokenUnit {
            get => GetValue(SpokenUnitProperty);
            set => SetValue(SpokenUnitProperty, value);
        }

        public int Decimals {
            get => GetValue(DecimalsProperty);
            set => SetValue(DecimalsProperty, value);
        }

        public bool IsEmpty {
            get => GetValue(IsEmptyProperty);
            set => SetValue(IsEmptyProperty, value);
        }

        public string? SpokenPlaceholder {
            get => GetValue(SpokenPlaceholderProperty);
            set => SetValue(SpokenPlaceholderProperty, value);
        }

        public string? Placeholder {
            get => GetValue(PlaceholderProperty);
            set => SetValue(PlaceholderProperty, value);
        }

        public bool IsClearable {
            get => GetValue(IsClearableProperty);
            set => SetValue(IsClearableProperty, value);
        }

        public bool ShowsPlusSign {
            get => GetValue(ShowsPlusSignProperty);
            set => SetValue(ShowsPlusSignProperty, value);
        }

        public bool IsWide {
            get => GetValue(IsWideProperty);
            set => SetValue(IsWideProperty, value);
        }

        private TextBox? valueBox;
        private Button? upButton;
        private Button? downButton;
        private TextBlock? unitText;
        private Grid? columns;
        private double fieldWidth = 40;
        private double wideFieldWidth = 72;
        private double arrowColumn = 15;
        private double glyphGap = 6;
        private readonly List<IDisposable> subs = [];

        static Stepper() {
            ValueProperty.Changed.AddClassHandler<Stepper>((s, _) => s.RefreshValueDisplay());
            MinimumProperty.Changed.AddClassHandler<Stepper>((s, _) => s.CoerceValue(ValueProperty));
            MaximumProperty.Changed.AddClassHandler<Stepper>((s, _) => s.CoerceValue(ValueProperty));
            UnitProperty.Changed.AddClassHandler<Stepper>((s, _) => s.RefreshUnitDisplay());
            DecimalsProperty.Changed.AddClassHandler<Stepper>((s, _) => s.RefreshValueDisplay());
IsEmptyProperty.Changed.AddClassHandler<Stepper>((s, _) => s.RefreshValueDisplay());
            PlaceholderProperty.Changed.AddClassHandler<Stepper>((s, _) => s.RefreshValueDisplay());
            ShowsPlusSignProperty.Changed.AddClassHandler<Stepper>((s, _) => s.RefreshValueDisplay());
            IsWideProperty.Changed.AddClassHandler<Stepper>((s, _) => s.ApplyFieldWidth());
            AutomationProperties.NameProperty.Changed.AddClassHandler<Stepper>((s, _) => s.ApplyButtonNames());
        }

        private static double CoerceValue(AvaloniaObject sender, double value) =>
            Math.Clamp(value, ((Stepper)sender).Minimum, ((Stepper)sender).Maximum);

        protected override void OnApplyTemplate(TemplateAppliedEventArgs e) {
            base.OnApplyTemplate(e);

            if (valueBox is not null) {
                valueBox.RemoveHandler(InputElement.KeyDownEvent, OnValueBoxKeyDown);
                valueBox.LostFocus -= OnValueBoxLostFocus;
            }
            if (upButton is not null)
                upButton.Click -= OnUpClicked;
            if (downButton is not null)
                downButton.Click -= OnDownClicked;

            valueBox = e.NameScope.Find<TextBox>("PART_ValueBox");
            upButton = e.NameScope.Find<Button>("PART_Up");
            downButton = e.NameScope.Find<Button>("PART_Down");
            unitText = e.NameScope.Find<TextBlock>("PART_Unit");
            columns = e.NameScope.Find<Grid>("PART_Columns");

            if (valueBox is not null) {
                //Tunnel, ahead of TextBox's own bubble-phase Up/Down caret movement, so a single-line box never eats our step keys.
                valueBox.AddHandler(InputElement.KeyDownEvent, OnValueBoxKeyDown, RoutingStrategies.Tunnel);
                valueBox.LostFocus += OnValueBoxLostFocus;
            }
            if (upButton is not null)
                upButton.Click += OnUpClicked;
            if (downButton is not null)
                downButton.Click += OnDownClicked;

            if (columns is not null) {
                columns.ColumnDefinitions[0].Width = new GridLength(1, GridUnitType.Star);
                if (columns.ColumnDefinitions.Count > 2)
                    columns.ColumnDefinitions[2].Width = new GridLength(arrowColumn);
            }
            ApplyFieldWidth();
            ApplyButtonNames();

            RefreshValueDisplay();
            RefreshUnitDisplay();
        }

        protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e) {
            base.OnAttachedToVisualTree(e);
            Subscribe();
        }

        protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e) {
            base.OnDetachedFromVisualTree(e);
            Unsubscribe();
        }

        private void Subscribe() {
            Unsubscribe();
            subs.Add(this.GetResourceObservable("Foreman.Size.StepperFieldWidth").Subscribe(new ResourceSinks.DoubleSink(v => {
                fieldWidth = v;
                ApplyFieldWidth();
            }, fieldWidth)));
            subs.Add(this.GetResourceObservable("Foreman.Size.StepperFieldWidthWide").Subscribe(new ResourceSinks.DoubleSink(v => {
                wideFieldWidth = v;
                ApplyFieldWidth();
            }, wideFieldWidth)));
            subs.Add(this.GetResourceObservable("Foreman.Size.StepperArrowColumn").Subscribe(new ResourceSinks.DoubleSink(v => {
                arrowColumn = v;
                if (columns is { ColumnDefinitions.Count: > 2 })
                    columns.ColumnDefinitions[2].Width = new GridLength(v);
            }, arrowColumn)));
            subs.Add(this.GetResourceObservable("Foreman.Size.ControlGlyphGap").Subscribe(new ResourceSinks.DoubleSink(v => {
                glyphGap = v;
                RefreshUnitDisplay();
            }, glyphGap)));
        }

        private void Unsubscribe() {
            foreach (IDisposable sub in subs)
                sub.Dispose();
            subs.Clear();
        }

        private void ApplyButtonNames() {
            string label = AutomationProperties.GetName(this) is { Length: > 0 } name ? " " + name : "";
            if (upButton is not null && upButton.GetValue(AutomationProperties.NameProperty) is { Length: > 0 })
                AutomationProperties.SetName(upButton, "Increase" + label);
            if (downButton is not null && downButton.GetValue(AutomationProperties.NameProperty) is { Length: > 0 })
                AutomationProperties.SetName(downButton, "Decrease" + label);
        }

        private void ApplyFieldWidth() {
            if (columns is not null)
                columns.ColumnDefinitions[0].MinWidth = IsWide ? wideFieldWidth : fieldWidth;
        }

        private void OnUpClicked(object? sender, RoutedEventArgs e) => Step(Increment);

        private void OnDownClicked(object? sender, RoutedEventArgs e) => Step(-Increment);

        private void OnValueBoxLostFocus(object? sender, RoutedEventArgs e) => CommitText();

        private void OnValueBoxKeyDown(object? sender, KeyEventArgs e) {
            if (e.Key is Key.Up or Key.Down && Chrome.Current != UiChrome.Mac && e.KeyModifiers.HasFlag(Chrome.Current.PrimaryModifier()))
                return;
            switch (e.Key) {
                case Key.Up:
                    Step(StepAmount(e.KeyModifiers));
                    e.Handled = true;
                    break;
                case Key.Down:
                    Step(-StepAmount(e.KeyModifiers));
                    e.Handled = true;
                    break;
                case Key.PageUp when Chrome.Current != UiChrome.Mac:
                    Step(Increment * PageSteps);
                    e.Handled = true;
                    break;
                case Key.PageDown when Chrome.Current != UiChrome.Mac:
                    Step(-Increment * PageSteps);
                    e.Handled = true;
                    break;
                case Key.Enter:
                    CommitText();
                    e.Handled = true;
                    break;
            }
        }

        private double StepAmount(KeyModifiers modifiers) =>
            modifiers.HasFlag(KeyModifiers.Shift) ? Increment * 10 : Increment;

        private void Step(double delta) {
            Value += delta;
            IsEmpty = false;
        }

        private void CommitText() {
            if (valueBox is null)
                return;

            if (IsClearable && string.IsNullOrWhiteSpace(valueBox.Text)) {
                IsEmpty = true;
                RefreshValueDisplay();
            } else if (double.TryParse(valueBox.Text, NumberStyles.Float, CultureInfo.InvariantCulture, out double parsed)) {
                Value = parsed;
                IsEmpty = false;
            }
            else
                RefreshValueDisplay();
        }

        private void RefreshValueDisplay() {
            if (valueBox is null)
                return;
            valueBox.PlaceholderText = Placeholder;
            valueBox.Text = IsEmpty ? "" : FormattedValue;
        }

        private string FormattedValue {
            get {
                string text = Value.ToString("F" + Decimals, CultureInfo.InvariantCulture);
                return ShowsPlusSign && Value > 0 ? "+" + text : text;
            }
        }

        private string SpokenNumber {
            get {
                if (IsEmpty)
                    return SpokenPlaceholder ?? Placeholder ?? "";
                string text = Value.ToString(Decimals > 0 ? "0." + new string('#', Decimals) : "0", CultureInfo.InvariantCulture);
                return ShowsPlusSign && Value > 0 ? "plus " + text : text;
            }
        }

        protected override AutomationPeer OnCreateAutomationPeer() => new StepperAutomationPeer(this);

        private sealed class StepperAutomationPeer : ControlAutomationPeer, IRangeValueProvider, IValueProvider {
            public StepperAutomationPeer(Stepper owner) : base(owner) {
                owner.PropertyChanged += OwnerPropertyChanged;
            }

            private Stepper Stepper => (Stepper)Owner;

            private void OwnerPropertyChanged(object? sender, AvaloniaPropertyChangedEventArgs e) {
                if (e.Property == ValueProperty)
                    RaisePropertyChangedEvent(RangeValuePatternIdentifiers.ValueProperty, e.OldValue, e.NewValue);
                else if (e.Property == MinimumProperty)
                    RaisePropertyChangedEvent(RangeValuePatternIdentifiers.MinimumProperty, e.OldValue, e.NewValue);
                else if (e.Property == MaximumProperty)
                    RaisePropertyChangedEvent(RangeValuePatternIdentifiers.MaximumProperty, e.OldValue, e.NewValue);
            }

            protected override AutomationControlType GetAutomationControlTypeCore() => AutomationControlType.Spinner;
            protected override string GetLocalizedControlTypeCore() => "stepper";

            protected override IReadOnlyList<AutomationPeer>? GetChildrenCore() => null;
            protected override bool HasKeyboardFocusCore() => Stepper.IsKeyboardFocusWithin;
            protected override bool IsKeyboardFocusableCore() => Stepper.valueBox?.Focusable == true;
            protected override void SetFocusCore() => Stepper.valueBox?.Focus();

            bool IRangeValueProvider.IsReadOnly => !Stepper.IsEnabled;
            double IRangeValueProvider.Minimum => Stepper.Minimum;
            double IRangeValueProvider.Maximum => Stepper.Maximum;
            double IRangeValueProvider.Value => Stepper.Value;
            double IRangeValueProvider.SmallChange => Stepper.Increment;
            double IRangeValueProvider.LargeChange => Stepper.StepAmount(KeyModifiers.Shift);
            void IRangeValueProvider.SetValue(double value) {
                Stepper.SetCurrentValue(ValueProperty, value);
                Stepper.IsEmpty = false;
            }

            bool IValueProvider.IsReadOnly => true;
            string? IValueProvider.Value => Stepper.IsEmpty && Stepper.IsClearable ? Stepper.SpokenNumber : SpokenValue.Describe(Stepper.SpokenNumber, Stepper.Unit, Stepper.SpokenUnit);
            void IValueProvider.SetValue(string? value) { }
        }

        private void RefreshUnitDisplay() {
            if (unitText is null)
                return;
            bool hasUnit = !string.IsNullOrEmpty(Unit);
            unitText.Text = Unit;
            unitText.IsVisible = hasUnit;
            unitText.Margin = hasUnit ? new Thickness(0, 0, glyphGap, 0) : default;
        }

    }

    internal sealed class StepperField : TextBox {
        protected override Type StyleKeyOverride => typeof(TextBox);

        protected override AutomationPeer OnCreateAutomationPeer() =>
            TemplatedParent is Control owner ? ControlAutomationPeer.CreatePeerForElement(owner) : base.OnCreateAutomationPeer();
    }
}
