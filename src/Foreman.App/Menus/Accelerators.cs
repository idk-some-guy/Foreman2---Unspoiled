using Avalonia.Input;
using Foreman.Kit.Platform;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Input;

namespace Foreman.App.Menus {
    public static class Accelerators {
        private const KeyModifiers C = KeyModifiers.Control;
        private const KeyModifiers S = KeyModifiers.Shift;
        private const KeyModifiers M = KeyModifiers.Meta;
        private const KeyModifiers A = KeyModifiers.Alt;
        private const KeyModifiers None = KeyModifiers.None;

        private static KeyGesture G(Key key, KeyModifiers mods = None) => new(key, mods);

        private static readonly KeyGesture[] Empty = [];

        private sealed record Row(KeyGesture[] Mac, KeyGesture[] Kde, KeyGesture[] Gnome);

        private static Row Swap(Key key, KeyModifiers extra = None) =>
            new([G(key, M | extra)], [G(key, C | extra)], [G(key, C | extra)]);

        private static Row Same(KeyGesture[] mac, params KeyGesture[] linux) => new(mac, linux, linux);

        private static readonly Dictionary<MenuCommand, Row> Table = new() {
            [MenuCommand.NewGraph] = Swap(Key.N),
            [MenuCommand.Open] = Swap(Key.O),
            [MenuCommand.Save] = Swap(Key.S),
            [MenuCommand.Duplicate] = Swap(Key.S, S),
            [MenuCommand.SyncResearch] = new([G(Key.R, M)], [G(Key.R, C), G(Key.F5)], [G(Key.R, C)]),
            [MenuCommand.SyncResearchFromAnotherSave] = Swap(Key.R, S),
            [MenuCommand.ExportImage] = Swap(Key.E, S),
            [MenuCommand.Welcome] = Swap(Key.D1, S),
            [MenuCommand.Close] = Swap(Key.W),
            [MenuCommand.Quit] = Swap(Key.Q),
            [MenuCommand.Undo] = Swap(Key.Z),
            [MenuCommand.Redo] = Swap(Key.Z, S),
            [MenuCommand.SelectAll] = Swap(Key.A),
            [MenuCommand.DeselectAll] = Swap(Key.A, S),
            [MenuCommand.FindNode] = Swap(Key.F),
            [MenuCommand.FindNext] = new([G(Key.G, M)], [G(Key.F3), G(Key.G, C)], [G(Key.G, C)]),
            [MenuCommand.FindPrevious] = new([G(Key.G, M | S)], [G(Key.F3, S), G(Key.G, C | S)], [G(Key.G, C | S)]),
            [MenuCommand.SelectNextNode] = Same(Empty, G(Key.Tab)),
            [MenuCommand.SelectPreviousNode] = Same(Empty, G(Key.Tab, S)),
            [MenuCommand.ZoomIn] = Swap(Key.OemPlus),
            [MenuCommand.ZoomOut] = Swap(Key.OemMinus),
            [MenuCommand.ActualSize] = Swap(Key.D0),
            [MenuCommand.FitToGraph] = Swap(Key.D0, S),
            [MenuCommand.ShowGridlines] = Same([G(Key.G, M | A)], G(Key.L, C | S)),
            [MenuCommand.ShowLogistics] = Same([G(Key.L, M | A)], G(Key.B, C | S)),
            [MenuCommand.PauseAllCalculations] = Same([G(Key.P, M | A)], G(Key.P, C | S)),
            [MenuCommand.ShowInspector] = Same([G(Key.I, M | A)], G(Key.F9)),
            [MenuCommand.PinInspector] = Same([G(Key.I, M | A | S)], G(Key.F9, S)),
            [MenuCommand.ShowNetworks] = Same([G(Key.N, M | A)], G(Key.N, C | S)),
            [MenuCommand.ShowToolbar] = new([G(Key.T, M | A)], Empty, Empty),
            [MenuCommand.FullScreen] = new([G(Key.F, M | C)], [G(Key.F, C | S), G(Key.F11)], [G(Key.F11)]),
            [MenuCommand.Research] = Same([G(Key.R, M | A)], G(Key.T, C | S)),
            [MenuCommand.ShowMenubar] = new(Empty, [G(Key.M, C)], Empty),
            [MenuCommand.Settings] = new([G(Key.OemComma, M)], [G(Key.OemComma, C | S), G(Key.OemComma, C)], [G(Key.OemComma, C)]),
            [MenuCommand.Help] = new([G(Key.OemQuestion, M | S)], [G(Key.F1)], [G(Key.F1)]),
            [MenuCommand.KeyboardShortcuts] = new(Empty, Empty, [G(Key.OemQuestion, C | S)]),
            [MenuCommand.Hide] = new([G(Key.H, M)], Empty, Empty),
            [MenuCommand.HideOthers] = new([G(Key.H, M | A)], Empty, Empty),
            [MenuCommand.Minimize] = new([G(Key.M, M)], Empty, Empty),
            [MenuCommand.MainMenu] = new(Empty, [G(Key.F10)], [G(Key.F10)]),
            [MenuCommand.CancelInFlight] = new([G(Key.OemPeriod, M)], [G(Key.OemPeriod, C)], [G(Key.OemPeriod, C)]),
        };

        private static readonly HashSet<MenuCommand> ClaimedByViews = [
            MenuCommand.Undo, MenuCommand.Redo, MenuCommand.Cut, MenuCommand.Copy, MenuCommand.Paste, MenuCommand.Delete,
            MenuCommand.SelectNextNode, MenuCommand.SelectPreviousNode,
        ];

        public static IReadOnlyList<KeyGesture> For(MenuCommand command, UiChrome chrome) =>
            Table.TryGetValue(command, out Row? row)
                ? chrome switch { UiChrome.Mac => row.Mac, UiChrome.Kde => row.Kde, _ => row.Gnome }
                : Empty;

        public static IReadOnlyList<KeyBinding> Bindings(UiChrome chrome, System.Func<MenuCommand, ICommand?> resolve) {
            if (chrome == UiChrome.Mac)
                return [];
            var bindings = new List<KeyBinding>();
            foreach (MenuCommand command in Table.Keys.Where(c => !ClaimedByViews.Contains(c))) {
                if (resolve(command) is not { } resolved)
                    continue;
                foreach (KeyGesture gesture in For(command, chrome))
                    bindings.Add(new KeyBinding { Gesture = gesture, Command = resolved, CommandParameter = command });
            }
            return bindings;
        }
    }
}
