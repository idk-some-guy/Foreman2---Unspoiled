using Foreman.Kit.Platform;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Markup.Xaml;
using Avalonia.Platform.Storage;
using Foreman.Kit.Appearance;
using Foreman.App.Platform;
using Foreman.App.Services;
using System;

namespace Foreman.App.Views {
    public partial class AboutWindow : Window, IThemeAware {
        public string VersionLabel { get; }

        private readonly WindowMinSizeScale minSizeScale;

        public AboutWindow() : this(Foreman.AppVersion.VersionedDisplay) {
        }

        public AboutWindow(string versionLabel) {
            VersionLabel = versionLabel;
            DataContext = this;
            InitializeComponent();
            ChromeClasses.Apply(this);
            WindowFrame.Install(this, "About Foreman 2", closeOnly: true);
            appIconImage = this.FindControl<Image>("AppIconImage")!;
            appNameTextBlock = this.FindControl<TextBlock>("AppNameTextBlock")!;
            versionTextBlock = this.FindControl<TextBlock>("VersionTextBlock")!;
            taglineTextBlock = this.FindControl<TextBlock>("TaglineTextBlock")!;
            if (Chrome.Current == UiChrome.Gnome)
                AddLinkRow();
            minSizeScale = new WindowMinSizeScale(this);

            AppearanceHub.Current?.Subscribe(this);
            Closed += (_, _) => AppearanceHub.Current?.Unsubscribe(this);
        }

        private void InitializeComponent() => AvaloniaXamlLoader.Load(this);

        protected override void OnKeyDown(KeyEventArgs e) {
            if (e.Key == Key.Escape || (e.Key == Key.W && e.KeyModifiers.HasFlag(PlatformModifiers.Primary))) {
                e.Handled = true;
                Close();
                return;
            }
            base.OnKeyDown(e);
        }

        public void RefreshTheme() => minSizeScale.Apply();

        internal ILauncher? LauncherOverride { get; set; }

        private void AddLinkRow() {
            Application.Current!.TryGetResource("Kit.Button", null, out object? theme);
            Button Link(string name, string label, Func<string> url) {
                var button = new Button { Name = name, Theme = theme as Avalonia.Styling.ControlTheme, Content = AccessKeys.Label(label) };
                button.Classes.Add("plain");
                AutomationProperties.SetName(button, label.Replace("_", ""));
                button.Click += (_, _) => Async.Fire(ExternalLinks.OpenAsync(this, LauncherOverride, url()), nameof(ExternalLinks.OpenAsync));
                return button;
            }
            websiteButton = Link("WebsiteButton", "_Website", () => ExternalLinks.RepositoryUrl);
            reportIssueButton = Link("ReportIssueButton", "_Report an Issue", MainWindow.ReportIssueUrl);
            var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 2, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 10, 0, 0) };
            var dot = new TextBlock { Theme = Application.Current.TryGetResource("Kit.Text", null, out object? text) ? text as Avalonia.Styling.ControlTheme : null, Text = "·", VerticalAlignment = VerticalAlignment.Center };
            dot.Classes.Add("callout");
            dot.Classes.Add("tertiary");
            AutomationProperties.SetAccessibilityView(dot, AccessibilityView.Raw);
            row.Children.Add(websiteButton);
            row.Children.Add(dot);
            row.Children.Add(reportIssueButton);
            ((StackPanel)taglineTextBlock.Parent!).Children.Add(row);
        }

        private Button? websiteButton;
        private Button? reportIssueButton;

        internal Button? WebsiteButton => websiteButton;
        internal Button? ReportIssueButton => reportIssueButton;

        private readonly Image appIconImage;
        private readonly TextBlock appNameTextBlock;
        private readonly TextBlock versionTextBlock;
        private readonly TextBlock taglineTextBlock;

        internal Image IconImageControl => appIconImage;
        internal TextBlock AppNameTextBlockControl => appNameTextBlock;
        internal TextBlock VersionTextBlockControl => versionTextBlock;
        internal TextBlock TaglineTextBlockControl => taglineTextBlock;
    }
}
