using System;
using System.Linq;
using System.Threading;

namespace Foreman.Kit.Platform {
    public static class Chrome {
        private sealed record Override(UiChrome Chrome, bool HostIsMac);

        private static readonly AsyncLocal<Override?> current = new();
        private static UiChrome? process;

        public static UiChrome Current => current.Value?.Chrome
            ?? process
            ?? (process = Resolve([], Environment.GetEnvironmentVariable, OperatingSystem.IsMacOS())).Value;

        public static bool HostIsMac => current.Value?.HostIsMac ?? OperatingSystem.IsMacOS();

        public static bool IsPreview => HostIsMac && Current != UiChrome.Mac;

        public static void SetCurrent(UiChrome chrome) => process = chrome;

        public static IDisposable UseOverride(UiChrome chrome, bool hostIsMac) {
            Override? previous = current.Value;
            current.Value = new Override(chrome, hostIsMac);
            return new Restorer(previous);
        }

        public static UiChrome Resolve(string[] args, Func<string, string?> env, bool isMacOs, Action<string>? log = null) {
            if (SwitchValue(args) is { } switchValue && Parse(switchValue, log) is { } fromSwitch)
                return fromSwitch;
            if (env("FOREMAN_CHROME") is { Length: > 0 } variable && Parse(variable, log) is { } fromVariable)
                return fromVariable;
            if (isMacOs)
                return UiChrome.Mac;
            string[] desktops = (env("XDG_CURRENT_DESKTOP") ?? "").Split(':');
            return desktops.Any(d => d.Equals("GNOME", StringComparison.OrdinalIgnoreCase) || d.Equals("Budgie", StringComparison.OrdinalIgnoreCase)
                || d.Equals("Pantheon", StringComparison.OrdinalIgnoreCase) || d.Equals("Unity", StringComparison.OrdinalIgnoreCase))
                ? UiChrome.Gnome
                : UiChrome.Kde;
        }

        public static bool IsOverrideName(string value) =>
            value.Equals("kde", StringComparison.OrdinalIgnoreCase) || value.Equals("gnome", StringComparison.OrdinalIgnoreCase) || value.Equals("mac", StringComparison.OrdinalIgnoreCase);

        private static string? SwitchValue(string[] args) {
            for (int i = 0; i < args.Length; i++) {
                if (args[i] == "--chrome")
                    return i + 1 < args.Length ? args[i + 1] : "";
                if (args[i].StartsWith("--chrome=", StringComparison.Ordinal))
                    return args[i]["--chrome=".Length..];
            }
            return null;
        }

        private static UiChrome? Parse(string value, Action<string>? log) {
            if (value.Equals("kde", StringComparison.OrdinalIgnoreCase))
                return UiChrome.Kde;
            if (value.Equals("gnome", StringComparison.OrdinalIgnoreCase))
                return UiChrome.Gnome;
            log?.Invoke($"Ignoring chrome override '{value}'.");
            return null;
        }

        private sealed class Restorer(Override? previous) : IDisposable {
            public void Dispose() => current.Value = previous;
        }
    }
}
