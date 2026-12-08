using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Chrome;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Foreman.Kit.Composites;
using Foreman.Kit.Platform.Linux;
using Foreman.Kit.Tests.support;
using System;
using System.Linq;
using Xunit;

namespace Foreman.Kit.Tests.Composites {
    public class WindowButtonsTests {
        private sealed class Rig : IDisposable {
            private readonly KitFixture fixture = new();
            private readonly LinuxTokenScope tokens = new();

            public Rig(params WindowButtonKind[] kinds) {
                Buttons = new WindowButtons {
                    Theme = (Avalonia.Styling.ControlTheme)Application.Current!.FindResource("Kit.WindowButtons")!,
                    Buttons = kinds,
                    HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Left,
                    VerticalAlignment = Avalonia.Layout.VerticalAlignment.Top,
                };
                fixture.Window.Content = Buttons;
                Dispatcher.UIThread.RunJobs();
            }

            public Window Window => fixture.Window;
            public WindowButtons Buttons { get; }
            public KitFixture Fixture => fixture;
            public Button Button(string name) => Buttons.GetVisualDescendants().OfType<Button>().Single(b => b.Name == name);

            public void Dispose() {
                tokens.Dispose();
                fixture.Dispose();
            }
        }

        [AvaloniaFact]
        public void TheButtonsAreNotTabStops() {
            using var rig = new Rig(WindowButtonKind.Minimize, WindowButtonKind.Maximize, WindowButtonKind.Close);

            Assert.All(rig.Buttons.GetVisualDescendants().OfType<Button>(), b => Assert.False(b.Focusable));
        }

        private static Color ColorOf(IBrush? brush) => ((ISolidColorBrush)brush!).Color;

        [AvaloniaTheory]
        [InlineData(1, 36)]
        [InlineData(2, 72)]
        [InlineData(3, 108)]
        public void AreaWidthIsPaddingPlusButtonsPlusGaps(int count, double width) {
            using var rig = new Rig([.. new[] { WindowButtonKind.Close, WindowButtonKind.Minimize, WindowButtonKind.Maximize }.Take(count)]);
            Assert.Equal(width, rig.Buttons.Bounds.Width);
        }

        [AvaloniaFact]
        public void EachButtonIsA24Circle() {
            using var rig = new Rig(WindowButtonKind.Minimize, WindowButtonKind.Maximize, WindowButtonKind.Close);
            foreach (Button button in rig.Buttons.GetVisualDescendants().OfType<Button>()) {
                Assert.Equal(24, button.Bounds.Width);
                Assert.Equal(24, button.Bounds.Height);
                Assert.Equal(new CornerRadius(12), button.GetVisualDescendants().OfType<Border>().First().CornerRadius);
            }
        }

        [AvaloniaFact]
        public void ButtonsStayAtTheirSizeWhenTheUiScaleChanges() {
            using var rig = new Rig(WindowButtonKind.Close);
            Foreman.Kit.Appearance.ScaleContract.Apply(2.0);
            Dispatcher.UIThread.RunJobs();
            Assert.Equal(24, rig.Button("PART_Close").Bounds.Width);
            Assert.Equal(36, rig.Buttons.Bounds.Width);
        }

        private static Avalonia.Controls.Shapes.Path PathNamed(Button button, string name) =>
            button.GetVisualDescendants().OfType<Avalonia.Controls.Shapes.Path>().Single(p => p.Name == name);

        [AvaloniaFact]
        public void CloseHoldsTheClearDiscWithItsKnockoutInA12Box() {
            using var rig = new Rig(WindowButtonKind.Close);
            Button close = rig.Button("PART_Close");
            Viewbox box = close.GetVisualDescendants().OfType<Viewbox>().Single();
            Assert.Equal((12, 12), (box.Width, box.Height));
            Assert.Equal(Application.Current!.FindResource("Kit.Glyph.Clear.12"), PathNamed(close, "PART_Glyph").Data);
            Assert.Equal(Application.Current!.FindResource("Kit.Glyph.Clear.Knockout.12"), PathNamed(close, "PART_Knockout").Data);
            Assert.Equal(ColorOf(rig.Fixture.Brush("Foreman.Color.Text")), ColorOf(PathNamed(close, "PART_Glyph").Fill));
        }

        [AvaloniaFact]
        public void MinimizeUsesTheMinusGlyph() {
            using var rig = new Rig(WindowButtonKind.Minimize);
            Assert.Equal(Application.Current!.FindResource("Kit.Glyph.Minus.12"), PathNamed(rig.Button("PART_Minimize"), "PART_Glyph").Data);
        }

        [AvaloniaFact]
        public void MaximizeDrawsTheTwentyGridGlyphIntoTheTwelveBoxAtScaleSixTenths() {
            using var rig = new Rig(WindowButtonKind.Maximize);
            Button maximize = rig.Button("PART_Maximize");
            Avalonia.Controls.Shapes.Path path = PathNamed(maximize, "PART_Glyph");
            Assert.Equal(Application.Current!.FindResource("Kit.Glyph.Window.Maximize.20"), path.Data);
            Viewbox box = maximize.GetVisualDescendants().OfType<Viewbox>().Single();
            Assert.Equal((12, 12), (box.Width, box.Height));
            Assert.Equal(0.6, box.Bounds.Width / ((Panel)path.Parent!).Bounds.Width);
            Assert.Equal(ColorOf(rig.Fixture.Brush("Foreman.Color.Text")), ColorOf(path.Stroke));
        }

        [AvaloniaFact]
        public void MaximizeSwitchesToRestoreWhileTheWindowIsMaximized() {
            using var rig = new Rig(WindowButtonKind.Maximize);
            Button maximize = rig.Button("PART_Maximize");
            Assert.Equal("Maximize", AutomationProperties.GetName(maximize));
            Assert.Equal("Maximize", ToolTip.GetTip(maximize));
            Assert.True(PathNamed(maximize, "PART_Glyph").IsVisible);

            rig.Window.WindowState = WindowState.Maximized;
            Dispatcher.UIThread.RunJobs();

            Assert.Equal("Restore", AutomationProperties.GetName(maximize));
            Assert.Equal("Restore", ToolTip.GetTip(maximize));
            Assert.False(PathNamed(maximize, "PART_Glyph").IsVisible);
            Assert.True(PathNamed(maximize, "PART_RestoreGlyph").IsVisible);
            Assert.Equal(Application.Current!.FindResource("Kit.Glyph.Window.Restore.20"), PathNamed(maximize, "PART_RestoreGlyph").Data);
        }

        [AvaloniaFact]
        public void FillIsGreyAtRestAndDarkensOnHoverAndPress() {
            using var rig = new Rig(WindowButtonKind.Close);
            Button close = rig.Button("PART_Close");
            Border fill = close.GetVisualDescendants().OfType<Border>().First();
            Assert.Equal(Color.FromArgb(41, 127, 127, 127), ColorOf(fill.Background));

            rig.Fixture.StateOf(close).Hover();
            Assert.Equal(Color.FromArgb(61, 127, 127, 127), ColorOf(fill.Background));

            rig.Fixture.StateOf(close).Press();
            Assert.Equal(Color.FromArgb(82, 127, 127, 127), ColorOf(fill.Background));
        }

        [AvaloniaFact]
        public void RolesTooltipsAndNames() {
            using var rig = new Rig(WindowButtonKind.Close, WindowButtonKind.Minimize, WindowButtonKind.Maximize);
            (string Part, WindowDecorationsElementRole Role, string Name)[] expected = [
                ("PART_Close", WindowDecorationsElementRole.CloseButton, "Close"),
                ("PART_Minimize", WindowDecorationsElementRole.MinimizeButton, "Minimize"),
                ("PART_Maximize", WindowDecorationsElementRole.MaximizeButton, "Maximize"),
            ];
            foreach (var (part, role, name) in expected) {
                Button button = rig.Button(part);
                Assert.Equal(role, WindowDecorationProperties.GetElementRole(button));
                Assert.Equal(name, AutomationProperties.GetName(button));
                Assert.Equal(name, ToolTip.GetTip(button));
            }
        }

        [AvaloniaFact]
        public void ButtonsAppearInTheGivenOrder() {
            using var rig = new Rig(WindowButtonKind.Minimize, WindowButtonKind.Maximize, WindowButtonKind.Close);
            Assert.Equal(["PART_Minimize", "PART_Maximize", "PART_Close"], rig.Buttons.GetVisualDescendants().OfType<Button>().Select(b => b.Name));
        }

        [AvaloniaFact]
        public void ClickingCloseClosesTheWindow() {
            using var rig = new Rig(WindowButtonKind.Close);
            bool closed = false;
            rig.Window.Closed += (_, _) => closed = true;

            rig.Fixture.StateOf(rig.Button("PART_Close")).Click();

            Assert.True(closed);
        }

        [AvaloniaFact]
        public void ClickingMaximizeTogglesTheWindowState() {
            using var rig = new Rig(WindowButtonKind.Maximize);
            Button maximize = rig.Button("PART_Maximize");

            rig.Fixture.StateOf(maximize).Click();
            Assert.Equal(WindowState.Maximized, rig.Window.WindowState);

            rig.Fixture.StateOf(maximize).Click();
            Assert.Equal(WindowState.Normal, rig.Window.WindowState);
        }

        [AvaloniaFact]
        public void ClickingMinimizeMinimizesTheWindow() {
            using var rig = new Rig(WindowButtonKind.Minimize);
            rig.Fixture.StateOf(rig.Button("PART_Minimize")).Click();
            Assert.Equal(WindowState.Minimized, rig.Window.WindowState);
        }
    }
}
