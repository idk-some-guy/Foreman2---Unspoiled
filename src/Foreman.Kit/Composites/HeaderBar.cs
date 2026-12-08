using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Chrome;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Foreman.Kit.Platform.Linux;
using System;

namespace Foreman.Kit.Composites {
    public enum HeaderBarKind { Main, Secondary }

    public sealed class HeaderBar : TemplatedControl {
        protected override Type StyleKeyOverride => typeof(HeaderBar);

        public static readonly StyledProperty<string?> TitleProperty = AvaloniaProperty.Register<HeaderBar, string?>(nameof(Title));
        public static readonly StyledProperty<string?> SubtitleProperty = AvaloniaProperty.Register<HeaderBar, string?>(nameof(Subtitle));
        public static readonly StyledProperty<object?> StartContentProperty = AvaloniaProperty.Register<HeaderBar, object?>(nameof(StartContent));
        public static readonly StyledProperty<object?> CenterContentProperty = AvaloniaProperty.Register<HeaderBar, object?>(nameof(CenterContent));
        public static readonly StyledProperty<object?> EndContentProperty = AvaloniaProperty.Register<HeaderBar, object?>(nameof(EndContent));
        public static readonly StyledProperty<HeaderBarKind> KindProperty = AvaloniaProperty.Register<HeaderBar, HeaderBarKind>(nameof(Kind));
        public static readonly StyledProperty<ButtonLayout> LayoutProperty = AvaloniaProperty.Register<HeaderBar, ButtonLayout>(nameof(Layout), ButtonLayout.Fallback);
        public static readonly StyledProperty<bool> ShowWindowButtonsProperty = AvaloniaProperty.Register<HeaderBar, bool>(nameof(ShowWindowButtons), true);
        public static readonly StyledProperty<string?> SidebarTitleProperty = AvaloniaProperty.Register<HeaderBar, string?>(nameof(SidebarTitle));
        public static readonly StyledProperty<double> SidebarWidthProperty = AvaloniaProperty.Register<HeaderBar, double>(nameof(SidebarWidth));

        private WindowButtons? leading;
        private WindowButtons? trailing;
        private Border? sidebar;
        private Panel? titleBox;
        private TextBlock? subtitleText;

        static HeaderBar() {
            KindProperty.Changed.AddClassHandler<HeaderBar>((bar, _) => bar.SyncKind());
            LayoutProperty.Changed.AddClassHandler<HeaderBar>((bar, _) => bar.SyncButtons());
            ShowWindowButtonsProperty.Changed.AddClassHandler<HeaderBar>((bar, _) => bar.SyncButtons());
            SidebarWidthProperty.Changed.AddClassHandler<HeaderBar>((bar, _) => bar.SyncSidebar());
            TitleProperty.Changed.AddClassHandler<HeaderBar>((bar, _) => bar.SyncTitle());
            SubtitleProperty.Changed.AddClassHandler<HeaderBar>((bar, _) => bar.SyncTitle());
        }

        public HeaderBar() => SyncKind();

        public string? Title {
            get => GetValue(TitleProperty);
            set => SetValue(TitleProperty, value);
        }

        public string? Subtitle {
            get => GetValue(SubtitleProperty);
            set => SetValue(SubtitleProperty, value);
        }

        public object? StartContent {
            get => GetValue(StartContentProperty);
            set => SetValue(StartContentProperty, value);
        }

        public object? CenterContent {
            get => GetValue(CenterContentProperty);
            set => SetValue(CenterContentProperty, value);
        }

        public object? EndContent {
            get => GetValue(EndContentProperty);
            set => SetValue(EndContentProperty, value);
        }

        public HeaderBarKind Kind {
            get => GetValue(KindProperty);
            set => SetValue(KindProperty, value);
        }

        public ButtonLayout Layout {
            get => GetValue(LayoutProperty);
            set => SetValue(LayoutProperty, value);
        }

        public bool ShowWindowButtons {
            get => GetValue(ShowWindowButtonsProperty);
            set => SetValue(ShowWindowButtonsProperty, value);
        }

        public string? SidebarTitle {
            get => GetValue(SidebarTitleProperty);
            set => SetValue(SidebarTitleProperty, value);
        }

        public double SidebarWidth {
            get => GetValue(SidebarWidthProperty);
            set => SetValue(SidebarWidthProperty, value);
        }

        protected override void OnApplyTemplate(TemplateAppliedEventArgs e) {
            base.OnApplyTemplate(e);
            leading = e.NameScope.Find<WindowButtons>("PART_Leading");
            trailing = e.NameScope.Find<WindowButtons>("PART_Trailing");
            sidebar = e.NameScope.Find<Border>("PART_Sidebar");
            titleBox = e.NameScope.Find<Panel>("PART_TitleBox");
            subtitleText = e.NameScope.Find<TextBlock>("PART_Subtitle");
            foreach (string part in new[] { "PART_Root", "PART_Content", "PART_TitleBox" })
                if (e.NameScope.Find<Visual>(part) is { } visual)
                    WindowDecorationProperties.SetElementRole(visual, WindowDecorationsElementRole.TitleBar);
            SyncButtons();
            SyncSidebar();
            SyncTitle();
        }

        protected override void OnPointerPressed(PointerPressedEventArgs e) {
            base.OnPointerPressed(e);
            if (e.Handled || e.ClickCount != 2 || !e.GetCurrentPoint(this).Properties.IsLeftButtonPressed || TopLevel.GetTopLevel(this) is not Window window)
                return;
            window.WindowState = window.WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
            e.Handled = true;
        }

        private void SyncKind() {
            PseudoClasses.Set(":main", Kind == HeaderBarKind.Main);
            PseudoClasses.Set(":secondary", Kind == HeaderBarKind.Secondary);
        }

        private void SyncButtons() {
            if (leading is not null) {
                leading.Padding = new Thickness(12, 0, 0, 0);
                leading.Buttons = Layout.Leading;
                leading.IsVisible = ShowWindowButtons && Layout.Leading.Count > 0;
            }
            if (trailing is not null) {
                trailing.Buttons = Layout.Trailing;
                trailing.IsVisible = ShowWindowButtons && Layout.Trailing.Count > 0;
            }
        }

        private void SyncSidebar() => sidebar?.IsVisible = SidebarWidth > 0;

        private void SyncTitle() {
            subtitleText?.IsVisible = !string.IsNullOrEmpty(Subtitle);
            titleBox?.IsVisible = !string.IsNullOrEmpty(Title) || !string.IsNullOrEmpty(Subtitle);
        }
    }
}
