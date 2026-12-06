using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Foreman.Kit.Controls;
using Foreman.Kit.Platform;
using Foreman.Kit.Tests.support;
using System;
using System.Linq;
using Xunit;

namespace Foreman.Kit.Tests.Controls {
    public sealed class StepperPrimaryModifierTests {
        private static (Stepper Stepper, TextBox Box, KitFixture Fixture) Show() {
            var fixture = new KitFixture();
            Application.Current!.TryGetResource("Kit.Stepper", null, out object? theme);
            var stepper = new Stepper { Theme = (ControlTheme)theme!, Minimum = 0, Maximum = 100, Value = 5 };
            fixture.Window.Content = stepper;
            Dispatcher.UIThread.RunJobs();
            return (stepper, stepper.GetVisualDescendants().OfType<TextBox>().Single(t => t.Name == "PART_ValueBox"), fixture);
        }

        private static void Press(TextBox box, Key key, KeyModifiers modifiers) {
            box.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = key, KeyModifiers = modifiers });
            Dispatcher.UIThread.RunJobs();
        }

        [AvaloniaTheory]
        [InlineData(UiChrome.Kde)]
        [InlineData(UiChrome.Gnome)]
        public void ControlUpAndDownPassThroughTheFieldOnLinux(UiChrome chrome) {
            using IDisposable scope = Chrome.UseOverride(chrome, hostIsMac: false);
            (Stepper stepper, TextBox box, KitFixture fixture) = Show();
            using (fixture) {
                Press(box, Key.Up, KeyModifiers.Control);
                Assert.Equal(5, stepper.Value);
                Press(box, Key.Down, KeyModifiers.Control);
                Assert.Equal(5, stepper.Value);
                Press(box, Key.Up, KeyModifiers.None);
                Assert.Equal(6, stepper.Value);
            }
        }

        [AvaloniaTheory]
        [InlineData(UiChrome.Kde)]
        [InlineData(UiChrome.Gnome)]
        public void PageUpAndPageDownStepByTenIncrementsOnLinux(UiChrome chrome) {
            using IDisposable scope = Chrome.UseOverride(chrome, hostIsMac: false);
            (Stepper stepper, TextBox box, KitFixture fixture) = Show();
            using (fixture) {
                Press(box, Key.PageUp, KeyModifiers.None);
                Assert.Equal(15, stepper.Value);
                Press(box, Key.PageDown, KeyModifiers.None);
                Assert.Equal(5, stepper.Value);
            }
        }

        [AvaloniaFact]
        public void PageUpAndPageDownStillDoNothingOnTheMac() {
            using IDisposable scope = Chrome.UseOverride(UiChrome.Mac, hostIsMac: true);
            (Stepper stepper, TextBox box, KitFixture fixture) = Show();
            using (fixture) {
                Press(box, Key.PageUp, KeyModifiers.None);
                Press(box, Key.PageDown, KeyModifiers.None);
                Assert.Equal(5, stepper.Value);
            }
        }

        [AvaloniaFact]
        public void CommandUpStillStepsOnTheMac() {
            using IDisposable scope = Chrome.UseOverride(UiChrome.Mac, hostIsMac: true);
            (Stepper stepper, TextBox box, KitFixture fixture) = Show();
            using (fixture) {
                Press(box, Key.Up, KeyModifiers.Meta);
                Assert.Equal(6, stepper.Value);
            }
        }
    }
}
