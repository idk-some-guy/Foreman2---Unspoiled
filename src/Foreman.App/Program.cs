using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Foreman.App.Platform.Linux;
using Avalonia;
using Avalonia.Threading;
using Foreman.App.Services;
using Foreman.DataCaching;
using Foreman.Kit.Platform;

namespace Foreman.App {
    public static class Program {
        [STAThread]
        public static void Main(string[] args) {
            ProgramArgs parsed = ProgramArgs.Parse(args);
            var ignored = new List<string>();
            Chrome.SetCurrent(Chrome.Resolve(args, Environment.GetEnvironmentVariable, OperatingSystem.IsMacOS(), ignored.Add));
            ErrorLogging.ClearLog();
            foreach (string line in ignored)
                ErrorLogging.LogLine(line);
            if (TryHandOff(parsed, Environment.GetEnvironmentVariable, paths => Dispatcher.UIThread.Post(() => Async.Fire(ShellHost.HandOffAsync(paths), nameof(ShellHost.HandOffAsync))), out SingleInstance? instance))
                return;
            using (instance) {
                App.GalleryMode = parsed.Gallery;
                BuildAvaloniaApp().StartWithClassicDesktopLifetime([.. parsed.Files]);
            }
        }

        internal static bool TryHandOff(ProgramArgs parsed, Func<string, string?> env, Action<IReadOnlyList<string>> onPaths, out SingleInstance? instance) {
            instance = null;
            if (Chrome.HostIsMac || parsed.Gallery || SingleInstance.SocketPath(env) is not { } socketPath)
                return false;
            if (SingleInstance.TrySend(socketPath, [.. parsed.Files.Select(Path.GetFullPath)]))
                return true;
            instance = SingleInstance.Listen(socketPath, onPaths);
            return false;
        }

        public static AppBuilder BuildAvaloniaApp() {
            AppBuilder builder = AppBuilder.Configure<App>()
                .UsePlatformDetect()
                .With(new MacOSPlatformOptions { DisableDefaultApplicationMenuItems = true });
            if (OperatingSystem.IsLinux())
                builder = builder.With(LinuxOptions(Chrome.Current));
            return builder
                .WithInterFont()
                .LogToTrace();
        }

#pragma warning disable AVALONIA_X11_CSD, AVALONIA_X11_FORCE_CSD
        public static X11PlatformOptions LinuxOptions(UiChrome chrome) => new() {
            EnableDrawnDecorations = chrome.UsesHeaderBar(),
            ForceDrawnDecorations = false,
            WmClass = "io.idksome.foreman2.unspoilt",
            EnableSessionManagement = true,
            UseDBusMenu = true,
            UseDBusFilePicker = true,
        };
#pragma warning restore AVALONIA_X11_CSD, AVALONIA_X11_FORCE_CSD
    }
}
