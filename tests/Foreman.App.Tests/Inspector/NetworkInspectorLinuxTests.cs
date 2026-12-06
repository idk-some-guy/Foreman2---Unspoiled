using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Foreman.App.Tests.support;
using Foreman.App.Views.Inspector;
using Foreman.App.Views.Networks;
using Foreman.Graph;
using Foreman.Kit.Controls;
using Foreman.Kit.Platform;
using Foreman.Models.Networks;
using Foreman.Models.Nodes;
using System.Linq;
using Xunit;

namespace Foreman.App.Tests.Inspector {
    public sealed class NetworkInspectorLinuxTests {
        private static void Press(Control target, Key key, KeyModifiers modifiers = KeyModifiers.None) {
            target.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = key, KeyModifiers = modifiers });
            Dispatcher.UIThread.RunJobs();
        }

        [AvaloniaTheory]
        [InlineData(UiChrome.Kde, 88, 56)]
        [InlineData(UiChrome.Gnome, 116, 84)]
        public void TheNetworkSteppersTotalTheChromeWidths(UiChrome chrome, double figure, double count) {
            using var scope = ChromeScope.Open(chrome);
            using var rig = NetworkInspectorRig.Open();
            Network train = rig.Train();
            rig.Show(train);
            rig.Body.ModeSegmented.SelectedIndex = 1;
            rig.Pump();

            Assert.Equal(figure, rig.Body.FigureStepper.Width);
            Assert.Equal(figure, rig.Body.FigureStepper.Bounds.Width, 0.5);
            foreach (Stepper stepper in new[] { rig.Body.LocomotivesStepper, rig.Body.WagonsStepper, rig.Body.FixedStepper }) {
                Assert.Equal(count, stepper.Width);
                Assert.Equal(count, stepper.Bounds.Width, 0.5);
            }

            rig.Show(rig.Bots());
            Assert.Equal(figure, rig.Body.FigureStepper.Bounds.Width, 0.5);
        }

        [AvaloniaTheory]
        [InlineData(UiChrome.Kde, 56)]
        [InlineData(UiChrome.Gnome, 84)]
        public void ThePerWagonAndPumpStepperTotalTheChromeWidth(UiChrome chrome, double width) {
            using var scope = ChromeScope.Open(chrome);
            using var rig = NetworkInspectorRig.Open();
            NodeId id = rig.Node(rig.Train());
            rig.Load(id, "iron-plate", 3);
            rig.Load(id, "water", 100);
            rig.Settle();
            rig.Select(id);

            Assert.Equal(width, rig.NodeBody.PerWagonStepper.Bounds.Width, 0.5);
            Assert.Equal(width, rig.NodeBody.PumpsPerWagonStepper.Bounds.Width, 0.5);
        }

        [AvaloniaTheory]
        [InlineData(UiChrome.Kde, 56, 88, 72)]
        [InlineData(UiChrome.Gnome, 84, 116, 100)]
        public void TheSiloAndStationRowsFollowTheChromeWidths(UiChrome chrome, double count, double launch, double rate) {
            using var scope = ChromeScope.Open(chrome);

            Assert.Equal(count, new SiloGroups().SilosStepper.Width);
            Assert.Equal(count, new StationCountRow("Per wagon", "Per wagon", 12).Stepper.Width);
            Assert.Equal(launch, new SiloLaunchRow().Stepper.Width);
            Assert.Equal(rate, new SiloCargoBlock().RateStepper.Width);
        }

        [AvaloniaTheory]
        [InlineData(UiChrome.Kde)]
        [InlineData(UiChrome.Gnome)]
        public void ControlUpAltLeftAndEscapeGoBackToTheListAndMetaUpDoesNot(UiChrome chrome) {
            using var scope = ChromeScope.Open(chrome);
            using var rig = NetworkInspectorRig.Open();
            Network network = rig.Train();

            rig.Show(network);
            Press(rig.Body.NameBox, Key.Up, KeyModifiers.Meta);
            Assert.True(rig.Vm.HasNetwork);

            foreach ((Key key, KeyModifiers modifiers) in new[] { (Key.Up, KeyModifiers.Control), (Key.Left, KeyModifiers.Alt), (Key.Escape, KeyModifiers.None) }) {
                rig.Show(network);
                Press(rig.Body.LocomotivesStepper, key, modifiers);
                rig.Pump();
                Assert.False(rig.Vm.HasNetwork, $"{modifiers}+{key}");
                Assert.True(rig.List.IsEffectivelyVisible);
                Assert.Same(network, rig.List.SelectedNetwork);
            }
        }

        [AvaloniaFact]
        public void TheMacBacksOutOnCommandUpAndEscapeButNotAltLeft() {
            using var scope = ChromeScope.Open(UiChrome.Mac, hostIsMac: true);
            using var rig = NetworkInspectorRig.Open();
            Network network = rig.Train();

            rig.Show(network);
            Press(rig.Body.NameBox, Key.Left, KeyModifiers.Alt);
            Press(rig.Body.NameBox, Key.Up, KeyModifiers.Control);
            Assert.True(rig.Vm.HasNetwork);

            Press(rig.Body.NameBox, Key.Up, KeyModifiers.Meta);
            rig.Pump();
            Assert.False(rig.Vm.HasNetwork);

            rig.Show(network);
            Press(rig.Body.LocomotivesStepper, Key.Escape);
            rig.Pump();
            Assert.False(rig.Vm.HasNetwork);
        }

        [AvaloniaTheory]
        [InlineData(UiChrome.Kde)]
        [InlineData(UiChrome.Gnome)]
        public void TheBackButtonIsNamedNetworksAndCarriesNoAccessKey(UiChrome chrome) {
            using var scope = ChromeScope.Open(chrome);
            using var rig = NetworkInspectorRig.Open();
            Network network = rig.Train();
            rig.Show(network);

            Assert.True(rig.Window.Inspector.NetworksBackButton.IsEffectivelyVisible);
            Assert.Equal("Networks", Avalonia.Automation.AutomationProperties.GetName(rig.Window.Inspector.NetworksBackButton));
            rig.Window.Inspector.NetworksBackButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            rig.Pump();
            Assert.False(rig.Vm.HasNetwork);
        }

        [AvaloniaTheory]
        [InlineData(UiChrome.Kde)]
        [InlineData(UiChrome.Gnome)]
        public void InTheListControlDownOpensReturnRenamesAndDeleteDeletes(UiChrome chrome) {
            using var scope = ChromeScope.Open(chrome);
            using var rig = NetworkInspectorRig.Open();
            rig.Vm.IsPinned = true;
            rig.Pump();
            Network network = rig.Train("Iron line");
            rig.Pump();
            rig.List.Select(network);

            Press(rig.List.List, Key.Down, KeyModifiers.Meta);
            Assert.False(rig.Vm.HasNetwork);

            Press(rig.List.List, Key.Down, KeyModifiers.Control);
            rig.Pump();
            Assert.Same(network, rig.Vm.OpenedNetwork);

            rig.Vm.BackToList();
            rig.Pump();
            rig.List.Select(network);
            Press(rig.List.List, Key.Enter);
            Assert.NotNull(rig.List.RenameBox);
            Press(rig.List.RenameBox!, Key.Escape);

            Press(rig.List.List, Key.Delete);
            rig.Pump();
            Assert.Empty(rig.Graph.Networks);
        }

        [AvaloniaFact]
        public void TheMacListOpensOnCommandDownNotControlDown() {
            using var scope = ChromeScope.Open(UiChrome.Mac, hostIsMac: true);
            using var rig = NetworkInspectorRig.Open();
            rig.Vm.IsPinned = true;
            rig.Pump();
            Network network = rig.Train("Iron line");
            rig.Pump();
            rig.List.Select(network);

            Press(rig.List.List, Key.Down, KeyModifiers.Control);
            Assert.False(rig.Vm.HasNetwork);
            Press(rig.List.List, Key.Down, KeyModifiers.Meta);
            rig.Pump();
            Assert.Same(network, rig.Vm.OpenedNetwork);
        }

        [AvaloniaTheory]
        [InlineData(UiChrome.Kde)]
        [InlineData(UiChrome.Gnome)]
        public void LinuxStationRowsHaveNoRevertChord(UiChrome chrome) {
            using var scope = ChromeScope.Open(chrome);
            var row = new StationCountRow("Per wagon", "Per wagon", 12);
            int reverts = 0;
            row.RevertRequested += (_, _) => reverts++;
            row.Apply(5, null, true, "Revert", "Sets it back.");

            foreach (KeyModifiers modifiers in new[] { KeyModifiers.Control, KeyModifiers.Meta, KeyModifiers.None })
                Press(row.Row, Key.Back, modifiers);

            Assert.Equal(0, reverts);
            row.Revert.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Assert.Equal(1, reverts);
        }

        [AvaloniaFact]
        public void TheMacStationRowsRevertOnCommandBackspace() {
            using var scope = ChromeScope.Open(UiChrome.Mac, hostIsMac: true);
            var row = new StationCountRow("Per wagon", "Per wagon", 12);
            int reverts = 0;
            row.RevertRequested += (_, _) => reverts++;
            row.Apply(5, null, true, "Revert", "Sets it back.");

            Press(row.Row, Key.Back, KeyModifiers.Meta);

            Assert.Equal(1, reverts);
        }
    }
}
