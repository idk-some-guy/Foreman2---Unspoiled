using Avalonia.Controls;
using System.Collections.Generic;

namespace Foreman.Kit.Platform {
    public static class ChromeClasses {
        public const string PlatformLinux = "platform-linux";
        public const string ChromeKde = "chrome-kde";
        public const string ChromeGnome = "chrome-gnome";
        public const string HostMac = "host-mac";

        public static IReadOnlyList<string> For(UiChrome chrome, bool hostIsMac) {
            if (chrome == UiChrome.Mac)
                return [];
            List<string> classes = [PlatformLinux, chrome == UiChrome.Gnome ? ChromeGnome : ChromeKde];
            if (hostIsMac)
                classes.Add(HostMac);
            return classes;
        }

        public static void Apply(Window window) {
            foreach (string name in For(Chrome.Current, Chrome.HostIsMac))
                if (!window.Classes.Contains(name))
                    window.Classes.Add(name);
        }
    }
}
