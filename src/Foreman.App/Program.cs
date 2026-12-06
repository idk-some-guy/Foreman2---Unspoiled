using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Avalonia;
using Foreman.App.Platform.Linux;
using Avalonia.Threading;
using Foreman.App.Services;
using Foreman.DataCaching;
using Foreman.Kit.Platform;

namespace Foreman.App {
    public static class Program {
        internal static HandOffBuffer HandOffs { get; } = new(paths => Dispatcher.UIThread.Post(() => Async.Fire(ShellHost.HandOffAsync(paths), nameof(ShellHost.HandOffAsync))));

        [STAThread]
        public static void Main(string[] args) {
            if (Prepare(args, Environment.GetEnvironmentVariable, OperatingSystem.IsMacOS(), ApplyRealLinuxPaths, ErrorLogging.ClearLog, ErrorLogging.LogLine, HandOffs.Receive, out ProgramArgs parsed, out SingleInstance? instance))
                return;
            using (instance) {
                App.GalleryMode = parsed.Gallery;
                BuildAvaloniaApp().StartWithClassicDesktopLifetime([.. parsed.Files]);
            }
        }

        internal static bool Prepare(string[] args, Func<string, string?> env, bool isMacOs, Action applyLinuxPaths, Action clearLog, Action<string> logLine, Action<IReadOnlyList<string>> onPaths, out ProgramArgs parsed, out SingleInstance? instance) {
            parsed = ProgramArgs.Parse(args);
            var ignored = new List<string>();
            Chrome.SetCurrent(Chrome.Resolve(args, env, isMacOs, ignored.Add));
            if (!Chrome.HostIsMac)
                applyLinuxPaths();
            if (TryHandOff(parsed, env, onPaths, out instance))
                return true;
            clearLog();
            foreach (string line in ignored)
                logLine(line);
            return false;
        }

        private static void ApplyRealLinuxPaths() => ApplyLinuxPaths(Environment.GetEnvironmentVariable, Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), TryReadFile);

        internal static void ApplyLinuxPaths(Func<string, string?> env, string home, Func<string, string?> readFile) {
            AppPaths.SetDocumentsRoot(XdgPaths.DocumentsRoot(env, home, readFile));
            ErrorLogging.SetDefaultLogDirectory(XdgPaths.StateDirectory(env, home));
        }

        private static string? TryReadFile(string path) {
            try {
                return File.Exists(path) ? File.ReadAllText(path) : null;
            } catch (IOException) {
                return null;
            } catch (UnauthorizedAccessException) {
                return null;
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
