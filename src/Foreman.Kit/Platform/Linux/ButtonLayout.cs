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

        public static readonly ButtonLayout Fallback = Parse(":close");

        public static ButtonLayout Current {
            get {
                if (overridden is { } forced)
                    return forced;
                if (Chrome.HostIsMac)
                    return Resolve(null, Environment.GetEnvironmentVariable);
                lock (gate)
                    return startup ??= ReadStartupLayout();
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
            return new ButtonLayout(Kinds(leading), Kinds(trailing));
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

        private static ButtonLayout ReadStartupLayout() {
            try {
                return Task.Run(async () => {
                    DBusPortalSettings? portal = await DBusPortalSettings.TryConnectAsync().ConfigureAwait(false);
                    try {
                        return await ReadAsync(portal, Environment.GetEnvironmentVariable).ConfigureAwait(false);
                    } finally {
                        if (portal is not null)
                            await portal.DisposeAsync().ConfigureAwait(false);
                    }
                }).WaitAsync(PortalTimeout).GetAwaiter().GetResult();
            } catch (Exception) {
                return Resolve(null, Environment.GetEnvironmentVariable);
            }
        }

        private static List<WindowButtonKind> Kinds(string names) {
            List<WindowButtonKind> kinds = [];
            foreach (string name in names.Split(',', StringSplitOptions.TrimEntries)) {
                WindowButtonKind? kind = name switch {
                    "close" => WindowButtonKind.Close,
                    "minimize" => WindowButtonKind.Minimize,
                    "maximize" => WindowButtonKind.Maximize,
                    _ => null,
                };
                if (kind is { } known && !kinds.Contains(known))
                    kinds.Add(known);
            }
            return kinds;
        }

        private sealed class Restorer(ButtonLayout? previous) : IDisposable {
            public void Dispose() => overridden = previous;
        }
    }
}
