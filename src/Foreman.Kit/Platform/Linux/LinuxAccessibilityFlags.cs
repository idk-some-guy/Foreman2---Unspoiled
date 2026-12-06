using System;
using System.Threading.Tasks;
using Tmds.DBus.Protocol;

namespace Foreman.Kit.Platform.Linux {
    public sealed class LinuxAccessibilityFlags : IDisposable {
        private const string Namespace = "org.freedesktop.appearance";
        private const string ContrastKey = "contrast";
        private const string ReducedMotionKey = "reduced-motion";

        private readonly IPortalSettings? portal;

        private LinuxAccessibilityFlags(IPortalSettings? portal) => this.portal = portal;

        public bool IncreaseContrast { get; private set; }
        public bool ReduceMotion { get; private set; }

        public event EventHandler? Changed;

        public static bool ParseFlag(object? value) => value switch {
            uint number => number == 1,
            int number => number == 1,
            byte number => number == 1,
            bool flag => flag,
            VariantValue { Type: VariantValueType.Variant } wrapped => ParseFlag(wrapped.GetVariantValue()),
            VariantValue { Type: VariantValueType.UInt32 } number => number.GetUInt32() == 1,
            VariantValue { Type: VariantValueType.Int32 } number => number.GetInt32() == 1,
            VariantValue { Type: VariantValueType.Bool } flag => flag.GetBool(),
            _ => false,
        };

        public static async Task<LinuxAccessibilityFlags> StartAsync(IPortalSettings? portal) {
            var flags = new LinuxAccessibilityFlags(portal);
            if (portal is null)
                return flags;

            portal.SettingChanged += flags.OnSettingChanged;
            flags.IncreaseContrast = await ReadAsync(portal, ContrastKey).ConfigureAwait(false);
            flags.ReduceMotion = await ReadAsync(portal, ReducedMotionKey).ConfigureAwait(false);
            return flags;
        }

        public void Dispose() {
            if (portal is not null)
                portal.SettingChanged -= OnSettingChanged;
        }

        private static async Task<bool> ReadAsync(IPortalSettings portal, string key) {
            try {
                return ParseFlag(await portal.ReadOneAsync(Namespace, key).ConfigureAwait(false));
            } catch (Exception) {
                return false;
            }
        }

        private void OnSettingChanged(string settingsNamespace, string key, object? value) {
            if (settingsNamespace != Namespace)
                return;

            bool flag = ParseFlag(value);
            if (key == ContrastKey && flag != IncreaseContrast)
                IncreaseContrast = flag;
            else if (key == ReducedMotionKey && flag != ReduceMotion)
                ReduceMotion = flag;
            else
                return;

            Changed?.Invoke(this, EventArgs.Empty);
        }
    }
}
