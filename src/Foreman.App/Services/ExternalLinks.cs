using Avalonia.Controls;
using Avalonia.Input.Platform;
using Avalonia.Platform.Storage;
using Foreman.App.Views.Sheets;
using Foreman.Kit.Composites;
using System;
using System.Threading.Tasks;

namespace Foreman.App.Services {
    internal static class ExternalLinks {
        internal const string RepositoryUrl = "https://github.com/idk-some-guy/Foreman2---Unspoiled";
        internal const string HelpUrl = RepositoryUrl + "#readme";
        internal const string KeyboardShortcutsUrl = RepositoryUrl + "/blob/main/docs/keyboard-shortcuts.md";

        internal static async Task OpenAsync(Window owner, ILauncher? launcher, string url) {
            if (await (launcher ?? owner.Launcher).LaunchUriAsync(new Uri(url)).ConfigureAwait(true))
                return;
            var alert = new AlertSheet("Couldn’t open your web browser.", url, AlertButtons.YesNo, verb: "_Copy Link", secondaryLabel: "OK", kind: AlertKind.Error);
            if (await SheetHost.For(owner).ShowAsync(alert).ConfigureAwait(true) == ConfirmChoice.Yes && owner.Clipboard is { } clipboard)
                await clipboard.SetTextAsync(url).ConfigureAwait(true);
        }
    }
}
