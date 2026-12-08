using Avalonia.Input;
using Foreman.Kit.Platform;
using System.Collections.Generic;

namespace Foreman.App.Menus {
    public static class LocalChords {
        public static KeyModifiers PaneDigit(UiChrome chrome) => chrome == UiChrome.Mac ? KeyModifiers.Meta : KeyModifiers.Alt;

        public static KeyModifiers SubPaneDigit(UiChrome chrome) => chrome == UiChrome.Mac ? KeyModifiers.Meta | KeyModifiers.Alt : KeyModifiers.Control;

        public static bool IsPaneDigit(KeyModifiers modifiers, UiChrome chrome) =>
            chrome == UiChrome.Mac ? modifiers.HasFlag(KeyModifiers.Meta) && !modifiers.HasFlag(KeyModifiers.Alt) : modifiers == PaneDigit(chrome);

        public static bool IsSubPaneDigit(KeyModifiers modifiers, UiChrome chrome) =>
            chrome == UiChrome.Mac ? modifiers.HasFlag(KeyModifiers.Meta) && modifiers.HasFlag(KeyModifiers.Alt) : modifiers == SubPaneDigit(chrome);

        public static IReadOnlyList<KeyGesture> StepLinkForward(UiChrome chrome) =>
            chrome == UiChrome.Mac ? [new(Key.Tab, KeyModifiers.Alt)] : [new(Key.OemCloseBrackets, KeyModifiers.Control)];

        public static IReadOnlyList<KeyGesture> StepLinkBack(UiChrome chrome) =>
            chrome == UiChrome.Mac ? [new(Key.Tab, KeyModifiers.Alt | KeyModifiers.Shift)] : [new(Key.OemOpenBrackets, KeyModifiers.Control)];

        public static IReadOnlyList<KeyGesture> OpenNetwork(UiChrome chrome) =>
            [new(Key.Down, chrome.PrimaryModifier())];

        public static IReadOnlyList<KeyGesture> BackToNetworks(UiChrome chrome) =>
            chrome == UiChrome.Mac
                ? [new(Key.Up, KeyModifiers.Meta)]
                : [new(Key.Up, KeyModifiers.Control), new(Key.Left, KeyModifiers.Alt), new(Key.Escape)];

        public static KeyGesture? RevertRow(UiChrome chrome) => chrome == UiChrome.Mac ? new KeyGesture(Key.Back, KeyModifiers.Meta) : null;

        public static bool IsRevertRow(KeyEventArgs e, UiChrome chrome) =>
            RevertRow(chrome) is { } gesture && e.Key == gesture.Key && e.KeyModifiers == gesture.KeyModifiers;
    }
}
