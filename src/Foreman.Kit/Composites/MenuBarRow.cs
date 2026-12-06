using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Foreman.Kit.Platform;
using System;
using System.Collections.Generic;

namespace Foreman.Kit.Composites {
    public sealed class MenuBarRow : TemplatedControl {
        protected override Type StyleKeyOverride => typeof(MenuBarRow);

        public static readonly StyledProperty<NativeMenu?> MenuProperty =
            AvaloniaProperty.Register<MenuBarRow, NativeMenu?>(nameof(Menu));

        public static readonly StyledProperty<bool> IsExportedProperty =
            AvaloniaProperty.Register<MenuBarRow, bool>(nameof(IsExported));

        static MenuBarRow() {
            MenuProperty.Changed.AddClassHandler<MenuBarRow>((row, _) => row.Rebuild());
            IsExportedProperty.Changed.AddClassHandler<MenuBarRow>((row, e) => row.SetCurrentValue(IsVisibleProperty, e.NewValue is not true));
        }

        private Avalonia.Controls.Menu? host;
        private readonly List<IDisposable> subscriptions = [];

        public NativeMenu? Menu {
            get => GetValue(MenuProperty);
            set => SetValue(MenuProperty, value);
        }

        public bool IsExported {
            get => GetValue(IsExportedProperty);
            set => SetValue(IsExportedProperty, value);
        }

        public event EventHandler<NativeMenuItem>? SubmenuOpening;

        public void OpenFirstMenu() {
            if (host?.Items.Count > 0 && host.Items[0] is MenuItem first)
                first.Open();
        }

        protected override void OnApplyTemplate(TemplateAppliedEventArgs e) {
            base.OnApplyTemplate(e);
            host = e.NameScope.Find<Avalonia.Controls.Menu>("PART_Menu");
            Rebuild();
        }

        private void Rebuild() {
            foreach (IDisposable subscription in subscriptions)
                subscription.Dispose();
            subscriptions.Clear();
            if (host is null)
                return;
            host.Items.Clear();
            if (Menu is null)
                return;
            foreach (NativeMenuItemBase item in Menu.Items)
                if (Convert(item, topLevel: true) is { } converted)
                    host.Items.Add(converted);
        }

        private Control? Convert(NativeMenuItemBase source, bool topLevel) {
            if (source is NativeMenuItemSeparator || source is not NativeMenuItem native)
                return new Separator();
            var item = new MenuItem {
                Command = native.Command,
                CommandParameter = native.CommandParameter,
                IsEnabled = native.IsEnabled,
                IsVisible = native.IsVisible,
                ToggleType = native.ToggleType,
                IsChecked = native.IsChecked,
            };
            item.Header = topLevel ? native.Header : RowHeader(native);
            if (native.Menu is { } submenu) {
                foreach (NativeMenuItemBase child in submenu.Items)
                    if (Convert(child, topLevel: false) is { } converted)
                        item.Items.Add(converted);
                item.SubmenuOpened += (_, _) => SubmenuOpening?.Invoke(this, native);
            }
            subscriptions.Add(native.GetObservable(NativeMenuItem.IsEnabledProperty).Subscribe(new Sink<bool>(v => item.IsEnabled = v)));
            subscriptions.Add(native.GetObservable(NativeMenuItem.IsCheckedProperty).Subscribe(new Sink<bool>(v => item.IsChecked = v)));
            subscriptions.Add(native.GetObservable(NativeMenuItem.IsVisibleProperty).Subscribe(new Sink<bool>(v => item.IsVisible = v)));
            subscriptions.Add(native.GetObservable(NativeMenuItem.HeaderProperty).Subscribe(new Sink<string?>(_ => item.Header = topLevel ? native.Header : RowHeader(native))));
            subscriptions.Add(native.GetObservable(NativeMenuItem.GestureProperty).Subscribe(new Sink<KeyGesture?>(_ => item.Header = topLevel ? native.Header : RowHeader(native))));
            return item;
        }

        private static Grid RowHeader(NativeMenuItem native) {
            var grid = new Grid { ColumnDefinitions = ColumnDefinitions.Parse("*,Auto") };
            grid.Children.Add(new AccessText { Text = native.Header, VerticalAlignment = VerticalAlignment.Center });
            if (native.Gesture is { } gesture) {
                var shortcut = new TextBlock {
                    Name = "ShortcutText",
                    Text = ShortcutText.Format(gesture, Chrome.Current),
                    Margin = new Thickness(24, 0, 0, 0),
                    Opacity = 0.6,
                    VerticalAlignment = VerticalAlignment.Center,
                };
                Grid.SetColumn(shortcut, 1);
                grid.Children.Add(shortcut);
            }
            return grid;
        }

        private sealed class Sink<T>(Action<T> onNext) : IObserver<T> {
            public void OnNext(T value) => onNext(value);
            public void OnError(Exception error) { }
            public void OnCompleted() { }
        }
    }
}
