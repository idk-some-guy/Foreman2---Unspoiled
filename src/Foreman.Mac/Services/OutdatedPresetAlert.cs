using Avalonia.Controls;
using Foreman.DataCaching;
using Foreman.Mac.Views.Sheets;
using System;
using System.Globalization;
using System.Threading.Tasks;

namespace Foreman.Mac.Services {
    internal static class OutdatedPresetAlert {
        internal const string UpdateSentence = "To get the latest fixes, update it from Factorio.";
        internal const string BuiltInSentence = "Built-in presets update with Foreman.";

        internal static Func<Window, string, string, Task<bool>>? OfferOverride { get; set; }

        public static Task? Present(Window? owner, Preset preset, DataCache cache, Func<Window, string, string, Task> show, Func<Window, Preset, Task>? update = null) {
            if (PresetExportFormat.ShowOutdatedWarningIfNeeded(cache) is null || owner is null)
                return null;
            string headline = string.Format(CultureInfo.InvariantCulture, "“{0}” was made by an older version of Foreman.", Dialogs.MiddleTruncate(preset.Name));
            Task alert = PresetResolver.BundledPresetNameMatching(preset.Name) is not null
                ? show(owner, headline, BuiltInSentence)
                : OfferAsync(owner, preset, headline, update ?? ((window, updated) => UpdateInShell(window, updated)));
            Async.Fire(alert, nameof(OutdatedPresetAlert));
            return alert;
        }

        private static async Task OfferAsync(Window owner, Preset preset, string headline, Func<Window, Preset, Task> update) {
            bool accepted = await (OfferOverride?.Invoke(owner, headline, UpdateSentence)
                ?? Dialogs.ShowConfirmAsync(owner, headline, UpdateSentence, "Update…", secondaryLabel: "Not Now")).ConfigureAwait(true);
            if (accepted)
                await update(owner, preset).ConfigureAwait(true);
        }

        private static Task<bool> UpdateInShell(Window owner, Preset preset) =>
            ShellHost.Context is { } context ? WelcomeLauncher.UpdatePresetAsync(context, owner, preset) : PresetUpdateFlow.RunAsync(owner, preset);
    }
}
