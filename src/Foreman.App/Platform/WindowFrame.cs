using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Markup.Xaml.MarkupExtensions;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.Threading;
using Foreman.App.Services;
using Foreman.Kit.Composites;
using Foreman.Kit.Controls;
using Foreman.Kit.Platform;
using Foreman.Kit.Platform.Linux;
using System.Linq;

namespace Foreman.App.Platform {
    internal static class WindowFrame {
        internal const double HeaderBarHeight = 46;

        internal static double HeaderExtra => Chrome.Current == UiChrome.Gnome ? HeaderBarHeight * WindowScaler.CurrentScale : 0;

        internal static HeaderBar? Install(Window window, string name, string? headerTitle = null, bool showButtons = true, bool closeOnly = false, bool growWindow = true) {
            UiChrome chrome = Chrome.Current;
            if (chrome == UiChrome.Mac)
                return null;
            window.Title = WindowTitles.Fixed(name, chrome);
            ApplyDecorations(window, chrome);
            if (closeOnly)
                window.CanMinimize = false;
            if (chrome == UiChrome.Kde)
                return null;
            window.ExtendClientAreaTitleBarHeightHint = HeaderExtra;
            HeaderBar bar = new() {
                Theme = Application.Current!.TryGetResource("Kit.HeaderBar", null, out object? theme) ? (ControlTheme)theme! : null,
                Kind = HeaderBarKind.Secondary,
                Layout = ButtonLayoutFor(closeOnly),
                Title = headerTitle,
                ShowWindowButtons = showButtons,
            };
            FollowCurrentLayout(bar, closeOnly);
            var frame = new Grid { RowDefinitions = RowDefinitions.Parse("Auto,*") };
            frame.Children.Add(bar);
            if (window.Content is Control content) {
                window.Content = null;
                Grid.SetRow(content, 1);
                frame.Children.Add(content);
            }
            window.Content = frame;
            if (growWindow)
                Grow(window);
            return bar;
        }

        internal static void ApplyDecorations(Window window, UiChrome chrome) {
            bool server = chrome != UiChrome.Gnome;
            window.ExtendClientAreaToDecorationsHint = !server;
            window.WindowDecorations = server ? WindowDecorations.Full : Chrome.HostIsMac ? WindowDecorations.None : WindowDecorations.BorderOnly;
        }

        internal static ToolbarItem CreateMainMenuItem() {
            var item = new ToolbarItem {
                Name = "MainMenuButton",
                Theme = Application.Current!.TryGetResource("Kit.ToolbarItem", null, out object? theme) ? theme as ControlTheme : null,
                Glyph = Application.Current.TryGetResource("Kit.Glyph.Menu.20", null, out object? glyph) ? glyph as Geometry : null,
                AutomationName = "Main Menu",
                Tooltip = MainWindow.MainMenuTooltip,
                VerticalAlignment = VerticalAlignment.Center,
            };
            item.Classes.Add("icon-only");
            item.Bind(Layoutable.WidthProperty, new DynamicResourceExtension("Foreman.Size.ToolbarItemIconOnlyWidth"));
            return item;
        }

        //WindowMinSizeScale captures MinHeight at construction, so Install must run before it.
        private static void Grow(Window window) {
            if (!double.IsNaN(window.Height))
                window.Height += HeaderExtra;
            if (window.MinHeight > 0)
                window.MinHeight += HeaderBarHeight;
        }

        internal static ButtonLayout ButtonLayoutFor(bool closeOnly) => closeOnly ? CloseOnly(ButtonLayout.Current) : ButtonLayout.Current;

        internal static void FollowCurrentLayout(HeaderBar bar, bool closeOnly) {
            void Apply() => Dispatcher.UIThread.Post(() => bar.Layout = ButtonLayoutFor(closeOnly));
            bar.AttachedToVisualTree += (_, _) => {
                ButtonLayout.CurrentChanged += Apply;
                bar.Layout = ButtonLayoutFor(closeOnly);
            };
            bar.DetachedFromVisualTree += (_, _) => ButtonLayout.CurrentChanged -= Apply;
        }

        private static ButtonLayout CloseOnly(ButtonLayout layout) {
            var leading = layout.Leading.Where(k => k == WindowButtonKind.Close).ToList();
            var trailing = layout.Trailing.Where(k => k == WindowButtonKind.Close).ToList();
            return leading.Count + trailing.Count == 0 ? new ButtonLayout([], [WindowButtonKind.Close]) : new ButtonLayout(leading, trailing);
        }
    }
}
