using Avalonia.Input;
using Foreman.Kit.Platform;
using Xunit;

namespace Foreman.Kit.Tests.Platform {
    public class ShortcutTextTests {
        [Theory]
        [InlineData(Key.S, KeyModifiers.Control | KeyModifiers.Shift, UiChrome.Kde, "Ctrl+Shift+S")]
        [InlineData(Key.S, KeyModifiers.Control | KeyModifiers.Shift, UiChrome.Gnome, "Shift+Ctrl+S")]
        [InlineData(Key.S, KeyModifiers.Meta | KeyModifiers.Shift, UiChrome.Mac, "⇧⌘S")]
        [InlineData(Key.OemPlus, KeyModifiers.Control, UiChrome.Kde, "Ctrl++")]
        [InlineData(Key.OemMinus, KeyModifiers.Control, UiChrome.Kde, "Ctrl+-")]
        [InlineData(Key.OemComma, KeyModifiers.Control | KeyModifiers.Shift, UiChrome.Kde, "Ctrl+Shift+,")]
        [InlineData(Key.OemQuestion, KeyModifiers.Control | KeyModifiers.Shift, UiChrome.Gnome, "Ctrl+?")]
        [InlineData(Key.Enter, KeyModifiers.Alt, UiChrome.Kde, "Alt+Enter")]
        [InlineData(Key.Escape, KeyModifiers.None, UiChrome.Gnome, "Esc")]
        [InlineData(Key.PageDown, KeyModifiers.None, UiChrome.Kde, "Page Down")]
        [InlineData(Key.PageUp, KeyModifiers.None, UiChrome.Gnome, "Page Up")]
        [InlineData(Key.Back, KeyModifiers.None, UiChrome.Kde, "Backspace")]
        [InlineData(Key.F9, KeyModifiers.Shift, UiChrome.Gnome, "Shift+F9")]
        [InlineData(Key.D0, KeyModifiers.Control | KeyModifiers.Shift, UiChrome.Kde, "Ctrl+Shift+0")]
        [InlineData(Key.OemPeriod, KeyModifiers.Control, UiChrome.Kde, "Ctrl+.")]
        [InlineData(Key.Tab, KeyModifiers.Shift, UiChrome.Kde, "Shift+Tab")]
        [InlineData(Key.Delete, KeyModifiers.None, UiChrome.Kde, "Delete")]
        [InlineData(Key.Down, KeyModifiers.Meta, UiChrome.Mac, "⌘↓")]
        [InlineData(Key.R, KeyModifiers.Meta | KeyModifiers.Alt, UiChrome.Mac, "⌥⌘R")]
        public void Format(Key key, KeyModifiers mods, UiChrome chrome, string expected) =>
            Assert.Equal(expected, ShortcutText.Format(new KeyGesture(key, mods), chrome));
    }
}
