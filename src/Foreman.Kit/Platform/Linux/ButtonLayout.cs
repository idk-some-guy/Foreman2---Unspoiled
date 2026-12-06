using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace Foreman.Kit.Platform.Linux {
    public enum WindowButtonKind { Close, Minimize, Maximize }

    public sealed record ButtonLayout(IReadOnlyList<WindowButtonKind> Leading, IReadOnlyList<WindowButtonKind> Trailing) {
        public const string PortalNamespace = "org.gnome.desktop.wm.preferences";
        public const string PortalKey = "button-layout";
        public const string EnvironmentVariable = "FOREMAN_BUTTON_LAYOUT";

        private static readonly TimeSpan PortalTimeout = TimeSpan.FromSeconds(2);
        private static readonly Lock gate = new();
        private static ButtonLayout? startup;
        private static ButtonLayout? overridden;
        private static bool startupRequested;
        private static Func<Task<ButtonLayout>> startupReader = ReadStartupLayoutAsync;

        public static readonly ButtonLayout Fallback = Parse(":close");

        public static ButtonLayout Current {
            get {
                if (overridden is { } forced)
                    return forced;
                if (Chrome.HostIsMac)
                    return Resolve(null, Environment.GetEnvironmentVariable);
                lock (gate) {
                    if (startup is not null)
                        return startup;
                    if (!startupRequested) {
                        startupRequested = true;
                        _ = LoadStartupAsync(startupReader);
                    }
                }
                return Resolve(null, Environment.GetEnvironmentVariable);
            }
        }

        public static event Action? CurrentChanged;

        public static IDisposable UseStartupReader(Func<Task<ButtonLayout>> reader) {
            lock (gate) {
                var restorer = new StartupRestorer(startupReader, startup, startupRequested, overridden);
                startupReader = reader;
                overridden = null;
                startup = null;
                startupRequested = false;
                return restorer;
            }
        }

        public static IDisposable UseCurrent(ButtonLayout layout) {
            ButtonLayout? previous = overridden;
            overridden = layout;
            return new Restorer(previous);
        }

        public static ButtonLayout Parse(string? value) {
            if (string.IsNullOrWhiteSpace(value))
                return Fallback;
            int colon = value.IndexOf(':');
            string leading = colon < 0 ? "" : value[..colon];
            string trailing = colon < 0 ? value : value[(colon + 1)..];
            List<WindowButtonKind> leadingKinds = Kinds(leading);
            return new ButtonLayout(leadingKinds, Kinds(trailing, leadingKinds));
        }

        public static ButtonLayout Resolve(string? portalValue, Func<string, string?> env) {
            if (!string.IsNullOrWhiteSpace(portalValue))
                return Parse(portalValue);
            return env(EnvironmentVariable) is { Length: > 0 } variable ? Parse(variable) : Fallback;
        }

        public static async Task<ButtonLayout> ReadAsync(IPortalSettings? portal, Func<string, string?> env) {
            string? value = null;
            if (portal is not null) {
                try {
                    value = await portal.ReadOneAsync(PortalNamespace, PortalKey).ConfigureAwait(false) as string;
                } catch (Exception) {
                    value = null;
                }
            }
            return Resolve(value, env);
        }

        public bool Equals(ButtonLayout? other) =>
            other is not null && Leading.SequenceEqual(other.Leading) && Trailing.SequenceEqual(other.Trailing);

        public override int GetHashCode() {
            var hash = new HashCode();
            foreach (WindowButtonKind kind in Leading)
                hash.Add(kind);
            hash.Add(-1);
            foreach (WindowButtonKind kind in Trailing)
                hash.Add(kind);
            return hash.ToHashCode();
        }

        private static async Task<ButtonLayout> ReadStartupLayoutAsync() {
            DBusPortalSettings? portal = await DBusPortalSettings.TryConnectAsync().ConfigureAwait(false);
            try {
                return await ReadAsync(portal, Environment.GetEnvironmentVariable).ConfigureAwait(false);
            } finally {
                if (portal is not null)
                    await portal.DisposeAsync().ConfigureAwait(false);
            }
        }

        private static async Task LoadStartupAsync(Func<Task<ButtonLayout>> reader) {
            ButtonLayout layout;
            try {
                layout = await Task.Run(reader).WaitAsync(PortalTimeout).ConfigureAwait(false);
            } catch (Exception) {
                layout = Resolve(null, Environment.GetEnvironmentVariable);
            }
            lock (gate) {
                if (!ReferenceEquals(reader, startupReader))
                    return;
                startup = layout;
            }
            CurrentChanged?.Invoke();
        }

        private static List<WindowButtonKind> Kinds(string names, List<WindowButtonKind>? taken = null) {
            List<WindowButtonKind> kinds = [];
            foreach (string name in names.Split(',', StringSplitOptions.TrimEntries)) {
                WindowButtonKind? kind = name switch {
                    "close" => WindowButtonKind.Close,
                    "minimize" => WindowButtonKind.Minimize,
                    "maximize" => WindowButtonKind.Maximize,
                    _ => null,
                };
                if (kind is { } known && !kinds.Contains(known) && !(taken?.Contains(known) ?? false))
                    kinds.Add(known);
            }
            return kinds;
        }

        private sealed class StartupRestorer(Func<Task<ButtonLayout>> reader, ButtonLayout? layout, bool requested, ButtonLayout? forced) : IDisposable {
            public void Dispose() {
                lock (gate) {
                    startupReader = reader;
                    startup = layout;
                    startupRequested = requested;
                    overridden = forced;
                }
            }
        }

        private sealed class Restorer(ButtonLayout? previous) : IDisposable {
            public void Dispose() => overridden = previous;
        }
    }
}
