using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Markup.Xaml.Styling;
using Avalonia.Styling;
using System;
using System.Collections.Generic;
using System.Linq;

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
            bool linux = false;
            foreach (string name in For(Chrome.Current, Chrome.HostIsMac)) {
                linux |= name == PlatformLinux;
                if (!window.Classes.Contains(name))
                    window.Classes.Add(name);
            }
            if (linux && !window.Styles.OfType<AccessKeyStyle>().Any()) {
                window.Styles.Add(new AccessKeyStyle());
                window.Styles.Add(new CheckBoxAccessKeyStyle());
            }
            if (linux && !window.Styles.OfType<StyleInclude>().Any(s => s.Source == LinuxStyles))
                window.Styles.Add(new StyleInclude(new Uri("avares://Foreman.Kit/")) { Source = LinuxStyles });
        }

        private sealed class AccessKeyStyle : Style {
            public AccessKeyStyle() : base(x => x.OfType<Button>().Template().OfType<ContentPresenter>().Name(ButtonLabelName)) =>
                Setters.Add(new Setter(ContentPresenter.RecognizesAccessKeyProperty, true));
        }

        private sealed class CheckBoxAccessKeyStyle : Style {
            public CheckBoxAccessKeyStyle() : base(x => x.OfType<CheckBox>().Template().OfType<ContentPresenter>()) =>
                Setters.Add(new Setter(ContentPresenter.RecognizesAccessKeyProperty, true));
        }

        private static readonly Uri LinuxStyles = new("avares://Foreman.Kit/Themes/Linux.axaml");

        public const string ButtonLabelName = "PART_Label";
    }
}
