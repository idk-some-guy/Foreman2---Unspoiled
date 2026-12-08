using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Foreman.App.Canvas;
using Foreman.App.Canvas.Elements;
using Foreman.App.Tests.Inspector;
using Foreman.App.Tests.support;
using Foreman.Kit.Platform;
using System;
using System.Linq;
using Xunit;
using Point = System.Drawing.Point;

namespace Foreman.App.Tests.Canvas {
    public class ContextMenuKeyTests {
        private static CanvasFixture Hub(out BaseNodeElement hub) {
            CanvasFixture fx = CanvasFixture.WithVanilla();
            BaseNodeElement feeder = KeyboardRig.AddSupplier(fx, "copper-plate", new Point(0, 0));
            hub = KeyboardRig.AddRecipe(fx, "copper-cable", new Point(0, 300));
            BaseNodeElement consumer = KeyboardRig.AddConsumer(fx, "copper-cable", new Point(0, 600));
            var plate = new Foreman.Models.ItemQualityPair(fx.Cache.Items["copper-plate"], fx.Cache.DefaultQuality!);
            var cable = new Foreman.Models.ItemQualityPair(fx.Cache.Items["copper-cable"], fx.Cache.DefaultQuality!);
            fx.Viewer.Session.Editor.CreateLink(feeder.ViewModel.Id, hub.ViewModel.Id, plate);
            fx.Viewer.Session.Editor.CreateLink(hub.ViewModel.Id, consumer.ViewModel.Id, cable);
            fx.Control.Focus();
            KeyboardRig.Press(fx.Control, Key.Tab);
            KeyboardRig.Press(fx.Control, Key.Tab);
            Assert.Same(hub, fx.Control.FocusedNode);
            return fx;
        }

        [AvaloniaTheory]
        [InlineData(UiChrome.Kde, Key.Apps, KeyModifiers.None)]
        [InlineData(UiChrome.Gnome, Key.Apps, KeyModifiers.None)]
        [InlineData(UiChrome.Kde, Key.F10, KeyModifiers.Shift)]
        [InlineData(UiChrome.Gnome, Key.F10, KeyModifiers.Shift)]
        public void MenuKeysOpenTheFocusedNodeMenu(UiChrome chrome, Key key, KeyModifiers modifiers) {
            using IDisposable platform = Chrome.UseOverride(chrome, false);
            CanvasFixture fx = Hub(out _);
            using CanvasFixture owner = fx;

            Assert.True(KeyboardRig.Press(fx.Control, key, modifiers));

            Assert.NotNull(fx.Control.LastContextMenuEntries);
            Assert.Contains(fx.Control.LastContextMenuEntries, e => e.Caption == "Delete node");
        }

        [AvaloniaTheory]
        [InlineData(UiChrome.Kde)]
        [InlineData(UiChrome.Gnome)]
        public void MenuKeyOpensTheFocusedLinkMenuAndCtrlBracketsStepLinks(UiChrome chrome) {
            using IDisposable platform = Chrome.UseOverride(chrome, false);
            CanvasFixture fx = Hub(out _);
            using CanvasFixture owner = fx;

            Assert.True(KeyboardRig.Press(fx.Control, Key.OemCloseBrackets, KeyModifiers.Control));
            LinkElement first = fx.Control.FocusedLink!;
            Assert.NotNull(first);
            Assert.True(KeyboardRig.Press(fx.Control, Key.OemCloseBrackets, KeyModifiers.Control));
            Assert.NotSame(first, fx.Control.FocusedLink);
            Assert.True(KeyboardRig.Press(fx.Control, Key.OemOpenBrackets, KeyModifiers.Control));
            Assert.Same(first, fx.Control.FocusedLink);

            Assert.True(KeyboardRig.Press(fx.Control, Key.Apps));

            Assert.Contains(fx.Control.LastContextMenuEntries!, e => e.Caption == "Show Inspector");
            Assert.Contains(fx.Control.LastContextMenuEntries!, e => e.Caption == "Rounded");
        }

        [AvaloniaFact]
        public void AltTabDoesNotStepLinksUnderLinux() {
            using IDisposable platform = Chrome.UseOverride(UiChrome.Kde, false);
            CanvasFixture fx = Hub(out BaseNodeElement hub);
            using CanvasFixture owner = fx;

            KeyboardRig.Press(fx.Control, Key.Tab, KeyModifiers.Alt);

            Assert.Null(fx.Control.FocusedLink);
            Assert.Same(hub, fx.Control.FocusedNode);
        }

        [AvaloniaFact]
        public void ShiftF10DoesNothingUnderMacAndAltTabStillSteps() {
            using IDisposable platform = Chrome.UseOverride(UiChrome.Mac, true);
            CanvasFixture fx = Hub(out _);
            using CanvasFixture owner = fx;

            Assert.False(KeyboardRig.Press(fx.Control, Key.F10, KeyModifiers.Shift));
            Assert.Null(fx.Control.LastContextMenuEntries);
            Assert.False(KeyboardRig.Press(fx.Control, Key.Apps));
            Assert.Null(fx.Control.LastContextMenuEntries);

            KeyboardRig.Press(fx.Control, Key.Tab, KeyModifiers.Alt);
            Assert.NotNull(fx.Control.FocusedLink);
        }
    }

    public class NetworksListMenuKeyTests {
        [AvaloniaTheory]
        [InlineData(Key.Apps, KeyModifiers.None)]
        [InlineData(Key.F10, KeyModifiers.Shift)]
        public void MenuKeyOpensTheRowMenu(Key key, KeyModifiers modifiers) {
            using IDisposable platform = Chrome.UseOverride(UiChrome.Kde, false);
            using NetworkInspectorRig rig = NetworkInspectorRig.Open();
            rig.Vm.IsPinned = true;
            rig.Pump();
            Foreman.Models.Networks.Network network = rig.Train("Iron line");
            rig.Pump();
            rig.List.Select(network);
            ContextMenu menu = rig.List.List.Items.OfType<ListBoxItem>().Single().ContextMenu!;
            Assert.False(menu.IsOpen);

            rig.List.List.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = key, KeyModifiers = modifiers });
            rig.Pump();

            Assert.True(menu.IsOpen);
            Assert.Equal(["Open Network", "Rename", "Select Nodes", null, "Delete Network…"], menu.Items.Select(i => (i as MenuItem)?.Header as string));
        }

        [AvaloniaFact]
        public void CtrlDownOpensTheSelectedNetworkUnderKde() {
            using IDisposable platform = Chrome.UseOverride(UiChrome.Kde, false);
            using NetworkInspectorRig rig = NetworkInspectorRig.Open();
            rig.Vm.IsPinned = true;
            rig.Pump();
            Foreman.Models.Networks.Network network = rig.Train("Iron line");
            rig.Pump();
            rig.List.Select(network);

            rig.List.List.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.Down, KeyModifiers = KeyModifiers.Control });
            rig.Pump();

            Assert.Same(network, rig.Vm.OpenedNetwork);
        }
    }
}
