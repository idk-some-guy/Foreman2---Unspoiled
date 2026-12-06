using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Foreman.Kit.Platform;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using GlyphPath = Avalonia.Controls.Shapes.Path;
using GlyphShape = Avalonia.Controls.Shapes.Shape;

namespace Foreman.App.Views {
    internal sealed class FileDropOverlay : Panel {
        private const double CapsuleBottomInset = 16;
        private const double GlyphSize = 12;
        private const double GlyphGap = 6;
        private const double GlyphStroke = 1.2;
        private readonly TextBlock label = new() { VerticalAlignment = VerticalAlignment.Center };
        private readonly Action<IReadOnlyList<string>> onDrop;

        internal Border Frame { get; }
        internal Border Capsule { get; }

        private FileDropOverlay(Action<IReadOnlyList<string>> onDrop) {
            this.onDrop = onDrop;
            IsVisible = false;
            IsHitTestVisible = false;
            ZIndex = 3;
            Frame = new Border { BorderThickness = new Thickness(2) };
            Frame.Bind(Border.BorderBrushProperty, this.GetResourceObservable("Foreman.Color.Accent", ToBrush));
            Frame.Bind(Border.BackgroundProperty, this.GetResourceObservable("Foreman.Color.AccentSoft", ToBrush));
            Capsule = new Border {
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Bottom,
                Margin = new Thickness(0, 0, 0, CapsuleBottomInset),
                Child = new StackPanel {
                    Orientation = Orientation.Horizontal,
                    Spacing = GlyphGap,
                    Children = { BuildGlyph(), label },
                },
            };
            Capsule.Bind(Border.BackgroundProperty, this.GetResourceObservable("Foreman.Color.PopoverMaterial", ToBrush));
            Capsule.Bind(Border.CornerRadiusProperty, this.GetResourceObservable("Foreman.Size.ControlHeightRegular", value => new CornerRadius(value is double height ? height / 2 : 0)));
            Capsule.Bind(HeightProperty, this.GetResourceObservable("Foreman.Size.ControlHeightRegular", value => value as double?));
            Children.Add(Frame);
            Children.Add(Capsule);
        }

        protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e) {
            base.OnAttachedToVisualTree(e);
            Capsule.Padding = new Thickness(Space("Foreman.Space.CapsuleLeading"), 0, Space("Foreman.Space.CapsuleTrailing"), 0);
        }

        private double Space(string key) => this.TryFindResource(key, ActualThemeVariant, out object? value) && value is double space ? space : 0;

        internal static FileDropOverlay? Attach(Window window, Action<IReadOnlyList<string>> onDrop) {
            if (Chrome.HostIsMac)
                return null;
            var overlay = new FileDropOverlay(onDrop);
            if (window.Content is Grid grid) {
                Grid.SetRowSpan(overlay, Math.Max(1, grid.RowDefinitions.Count));
                Grid.SetColumnSpan(overlay, Math.Max(1, grid.ColumnDefinitions.Count));
                grid.Children.Add(overlay);
            } else {
                var host = new Grid();
                if (window.Content is Control content) {
                    window.Content = null;
                    host.Children.Add(content);
                }
                host.Children.Add(overlay);
                window.Content = host;
            }
            DragDrop.SetAllowDrop(window, true);
            window.AddHandler(DragDrop.DragEnterEvent, overlay.OnDragOver);
            window.AddHandler(DragDrop.DragOverEvent, overlay.OnDragOver);
            window.AddHandler(DragDrop.DragLeaveEvent, overlay.OnDragLeave);
            window.AddHandler(DragDrop.DropEvent, overlay.OnDrop);
            return overlay;
        }

        private static IReadOnlyList<string> GraphFiles(DragEventArgs e) =>
            [.. (e.DataTransfer.TryGetFiles() ?? []).Select(file => file.TryGetLocalPath())
                .OfType<string>()
                .Where(path => string.Equals(Path.GetExtension(path), ".fjson", StringComparison.OrdinalIgnoreCase))];

        private void OnDragOver(object? sender, DragEventArgs e) {
            IReadOnlyList<string> files = GraphFiles(e);
            e.DragEffects = files.Count > 0 ? DragDropEffects.Copy : DragDropEffects.None;
            if (files.Count == 0) {
                IsVisible = false;
                return;
            }
            label.Text = files.Count == 1 ? $"Open “{Dialogs.MiddleTruncate(Path.GetFileName(files[0]))}”" : $"Open {files.Count} graphs";
            IsVisible = true;
            e.Handled = true;
        }

        private void OnDragLeave(object? sender, DragEventArgs e) => IsVisible = false;

        private void OnDrop(object? sender, DragEventArgs e) {
            IsVisible = false;
            IReadOnlyList<string> files = GraphFiles(e);
            if (files.Count == 0)
                return;
            e.Handled = true;
            onDrop(files);
        }

        private GlyphPath BuildGlyph() {
            var glyph = new GlyphPath {
                Width = GlyphSize,
                Height = GlyphSize,
                StrokeThickness = GlyphStroke,
                Stretch = Stretch.None,
                VerticalAlignment = VerticalAlignment.Center,
                IsHitTestVisible = false,
            };
            glyph.Bind(GlyphShape.StrokeProperty, label.GetObservable(TextBlock.ForegroundProperty));
            glyph.Bind(GlyphPath.DataProperty, this.GetResourceObservable("Kit.Glyph.Open.12", value => value as Geometry));
            return glyph;
        }

        private static IBrush? ToBrush(object? value) =>
            value switch {
                Color color => new SolidColorBrush(color),
                IBrush brush => brush,
                _ => null,
            };
    }
}
