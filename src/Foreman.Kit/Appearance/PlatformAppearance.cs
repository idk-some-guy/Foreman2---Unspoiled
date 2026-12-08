using Avalonia;
using Avalonia.Logging;
using Avalonia.Media;
using Avalonia.Platform;
using Avalonia.Threading;
using Foreman.Kit.Platform;
using Foreman.Kit.Platform.Linux;
using Foreman.Kit.Platform.Mac;
using System;
using System.Threading.Tasks;

namespace Foreman.Kit.Appearance {
    public sealed class PlatformAppearance : IPlatformAppearance, IDisposable {
        private static readonly TimeSpan PollInterval = TimeSpan.FromSeconds(2);

        private readonly IPlatformSettings settings;
        private readonly DispatcherTimer? accessibilityPoll;
        private IPortalSettings? portal;
        private LinuxAccessibilityFlags? linuxFlags;
        private bool increaseContrast;
        private bool disposed;

        public PlatformAppearance(IPlatformSettings settings)
            : this(settings, async () => await DBusPortalSettings.TryConnectAsync().ConfigureAwait(false)) {
        }

        internal PlatformAppearance(IPlatformSettings settings, Func<Task<IPortalSettings?>> portalSource) {
            this.settings = settings;
            settings.ColorValuesChanged += OnColorValuesChanged;

            if (Chrome.HostIsMac) {
                ReduceMotion = MacAccessibilityFlags.ReduceMotion;
                ReduceTransparency = MacAccessibilityFlags.ReduceTransparency;

                accessibilityPoll = new DispatcherTimer { Interval = PollInterval };
                accessibilityPoll.Tick += OnAccessibilityPollTick;
                accessibilityPoll.Start();
                Ready = Task.CompletedTask;
            } else {
                Ready = StartLinuxFlagsAsync(portalSource);
            }
        }

        internal Task Ready { get; }

        public static PlatformAppearance? TryCreate(Application app) =>
            app.PlatformSettings is IPlatformSettings settings ? new PlatformAppearance(settings) : null;

        public Color? AccentColor => settings.GetColorValues().AccentColor1;
        public ColorContrastPreference ContrastPreference => accessibilityPoll is null
            ? increaseContrast ? ColorContrastPreference.High : ColorContrastPreference.NoPreference
            : settings.GetColorValues().ContrastPreference;
        public PlatformThemeVariant ThemeVariant => settings.GetColorValues().ThemeVariant;
        public bool ReduceTransparency { get; private set; }
        public bool ReduceMotion { get; private set; }

        public event EventHandler? Changed;

        private void OnColorValuesChanged(object? sender, PlatformColorValues e) => Changed?.Invoke(this, EventArgs.Empty);

        private async Task StartLinuxFlagsAsync(Func<Task<IPortalSettings?>> portalSource) {
            IPortalSettings? connected = null;
            try {
                connected = await portalSource().ConfigureAwait(false);
                LinuxAccessibilityFlags flags = await LinuxAccessibilityFlags.StartAsync(connected).ConfigureAwait(false);
                Dispatcher.UIThread.Post(() => AttachLinuxFlags(connected, flags));
            } catch (Exception ex) {
                Logger.TryGet(LogEventLevel.Error, LogArea.Platform)?.Log(this, "Linux accessibility portal failed: {Exception}", ex);
                DisposePortal(connected);
            }
        }

        private void AttachLinuxFlags(IPortalSettings? connected, LinuxAccessibilityFlags flags) {
            if (disposed) {
                flags.Dispose();
                DisposePortal(connected);
                return;
            }

            portal = connected;
            linuxFlags = flags;
            flags.Changed += OnLinuxFlagsChanged;
            ApplyLinuxFlags(flags);
        }

        private void OnLinuxFlagsChanged(object? sender, EventArgs e) {
            if (sender is LinuxAccessibilityFlags flags)
                Dispatcher.UIThread.Post(() => ApplyLinuxFlags(flags));
        }

        private void ApplyLinuxFlags(LinuxAccessibilityFlags flags) {
            if (disposed || flags.ReduceMotion == ReduceMotion && flags.IncreaseContrast == increaseContrast)
                return;

            ReduceMotion = flags.ReduceMotion;
            increaseContrast = flags.IncreaseContrast;
            Changed?.Invoke(this, EventArgs.Empty);
        }

        private void OnAccessibilityPollTick(object? sender, EventArgs e) {
            bool motion = MacAccessibilityFlags.ReduceMotion;
            bool transparency = MacAccessibilityFlags.ReduceTransparency;
            if (motion == ReduceMotion && transparency == ReduceTransparency)
                return;

            ReduceMotion = motion;
            ReduceTransparency = transparency;
            Changed?.Invoke(this, EventArgs.Empty);
        }

        public void Dispose() {
            disposed = true;
            if (accessibilityPoll is not null) {
                accessibilityPoll.Stop();
                accessibilityPoll.Tick -= OnAccessibilityPollTick;
            }
            if (linuxFlags is not null) {
                linuxFlags.Changed -= OnLinuxFlagsChanged;
                linuxFlags.Dispose();
            }
            DisposePortal(portal);
            settings.ColorValuesChanged -= OnColorValuesChanged;
        }

        private static void DisposePortal(IPortalSettings? target) {
            if (target is IAsyncDisposable disposable)
                disposable.DisposeAsync().AsTask().ContinueWith(static _ => { }, TaskScheduler.Default);
        }
    }
}
