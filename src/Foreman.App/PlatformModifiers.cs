using Avalonia.Input;
using Foreman.Kit.Platform;
using System;

namespace Foreman.App {
    //Platform-conditional keyboard modifier (docs/upstream-divergences.md, phase 8 Task 2): this port's own
    //Cmd mapping is macOS-only - Linux keeps Ctrl, exactly like upstream and every other Linux app. Every
    //hardcoded KeyModifiers.Meta site (shortcuts, drag/lasso modifiers, menu gestures) reads Primary instead.
    public static class PlatformModifiers {
        public static KeyModifiers Primary => Chrome.Current.PrimaryModifier();

        //Test-only seam: forces this async flow's chrome to resolve as if running on the given platform, so
        //both branches are exercised without gating tests on the host OS.
        internal static IDisposable UseIsMacOs(bool isMacOs) =>
            Chrome.UseOverride(isMacOs ? UiChrome.Mac : UiChrome.Kde, hostIsMac: isMacOs);
    }
}
