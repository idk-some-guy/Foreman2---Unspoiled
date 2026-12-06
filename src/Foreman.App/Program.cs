using System;
using System.Collections.Generic;
using Avalonia;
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
            App.GalleryMode = parsed.Gallery;
            BuildAvaloniaApp().StartWithClassicDesktopLifetime([.. parsed.Files]);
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
