using Avalonia;
using Avalonia.Automation.Peers;
using Avalonia.Automation.Provider;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Shapes;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using System;
using System.Collections.Generic;

namespace Foreman.Mac.Kit.Composites {
    public class PaletteRow : TemplatedControl {
        protected override Type StyleKeyOverride => typeof(PaletteRow);

        public static readonly StyledProperty<string?> LabelProperty =
            AvaloniaProperty.Register<PaletteRow, string?>(nameof(Label));

        public static readonly StyledProperty<string?> KindProperty =
            AvaloniaProperty.Register<PaletteRow, string?>(nameof(Kind));

        public static readonly StyledProperty<IBrush?> IconProperty =
            AvaloniaProperty.Register<PaletteRow, IBrush?>(nameof(Icon));

        public static readonly StyledProperty<string?> GlyphProperty =
            AvaloniaProperty.Register<PaletteRow, string?>(nameof(Glyph));

        public static readonly StyledProperty<bool> IsSelectedProperty =
            AvaloniaProperty.Register<PaletteRow, bool>(nameof(IsSelected));

        public static readonly StyledProperty<bool> IsKeyProperty =
            AvaloniaProperty.Register<PaletteRow, bool>(nameof(IsKey), true);

        public string? Label {
            get => GetValue(LabelProperty);
            set => SetValue(LabelProperty, value);
        }

        public string? Kind {
            get => GetValue(KindProperty);
            set => SetValue(KindProperty, value);
        }

        public IBrush? Icon {
            get => GetValue(IconProperty);
            set => SetValue(IconProperty, value);
        }

        public string? Glyph {
            get => GetValue(GlyphProperty);
            set => SetValue(GlyphProperty, value);
        }

        public bool IsSelected {
            get => GetValue(IsSelectedProperty);
            set => SetValue(IsSelectedProperty, value);
        }

        public bool IsKey {
            get => GetValue(IsKeyProperty);
            set => SetValue(IsKeyProperty, value);
        }

        public event EventHandler? Activated;

        private Border? fill;
        private Border? selectionFill;
        private Border? iconBox;
        private Path? glyphPath;
        private TextBlock? labelText;
        private TextBlock? kindText;
        private bool hovering;

        private IBrush accentSoft = Brushes.Transparent;
        private IBrush selectionInactive = Brushes.Transparent;
        private IBrush controlBackgroundHover = Brushes.Transparent;
        private IBrush text = Brushes.Transparent;
        private IBrush accentText = Brushes.Transparent;
        private IBrush textTertiary = Brushes.Transparent;
        private IBrush wellBackground = Brushes.Transparent;
        private IBrush border = Brushes.Transparent;
        private static readonly IBrush SelectedGlyphBox = new ImmutableSolidColorBrush(Color.FromArgb(0x2E, 0xFF, 0xFF, 0xFF));
        private FontWeight normalWeight = FontWeight.Normal;
        private FontWeight selectedWeight = FontWeight.SemiBold;
        private readonly List<IDisposable> subs = [];

        static PaletteRow() {
            FocusableProperty.OverrideDefaultValue<PaletteRow>(false);
            IsTabStopProperty.OverrideDefaultValue<PaletteRow>(false);
            IsSelectedProperty.Changed.AddClassHandler<PaletteRow>((r, _) => r.ApplyState());
            IsKeyProperty.Changed.AddClassHandler<PaletteRow>((r, _) => r.ApplyState());
            GlyphProperty.Changed.AddClassHandler<PaletteRow>((r, _) => r.ApplyState());
            IsPointerOverProperty.Changed.AddClassHandler<PaletteRow>((r, e) => {
                r.hovering = e.NewValue is true;
                r.ApplyState();
            });
        }

        public PaletteRow() => AddHandler(PointerReleasedEvent, OnPointerReleased);

        private void OnPointerReleased(object? sender, PointerReleasedEventArgs e) {
            if (e.InitialPressMouseButton == MouseButton.Left)
                RaiseActivated(e.KeyModifiers.HasFlag(KeyModifiers.Alt));
        }

        internal bool OptionHeld { get; private set; }

        internal void RaiseActivated(bool optionHeld = false) {
            OptionHeld = optionHeld;
            try {
                Activated?.Invoke(this, EventArgs.Empty);
            } finally {
                OptionHeld = false;
            }
        }

        protected override void OnApplyTemplate(TemplateAppliedEventArgs e) {
            base.OnApplyTemplate(e);
            fill = e.NameScope.Find<Border>("PART_Fill");
            selectionFill = e.NameScope.Find<Border>("PART_SelectionFill");
            labelText = e.NameScope.Find<TextBlock>("PART_Label");
            kindText = e.NameScope.Find<TextBlock>("PART_Kind");
            iconBox = e.NameScope.Find<Border>("PART_Icon");
            glyphPath = e.NameScope.Find<Path>("PART_Glyph");
            ApplyState();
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
            subs.Add(this.GetResourceObservable("Foreman.Color.AccentSoft").Subscribe(new ResourceSinks.BrushSink(v => { accentSoft = v; ApplyState(); }, accentSoft)));
            subs.Add(this.GetResourceObservable("Foreman.Color.SelectionInactive").Subscribe(new ResourceSinks.BrushSink(v => { selectionInactive = v; ApplyState(); }, selectionInactive)));
            subs.Add(this.GetResourceObservable("Foreman.Color.ControlBackgroundHover").Subscribe(new ResourceSinks.BrushSink(v => { controlBackgroundHover = v; ApplyState(); }, controlBackgroundHover)));
            subs.Add(this.GetResourceObservable("Foreman.Color.Text").Subscribe(new ResourceSinks.BrushSink(v => { text = v; ApplyState(); }, text)));
            subs.Add(this.GetResourceObservable("Foreman.Color.AccentText").Subscribe(new ResourceSinks.BrushSink(v => { accentText = v; ApplyState(); }, accentText)));
            subs.Add(this.GetResourceObservable("Foreman.Color.WellBackground").Subscribe(new ResourceSinks.BrushSink(v => { wellBackground = v; ApplyState(); }, wellBackground)));
            subs.Add(this.GetResourceObservable("Foreman.Color.Border").Subscribe(new ResourceSinks.BrushSink(v => { border = v; ApplyState(); }, border)));
            subs.Add(this.GetResourceObservable("Foreman.Color.TextTertiary").Subscribe(new ResourceSinks.BrushSink(v => { textTertiary = v; ApplyState(); }, textTertiary)));
            subs.Add(this.GetResourceObservable("Foreman.Type.Callout.FontWeight").Subscribe(new ResourceSinks.WeightSink(v => { normalWeight = v; ApplyState(); }, normalWeight)));
            subs.Add(this.GetResourceObservable("Foreman.Type.SectionHeader.FontWeight").Subscribe(new ResourceSinks.WeightSink(v => { selectedWeight = v; ApplyState(); }, selectedWeight)));
        }

        private void Unsubscribe() {
            foreach (IDisposable sub in subs)
                sub.Dispose();
            subs.Clear();
        }

        private void ApplyState() {
            if (fill is null || selectionFill is null)
                return;

            bool showSelectionFill = IsSelected && IsKey;
            fill.Background = IsSelected ? selectionInactive : controlBackgroundHover;
            fill.Opacity = showSelectionFill ? 0 : IsSelected || hovering ? 1 : 0;
            selectionFill.Background = accentSoft;
            selectionFill.Opacity = showSelectionFill ? 1 : 0;

            IBrush foreground = IsSelected && IsKey ? accentText : text;
            if (labelText is not null) {
                labelText.Foreground = foreground;
                labelText.FontWeight = IsSelected && IsKey ? selectedWeight : normalWeight;
            }
            if (kindText is not null)
                kindText.Foreground = textTertiary;
            ApplyGlyph();
        }

        private void ApplyGlyph() {
            if (glyphPath is null || iconBox is null)
                return;
            bool hasGlyph = !string.IsNullOrEmpty(Glyph);
            glyphPath.IsVisible = hasGlyph;
            if (!hasGlyph)
                return;
            bool accent = IsSelected && IsKey;
            iconBox.Background = accent ? SelectedGlyphBox : wellBackground;
            iconBox.BorderBrush = border;
            glyphPath.Stroke = accent ? Brushes.White : text;
            glyphPath.Data = this.TryFindResource(Glyph!, ActualThemeVariant, out object? geometry) ? geometry as Geometry : null;
        }

        protected override AutomationPeer OnCreateAutomationPeer() => new PaletteRowAutomationPeer(this);

        private sealed class PaletteRowAutomationPeer(PaletteRow owner) : ControlAutomationPeer(owner), IInvokeProvider {
            private PaletteRow Row => (PaletteRow)Owner;

            protected override AutomationControlType GetAutomationControlTypeCore() => AutomationControlType.ListItem;

            void IInvokeProvider.Invoke() => Row.RaiseActivated();
        }
    }
}
