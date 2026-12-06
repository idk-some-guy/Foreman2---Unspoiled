using Avalonia;
using Avalonia.Markup.Xaml.Styling;
using Foreman.App.Services;
using Foreman.Kit.Platform;
using Foreman.Kit.Platform.Linux;
using System;

namespace Foreman.App.Tests.support {
    internal sealed class LinuxFrameRig : IDisposable {
        private readonly IDisposable chrome;
        private readonly IDisposable layout;
        private readonly ResourceInclude? tokens;
        private readonly ShellFixture shell;

        private LinuxFrameRig(UiChrome which, bool hostIsMac, ButtonLayout? buttons, Action<AppSettings>? configure) {
            chrome = Chrome.UseOverride(which, hostIsMac);
            layout = ButtonLayout.UseCurrent(buttons ?? ButtonLayout.Fallback);
            tokens = ((App)Application.Current!).MergeChromeTokens(which);
            WindowScaler.SetScale(1.0);
            shell = ShellFixture.Open();
            if (configure is not null) {
                var settings = new AppSettings();
                configure(settings);
                shell.Window.Settings = settings;
            }
        }

        public static LinuxFrameRig Open(UiChrome which, bool hostIsMac = false, ButtonLayout? buttons = null, Action<AppSettings>? configure = null) =>
            new(which, hostIsMac, buttons, configure);

        public MainWindow Window => shell.Window;
        public ShellFixture Shell => shell;

        public void Dispose() {
            shell.Dispose();
            if (tokens is not null)
                Application.Current!.Resources.MergedDictionaries.Remove(tokens);
            WindowScaler.SetScale(1.0);
            layout.Dispose();
            chrome.Dispose();
        }
    }
}
