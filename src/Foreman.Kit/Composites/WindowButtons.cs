using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Chrome;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Foreman.Kit.Platform.Linux;
using System;
using System.Collections.Generic;

namespace Foreman.Kit.Composites {
    public sealed class WindowButtons : TemplatedControl {
        protected override Type StyleKeyOverride => typeof(WindowButtons);

        public static readonly StyledProperty<IReadOnlyList<WindowButtonKind>> ButtonsProperty =
            AvaloniaProperty.Register<WindowButtons, IReadOnlyList<WindowButtonKind>>(nameof(Buttons), [WindowButtonKind.Close]);

        private StackPanel? host;
        private Button? maximizeButton;
        private IDisposable? stateSubscription;
        private Window? window;

        static WindowButtons() {
            ButtonsProperty.Changed.AddClassHandler<WindowButtons>((buttons, _) => buttons.Rebuild());
        }

        public IReadOnlyList<WindowButtonKind> Buttons {
            get => GetValue(ButtonsProperty);
            set => SetValue(ButtonsProperty, value);
        }

        protected override void OnApplyTemplate(TemplateAppliedEventArgs e) {
            base.OnApplyTemplate(e);
            host = e.NameScope.Find<StackPanel>("PART_Buttons");
            Rebuild();
        }

        protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e) {
            base.OnAttachedToVisualTree(e);
            window = TopLevel.GetTopLevel(this) as Window;
            stateSubscription?.Dispose();
            stateSubscription = window?.GetObservable(Window.WindowStateProperty).Subscribe(new StateSink(SyncMaximize));
            SyncMaximize();
        }

        protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e) {
            base.OnDetachedFromVisualTree(e);
            stateSubscription?.Dispose();
            stateSubscription = null;
            window = null;
        }

        private void Rebuild() {
            if (host is null)
                return;
            host.Children.Clear();
            maximizeButton = null;
            foreach (WindowButtonKind kind in Buttons)
                host.Children.Add(Create(kind));
            SyncMaximize();
        }

        private Button Create(WindowButtonKind kind) {
            string name = kind.ToString();
            var button = new Button {
                Name = "PART_" + name,
                Focusable = false,
                Theme = (Avalonia.Styling.ControlTheme)this.FindResource(kind switch {
                    WindowButtonKind.Close => "Kit.WindowButton.Close",
                    WindowButtonKind.Minimize => "Kit.WindowButton.Minimize",
                    _ => "Kit.WindowButton.Maximize",
                })!,
            };
            WindowDecorationProperties.SetElementRole(button, kind switch {
                WindowButtonKind.Close => WindowDecorationsElementRole.CloseButton,
                WindowButtonKind.Minimize => WindowDecorationsElementRole.MinimizeButton,
                _ => WindowDecorationsElementRole.MaximizeButton,
            });
            Label(button, name);
            button.Click += (_, _) => Activate(kind);
            if (kind == WindowButtonKind.Maximize)
                maximizeButton = button;
            return button;
        }

        private static void Label(Button button, string text) {
            AutomationProperties.SetName(button, text);
            ToolTip.SetTip(button, text);
        }

        private void SyncMaximize() {
            if (maximizeButton is null)
                return;
            bool maximized = window?.WindowState == WindowState.Maximized;
            maximizeButton.Classes.Set("restore", maximized);
            Label(maximizeButton, maximized ? "Restore" : "Maximize");
        }

        private void Activate(WindowButtonKind kind) {
            if (TopLevel.GetTopLevel(this) is not Window target)
                return;
            switch (kind) {
                case WindowButtonKind.Close:
                    target.Close();
                    break;
                case WindowButtonKind.Minimize:
                    target.WindowState = WindowState.Minimized;
                    break;
                default:
                    target.WindowState = target.WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
                    break;
            }
        }

        private sealed class StateSink(Action onNext) : IObserver<WindowState> {
            public void OnNext(WindowState value) => onNext();
            public void OnError(Exception error) { }
            public void OnCompleted() { }
        }
    }
}
