using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Threading;
using Foreman.Kit.Composites;
using Foreman.Kit.Platform;
using Foreman.Kit.Tests.support;
using System;
using System.Linq;
using Xunit;

namespace Foreman.Kit.Tests.Composites {
    public sealed class NativeMenuPopupTests {
        private sealed class Stub : System.Windows.Input.ICommand {
            public int Executed { get; private set; }
            public event EventHandler? CanExecuteChanged { add { } remove { } }
            public bool CanExecute(object? parameter) => true;
            public void Execute(object? parameter) => Executed++;
        }

        private static NativeMenu Sample(Stub stub) => new() {
            Items = {
                new NativeMenuItem("_Save") { Gesture = new KeyGesture(Key.S, KeyModifiers.Control), Command = stub },
                new NativeMenuItemSeparator(),
                new NativeMenuItem("_Edit") { Menu = new NativeMenu { Items = { new NativeMenuItem("_Copy") { Command = stub } } } },
            },
        };

        [AvaloniaFact]
        public void ShowOpensAContextMenuWithTheConvertedRows() {
            using var fixture = new KitFixture();
            using var chrome = Chrome.UseOverride(UiChrome.Kde, hostIsMac: false);
            var anchor = new Button { Content = "Anchor" };
            fixture.Window.Content = anchor;
            Dispatcher.UIThread.RunJobs();

            using NativeMenuPopup popup = NativeMenuPopup.Show(Sample(new Stub()), anchor, PlacementMode.BottomEdgeAlignedRight);

            Assert.True(popup.Menu.IsOpen);
            Assert.Equal(3, popup.Menu.Items.Count);
            Assert.IsType<Separator>(popup.Menu.Items[1]);
            var edit = Assert.IsType<MenuItem>(popup.Menu.Items[2]);
            Assert.Single(edit.Items);
            popup.Menu.Close();
        }

        [AvaloniaFact]
        public void SubmenuOpeningCallbackRunsForTheOpenedItem() {
            using var fixture = new KitFixture();
            var anchor = new Button { Content = "Anchor" };
            fixture.Window.Content = anchor;
            Dispatcher.UIThread.RunJobs();
            NativeMenuItem? opened = null;

            using NativeMenuPopup popup = NativeMenuPopup.Show(Sample(new Stub()), anchor, PlacementMode.Bottom, item => opened = item);
            var edit = Assert.IsType<MenuItem>(popup.Menu.Items[2]);
            edit.Open();
            Dispatcher.UIThread.RunJobs();

            Assert.Equal("_Edit", opened?.Header);
            popup.Menu.Close();
        }

        [AvaloniaFact]
        public void ClosingTheMenuReleasesTheItemSubscriptions() {
            using var fixture = new KitFixture();
            var anchor = new Button { Content = "Anchor" };
            fixture.Window.Content = anchor;
            Dispatcher.UIThread.RunJobs();
            NativeMenu source = Sample(new Stub());

            NativeMenuPopup popup = NativeMenuPopup.Show(source, anchor, PlacementMode.Bottom);
            NativeMenuItem save = source.Items.OfType<NativeMenuItem>().First();
            MenuItem row = popup.Menu.Items.OfType<MenuItem>().First();
            save.IsEnabled = false;
            Assert.False(row.IsEnabled);
            popup.Menu.Close();
            Dispatcher.UIThread.RunJobs();
            save.IsEnabled = true;

            Assert.False(row.IsEnabled);
        }
    }
}
