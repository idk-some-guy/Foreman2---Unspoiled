using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Controls;
using Avalonia.Threading;

namespace Foreman.App.Tests.support {
    internal static class WindowKeys {
        public static void Press(Window window, Key key, KeyModifiers modifiers = KeyModifiers.None) {
            window.KeyPress(key, (RawInputModifiers)modifiers, PhysicalKey.None, null);
            window.KeyRelease(key, (RawInputModifiers)modifiers, PhysicalKey.None, null);
            Dispatcher.UIThread.RunJobs();
        }
    }
}
