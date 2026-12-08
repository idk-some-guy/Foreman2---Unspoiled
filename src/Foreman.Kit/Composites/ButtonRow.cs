using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Foreman.Kit.Platform;
using System;
using System.Collections.Specialized;
using System.Linq;

namespace Foreman.Kit.Composites {
    public enum ButtonRowRole { Helper, Other, Cancel, Default, Destructive }

    public class ButtonRow : ItemsControl {
        protected override Type StyleKeyOverride => typeof(ButtonRow);

        public static readonly AttachedProperty<ButtonRowRole> RoleProperty =
            AvaloniaProperty.RegisterAttached<ButtonRow, Button, ButtonRowRole>("Role", ButtonRowRole.Other);

        public static ButtonRowRole GetRole(Button button) => button.GetValue(RoleProperty);
        public static void SetRole(Button button, ButtonRowRole value) => button.SetValue(RoleProperty, value);

        public static readonly StyledProperty<bool> IsCenteredProperty =
            AvaloniaProperty.Register<ButtonRow, bool>(nameof(IsCentered));

        public bool IsCentered {
            get => GetValue(IsCenteredProperty);
            set => SetValue(IsCenteredProperty, value);
        }

        public static readonly StyledProperty<bool> IsFilledProperty =
            AvaloniaProperty.Register<ButtonRow, bool>(nameof(IsFilled));

        public bool IsFilled {
            get => GetValue(IsFilledProperty);
            set => SetValue(IsFilledProperty, value);
        }

        public event EventHandler<ButtonRowRole>? DefaultInvoked;
        public event EventHandler? CancelInvoked;
        public event EventHandler? DestructiveInvoked;

        static ButtonRow() {
            IsCenteredProperty.Changed.AddClassHandler<ButtonRow>((r, _) => r.PseudoClasses.Set(":centered", r.IsCentered));
            IsFilledProperty.Changed.AddClassHandler<ButtonRow>((r, _) => r.ApplyRoles());
        }

        internal UiChrome RowChrome { get; } = Chrome.Current;

        public ButtonRow() {
            AddHandler(KeyDownEvent, OnKeyDown, RoutingStrategies.Tunnel);
            if (Items is INotifyCollectionChanged incc)
                incc.CollectionChanged += OnItemsChanged;
        }

        protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e) {
            base.OnAttachedToVisualTree(e);
            ApplyRoles();
        }

        private void OnItemsChanged(object? sender, NotifyCollectionChangedEventArgs e) => ApplyRoles();

        private void ApplyRoles() {
            Button[] buttons = [.. Items.OfType<Button>()];
            foreach (Button b in buttons) {
                b.HorizontalAlignment = IsFilled ? HorizontalAlignment.Stretch : HorizontalAlignment.Left;
                b.Classes.Set("primary", false);
                b.Classes.Set("destructive", GetRole(b) == ButtonRowRole.Destructive);
                b.Classes.Set("plain", GetRole(b) == ButtonRowRole.Helper);
            }

            Button? effective = EffectiveDefault();
            if (effective is not null && (buttons.Length > 1 || GetRole(effective) == ButtonRowRole.Default))
                effective.Classes.Set("primary", true);
            foreach (Button b in buttons)
                b.IsDefault = ReferenceEquals(b, effective);
        }

        private static Button? Find(Button[] buttons, ButtonRowRole role) =>
            buttons.FirstOrDefault(b => GetRole(b) == role);

        private ((int? Default, int? Cancel, int? InitialFocus) Keys, Button[] Buttons) Resolve() {
            Button[] buttons = [.. Items.OfType<Button>()];
            return (ButtonRowPanel.Keys([.. buttons.Select(GetRole)], RowChrome.ButtonOrder()), buttons);
        }

        private static Button? At(Button[] buttons, int? index) => index is { } i ? buttons[i] : null;

        public bool TryInvokeDefault() {
            Button? button = EffectiveDefault();
            if (!Click(button))
                return false;
            DefaultInvoked?.Invoke(this, GetRole(button!));
            return true;
        }

        public bool TryInvokeCancel() {
            if (!Click(EffectiveCancel()))
                return false;
            CancelInvoked?.Invoke(this, EventArgs.Empty);
            return true;
        }

        public bool TryInvokeDestructive() {
            Button[] buttons = [.. Items.OfType<Button>()];
            if (!Click(Find(buttons, ButtonRowRole.Destructive)))
                return false;
            DestructiveInvoked?.Invoke(this, EventArgs.Empty);
            return true;
        }

        public Button? ResolveDefaultButton() => EffectiveDefault();

        public Button? ResolveInitialFocusButton() {
            var (keys, buttons) = Resolve();
            return At(buttons, keys.InitialFocus);
        }

        private Button? EffectiveDefault() {
            var (keys, buttons) = Resolve();
            return At(buttons, keys.Default);
        }

        private Button? EffectiveCancel() {
            var (keys, buttons) = Resolve();
            return At(buttons, keys.Cancel);
        }

        private static bool Click(Button? button) {
            if (button is null || !button.IsEffectivelyEnabled)
                return false;
            var click = new RoutedEventArgs(Button.ClickEvent);
            button.RaiseEvent(click);
            if (!click.Handled && button.Command is { } command && command.CanExecute(button.CommandParameter))
                command.Execute(button.CommandParameter);
            return true;
        }

        private void OnKeyDown(object? sender, KeyEventArgs e) {
            if (RowChrome.ConfirmDestructiveChord() is { } confirm && confirm.Matches(e)) {
                if (TryInvokeDestructive())
                    e.Handled = true;
                return;
            }
            switch (e.Key) {
                case Key.Enter:
                    if (TryInvokeDefault())
                        e.Handled = true;
                    break;
                case Key.Escape:
                    if (TryInvokeCancel())
                        e.Handled = true;
                    break;
                case Key.OemPeriod when e.KeyModifiers == RowChrome.PrimaryModifier():
                    if (TryInvokeCancel())
                        e.Handled = true;
                    break;
            }
        }
    }
}
