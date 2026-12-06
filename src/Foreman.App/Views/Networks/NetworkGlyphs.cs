using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Media;
using Avalonia.Styling;
using Foreman.App.Services;
using Foreman.Kit.Platform;
using System;

namespace Foreman.App.Views.Networks {
    internal static class NetworkGlyphs {
        public static Path Create(string key, string? strokeKey = null) {
            var path = new Path {
                Theme = KitTheme("Kit.Glyph"),
                Data = Application.Current!.TryGetResource(key, null, out object? geometry) ? geometry as Geometry : null,
                HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Center,
                VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center,
                IsHitTestVisible = false,
            };
            if (strokeKey is not null)
                LiveBrush.Bind(path, Shape.StrokeProperty, strokeKey);
            return path;
        }

        public static Path CreateFilled(string key, string fillKey) {
            Path path = Create(key);
            path.Stroke = null;
            LiveBrush.Bind(path, Shape.FillProperty, fillKey);
            return path;
        }

        public static IImage? Image(string key, string strokeKey) {
            Application app = Application.Current!;
            if (!app.TryGetResource(key, null, out object? geometry) || geometry is not Geometry data
                || !app.TryGetResource(strokeKey, app.ActualThemeVariant, out object? color))
                return null;
            IBrush? stroke = color switch { IBrush brush => brush, Color value => new SolidColorBrush(value), _ => null };
            if (stroke is null)
                return null;
            var pen = new Pen(stroke, 1.5, lineCap: PenLineCap.Round, lineJoin: PenLineJoin.Round);
            return new DrawingImage(new GeometryDrawing { Geometry = data, Pen = pen });
        }

        public static double StepperWidth(double builtWidth) => Chrome.Current == UiChrome.Gnome ? builtWidth + 28 : builtWidth;

        public static double FixedStepperWidth => Chrome.Current == UiChrome.Gnome ? 100 : double.NaN;

        public static string KindKey(bool trains, int size) => $"{(trains ? "Kit.Glyph.Train" : "Kit.Glyph.Bots")}.{size}";

        public static ControlTheme KitTheme(string key) {
            Application.Current!.TryGetResource(key, null, out object? theme);
            return theme as ControlTheme ?? throw new InvalidOperationException($"Networks: kit theme '{key}' not found.");
        }
    }
}
