using Avalonia.Input;

namespace Foreman.Kit.Platform {
    public static class UiChromeTraits {
        public static bool UsesHeaderBar(this UiChrome chrome) => chrome == UiChrome.Gnome;

        public static bool UsesInWindowMenuBar(this UiChrome chrome) => chrome == UiChrome.Kde;

        public static ButtonRowOrder ButtonOrder(this UiChrome chrome) => chrome switch {
            UiChrome.Kde => ButtonRowOrder.AffirmativeFirst,
            UiChrome.Gnome => ButtonRowOrder.CancelFirst,
            _ => ButtonRowOrder.Mac,
        };

        public static ShortcutTextStyle ShortcutText(this UiChrome chrome) => chrome switch {
            UiChrome.Kde => ShortcutTextStyle.Qt,
            UiChrome.Gnome => ShortcutTextStyle.Gtk,
            _ => ShortcutTextStyle.MacGlyphs,
        };

        public static string SettingsWord(this UiChrome chrome) => chrome == UiChrome.Gnome ? "Preferences" : "Settings";

        public static bool UsesAccessKeys(this UiChrome chrome) => chrome != UiChrome.Mac;

        public static KeyModifiers PrimaryModifier(this UiChrome chrome) => chrome == UiChrome.Mac ? KeyModifiers.Meta : KeyModifiers.Control;

        public static KeyGesture? ConfirmDestructiveChord(this UiChrome chrome) => chrome == UiChrome.Mac ? new KeyGesture(Key.Back, KeyModifiers.Meta) : null;
    }
}
