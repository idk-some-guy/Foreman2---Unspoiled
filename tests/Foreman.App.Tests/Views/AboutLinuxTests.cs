using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Foreman.App.Platform.Linux;
using Foreman.App.Tests.support;
using Foreman.App.Views;
using Foreman.Kit.Platform;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Xunit;

namespace Foreman.App.Tests.Views {
    public sealed class AboutLinuxTests {
        private sealed class RecordingLauncher : ILauncher {
            public List<Uri> Launched { get; } = [];
            public Task<bool> LaunchUriAsync(Uri uri) { Launched.Add(uri); return Task.FromResult(true); }
            public Task<bool> LaunchFileAsync(IStorageItem storageItem) => Task.FromResult(false);
        }

        private static AboutWindow Shown() {
            var window = new AboutWindow("v 2.2.0");
            window.Show();
            Dispatcher.UIThread.RunJobs();
            return window;
        }

        private static Rect BoundsIn(Visual root, Control control) =>
            new(control.TranslatePoint(new Point(0, 0), root)!.Value, control.Bounds.Size);

        private static void Click(Button button) {
            button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Dispatcher.UIThread.RunJobs();
        }

        [AvaloniaFact]
        public void GnomeShowsAWebsiteAndReportAnIssueRowTenBelowTheTagline() {
            using var scope = ChromeScope.Open(UiChrome.Gnome);
            AboutWindow window = Shown();

            Assert.NotNull(window.WebsiteButton);
            Assert.NotNull(window.ReportIssueButton);
            Assert.Equal(["_Website", "_Report an Issue"], new[] { window.WebsiteButton!, window.ReportIssueButton! }.Select(b => b.Content));
            Rect tagline = BoundsIn(window, window.TaglineTextBlockControl);
            Rect website = BoundsIn(window, window.WebsiteButton!);
            Rect issue = BoundsIn(window, window.ReportIssueButton!);
            Assert.Equal(tagline.Bottom + 10, website.Top, 0.5);
            Assert.Equal(website.Top, issue.Top, 0.5);
            Assert.True(website.Right < issue.Left);
            var row = Assert.IsType<StackPanel>(window.WebsiteButton!.Parent);
            Assert.Equal(HorizontalAlignment.Center, row.HorizontalAlignment);
            Assert.Equal(["_Website", "·", "_Report an Issue"], row.Children.Select(c => c is Button b ? (string)b.Content! : ((TextBlock)c).Text));
        }

        [AvaloniaFact]
        public void KdeAndTheMacKeepTheContentIdentical() {
            foreach ((UiChrome chrome, bool host) in new[] { (UiChrome.Kde, false), (UiChrome.Mac, true) }) {
                using var scope = ChromeScope.Open(chrome, host);
                AboutWindow window = Shown();

                Assert.Null(window.WebsiteButton);
                Assert.Null(window.ReportIssueButton);
                Assert.Equal(BoundsIn(window, window.TaglineTextBlockControl).Bottom + 24, window.ClientSize.Height, 0.5);
                window.Close();
            }
        }

        [AvaloniaFact]
        public void TheLinkButtonsOpenTheRepositoryAndTheLinuxIssueForm() {
            using var scope = ChromeScope.Open(UiChrome.Gnome);
            using var sources = LinuxIssueInfo.UseSources(_ => null, () => null);
            AboutWindow window = Shown();
            var launcher = new RecordingLauncher();
            window.LauncherOverride = launcher;

            Click(window.WebsiteButton!);
            Click(window.ReportIssueButton!);

            Assert.Equal("https://github.com/idk-some-guy/Foreman2---Unspoiled", launcher.Launched[0].AbsoluteUri);
            Assert.Equal("/idk-some-guy/Foreman2---Unspoiled/issues/new", launcher.Launched[1].AbsolutePath);
            string body = Uri.UnescapeDataString(launcher.Launched[1].Query["?body=".Length..]);
            Assert.Contains(" · Linux unknown · unknown · unknown · ", body);
            Assert.EndsWith(" · chrome gnome\n\n", body);
        }
    }
}
