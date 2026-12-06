using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Layout;
using Foreman.Kit.Platform;
using System;
using System.Collections.Generic;

namespace Foreman.Kit.Composites {
    internal static class NativeMenuItems {
        internal static Control Convert(NativeMenuItemBase source, bool topLevel, List<IDisposable> subscriptions, Action<NativeMenuItem> submenuOpening) {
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
                    item.Items.Add(Convert(child, topLevel: false, subscriptions, submenuOpening));
                item.SubmenuOpened += (_, _) => submenuOpening(native);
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
