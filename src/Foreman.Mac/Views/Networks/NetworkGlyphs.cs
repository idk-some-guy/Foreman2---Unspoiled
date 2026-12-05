using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Media;
using Avalonia.Styling;
using Foreman.Mac.Services;
using System;

namespace Foreman.Mac.Views.Networks {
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

        public static string KindKey(bool trains, int size) => $"{(trains ? "Kit.Glyph.Train" : "Kit.Glyph.Bots")}.{size}";

        public static ControlTheme KitTheme(string key) {
            Application.Current!.TryGetResource(key, null, out object? theme);
            return theme as ControlTheme ?? throw new InvalidOperationException($"Networks: kit theme '{key}' not found.");
        }
    }
}
