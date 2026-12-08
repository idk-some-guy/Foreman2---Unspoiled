using Avalonia;
using Avalonia.Markup.Xaml.Styling;
using Foreman.App.Services;
using Foreman.Kit.Platform;
using Foreman.Kit.Platform.Linux;
using System;

namespace Foreman.App.Tests.support {
    internal sealed class ChromeScope : IDisposable {
        private readonly IDisposable chrome;
        private readonly IDisposable layout;
        private readonly ResourceInclude? tokens;

        private ChromeScope(UiChrome which, bool hostIsMac, ButtonLayout? buttons) {
            chrome = Chrome.UseOverride(which, hostIsMac);
            layout = ButtonLayout.UseCurrent(buttons ?? ButtonLayout.Fallback);
            tokens = ((App)Application.Current!).MergeChromeTokens(which);
            WindowScaler.SetScale(1.0);
        }

        public static ChromeScope Open(UiChrome which, bool hostIsMac = false, ButtonLayout? buttons = null) => new(which, hostIsMac, buttons);

        public void Dispose() {
            if (tokens is not null)
                Application.Current!.Resources.MergedDictionaries.Remove(tokens);
            WindowScaler.SetScale(1.0);
            layout.Dispose();
            chrome.Dispose();
        }
    }
}
