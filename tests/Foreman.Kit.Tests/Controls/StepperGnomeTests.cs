using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Media;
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
    public sealed class StepperGnomeTests {
        private sealed class Rig : IDisposable {
            private readonly KitFixture fixture = new();
            private readonly LinuxTokenScope tokens = new();
            private readonly IDisposable? chrome;

            public Rig(UiChrome? chromeKind) {
                if (chromeKind is { } kind) {
                    chrome = Chrome.UseOverride(kind, hostIsMac: false);
                    ChromeClasses.Apply(fixture.Window);
                }
            }

            public KitFixture Fixture => fixture;

            public Stepper Show(Action<Stepper>? configure = null) {
                Application.Current!.TryGetResource("Kit.Stepper", null, out object? theme);
                var stepper = new Stepper { Theme = (ControlTheme)theme!, Minimum = 0, Maximum = 100, Value = 5 };
                configure?.Invoke(stepper);
                fixture.Window.Content = stepper;
                Dispatcher.UIThread.RunJobs();
                return stepper;
            }

            public void Dispose() {
                chrome?.Dispose();
                tokens.Dispose();
                fixture.Dispose();
            }
        }

        private static Button Named(Stepper s, string name) => s.GetVisualDescendants().OfType<Button>().Single(b => b.Name == name);
        private static string PathData(Button b) => b.GetVisualDescendants().OfType<Path>().Single().Data!.ToString()!;

        private static string Glyph(string key) {
            Assert.True(Application.Current!.TryGetResource(key, null, out object? value));
            return value!.ToString()!;
        }

        private static double MacTotal() {
            using var rig = new Rig(null);
            return rig.Show().Bounds.Width;
        }

        [AvaloniaTheory]
        [InlineData(false, 84)]
        [InlineData(true, 116)]
        public void Gnome_TotalWidthIsTheRuledFieldPlus44(bool wide, double total) {
            using var rig = new Rig(UiChrome.Gnome);
            Stepper stepper = rig.Show(s => s.IsWide = wide);

            Assert.Equal(total, stepper.Bounds.Width, 0.5);
        }

        [AvaloniaFact]
        public void Gnome_HasMinusAndPlusButtonsOf22By22WithTheMinusAndPlusGlyphs() {
            using var rig = new Rig(UiChrome.Gnome);
            Stepper stepper = rig.Show();

            Button minus = Named(stepper, "PART_Down");
            Button plus = Named(stepper, "PART_Up");
            Assert.Equal(new Size(22, 22), minus.Bounds.Size);
            Assert.Equal(new Size(22, 22), plus.Bounds.Size);
            Assert.Equal(Glyph("Kit.Glyph.Minus.12"), PathData(minus));
            Assert.Equal(Glyph("Kit.Glyph.Plus.12"), PathData(plus));
            Assert.True(minus.TranslatePoint(default, stepper)!.Value.X < plus.TranslatePoint(default, stepper)!.Value.X);
            Assert.Equal(stepper.Bounds.Width, plus.TranslatePoint(new Point(22, 0), stepper)!.Value.X, 0.5);
        }

        [AvaloniaFact]
        public void Gnome_EdgesAreSharedOnePointBorderStrongWithOuterRadiusSix() {
            using var rig = new Rig(UiChrome.Gnome);
            Stepper stepper = rig.Show();
            ISolidColorBrush strong = Assert.IsAssignableFrom<ISolidColorBrush>(rig.Fixture.Brush("Foreman.Color.BorderStrong"));

            Border field = stepper.GetVisualDescendants().OfType<Border>().Single(b => b.Name == "PART_FieldCell");
            Border minus = Named(stepper, "PART_Down").GetVisualDescendants().OfType<Border>().Single(b => b.Name == "PART_Cell");
            Border plus = Named(stepper, "PART_Up").GetVisualDescendants().OfType<Border>().Single(b => b.Name == "PART_Cell");

            Assert.Equal(new Thickness(1, 1, 0, 1), field.BorderThickness);
            Assert.Equal(new Thickness(1, 1, 0, 1), minus.BorderThickness);
            Assert.Equal(new Thickness(1), plus.BorderThickness);
            Assert.Equal(new CornerRadius(6, 0, 0, 6), field.CornerRadius);
            Assert.Equal(new CornerRadius(0), minus.CornerRadius);
            Assert.Equal(new CornerRadius(0, 6, 6, 0), plus.CornerRadius);
            foreach (Border edge in new[] { field, minus, plus })
                Assert.Equal(strong.Color, Assert.IsAssignableFrom<ISolidColorBrush>(edge.BorderBrush).Color);
        }

        [AvaloniaTheory]
        [InlineData(Key.Up, 6)]
        [InlineData(Key.Down, 4)]
        public void Gnome_ArrowKeysStillStep(Key key, double expected) {
            using var rig = new Rig(UiChrome.Gnome);
            Stepper stepper = rig.Show();
            TextBox box = stepper.GetVisualDescendants().OfType<TextBox>().Single(b => b.Name == "PART_ValueBox");

            rig.Fixture.StateOf(box).KeyDown(key);

            Assert.Equal(expected, stepper.Value);
        }

        [AvaloniaFact]
        public void Gnome_ButtonsStep() {
            using var rig = new Rig(UiChrome.Gnome);
            Stepper stepper = rig.Show();

            Named(stepper, "PART_Up").RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            Assert.Equal(6, stepper.Value);
            Named(stepper, "PART_Down").RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            Named(stepper, "PART_Down").RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            Assert.Equal(4, stepper.Value);
        }

        [AvaloniaFact]
        public void Gnome_EmptyStepper_KeepsItsWidthAndItsUnit() {
            using var rig = new Rig(UiChrome.Gnome);
            Stepper filled = rig.Show(s => { s.IsClearable = true; s.Unit = "/s"; s.Placeholder = "—"; });
            double width = filled.Bounds.Width;
            Stepper empty = rig.Show(s => { s.IsClearable = true; s.Unit = "/s"; s.Placeholder = "—"; s.IsEmpty = true; });

            Assert.Equal(width, empty.Bounds.Width, 0.5);
            TextBlock unit = empty.GetVisualDescendants().OfType<TextBlock>().Single(t => t.Name == "PART_Unit");
            Assert.True(unit.IsVisible);
            Assert.Equal("/s", unit.Text);
        }

        [AvaloniaFact]
        public void Kde_IsUnchangedFromMac() {
            double mac = MacTotal();
            using var rig = new Rig(UiChrome.Kde);
            Stepper stepper = rig.Show();

            Assert.Equal(mac, stepper.Bounds.Width, 0.5);
            Assert.Equal(15, Named(stepper, "PART_Up").Bounds.Width, 0.5);
        }

        [AvaloniaFact]
        public void Gnome_ButtonsAreNamedForAutomation_WithTheFieldsLabelWhenItHasOne() {
            using var rig = new Rig(UiChrome.Gnome);
            Stepper stepper = rig.Show();

            Assert.Equal("Decrease", AutomationProperties.GetName(Named(stepper, "PART_Down")));
            Assert.Equal("Increase", AutomationProperties.GetName(Named(stepper, "PART_Up")));

            AutomationProperties.SetName(stepper, "Rate");
            Dispatcher.UIThread.RunJobs();

            Assert.Equal("Decrease Rate", AutomationProperties.GetName(Named(stepper, "PART_Down")));
            Assert.Equal("Increase Rate", AutomationProperties.GetName(Named(stepper, "PART_Up")));
        }

        [AvaloniaFact]
        public void Kde_ArrowsStayUnnamed() {
            using var rig = new Rig(UiChrome.Kde);
            Stepper stepper = rig.Show();
            AutomationProperties.SetName(stepper, "Rate");
            Dispatcher.UIThread.RunJobs();

            Assert.True(string.IsNullOrEmpty(AutomationProperties.GetName(Named(stepper, "PART_Up"))));
        }
    }
}
