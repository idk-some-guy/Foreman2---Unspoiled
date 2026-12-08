using Avalonia;
using Avalonia.Animation;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Foreman.Kit.Appearance;
using Foreman.Kit.Composites;
using Foreman.Kit.Platform;
using Foreman.Kit.Tests.support;
using System;
using System.Linq;
using Xunit;

namespace Foreman.Kit.Tests.Composites {
    public sealed class SheetFrameLinuxTests {
        private sealed class Rig : IDisposable {
            private readonly KitFixture fixture = new();
            private readonly LinuxTokenScope tokens = new();
            private readonly IDisposable chrome;

            public Rig(UiChrome chromeKind = UiChrome.Kde) {
                chrome = Chrome.UseOverride(chromeKind, hostIsMac: false);
                ChromeClasses.Apply(fixture.Window);
                fixture.Window.Width = 900;
                fixture.Window.Height = 600;
            }

            public KitFixture Fixture => fixture;
            public Window Window => fixture.Window;

            public static SheetFrame Frame(SheetWidthClass width = SheetWidthClass.Standard, double topInset = 0, object? content = null, ButtonRow? buttons = null) {
                Application.Current!.TryGetResource("Kit.SheetFrame", null, out object? theme);
                return new SheetFrame {
                    Theme = (ControlTheme)theme!,
                    Title = "Export an image",
                    WidthClass = width,
                    TopInset = topInset,
                    Content = content ?? new TextBox(),
                    Buttons = buttons ?? Row(),
                };
            }

            public SheetFrame Show(SheetFrame sheet, bool open = true) {
                Window.Content = sheet;
                Dispatcher.UIThread.RunJobs();
                sheet.IsOpen = open;
                Dispatcher.UIThread.RunJobs();
                return sheet;
            }

            public void Dispose() {
                Motion.ReduceMotion = false;
                chrome.Dispose();
                tokens.Dispose();
                fixture.Dispose();
            }
        }

        private static Button Btn(string text, ButtonRowRole role) {
            Application.Current!.TryGetResource("Kit.Button", null, out object? theme);
            var button = new Button { Theme = (ControlTheme)theme!, Content = text };
            ButtonRow.SetRole(button, role);
            return button;
        }

        private static ButtonRow Row() {
            Application.Current!.TryGetResource("Kit.ButtonRow", null, out object? theme);
            var row = new ButtonRow { Theme = (ControlTheme)theme! };
            row.Items.Add(Btn("Cancel", ButtonRowRole.Cancel));
            row.Items.Add(Btn("Save", ButtonRowRole.Default));
            return row;
        }

        private static Border Panel(SheetFrame sheet) => sheet.GetVisualDescendants().OfType<Border>().Single(b => b.Name == "PART_Panel");

        private static void AssertNear(double expected, double actual) => Assert.InRange(actual, expected - 1, expected + 1);

        private static double ScaleOf(Border panel) => panel.RenderTransform is ITransform transform ? transform.Value.M11 : 1;

        private static TimeSpan DurationOf(ITransition transition) => transition switch {
            DoubleTransition d => d.Duration,
            TransformOperationsTransition t => t.Duration,
            _ => throw new InvalidOperationException(transition.GetType().Name),
        };

        [AvaloniaFact]
        public void TheCardIsCentredInTheContentArea() {
            using var rig = new Rig();
            SheetFrame sheet = rig.Show(Rig.Frame(topInset: 40));
            Border panel = Panel(sheet);
            Point centre = panel.TranslatePoint(new Point(panel.Bounds.Width / 2, panel.Bounds.Height / 2), sheet)!.Value;
            AssertNear(450, centre.X);
            AssertNear(40 + (600 - 40) / 2.0, centre.Y);
        }

        [AvaloniaFact]
        public void TheCardHasFourRoundedCornersAndAFullBorder() {
            using var rig = new Rig();
            Border panel = Panel(rig.Show(Rig.Frame()));
            Assert.Equal(new CornerRadius(10), panel.CornerRadius);
            Assert.Equal(new Thickness(1), panel.BorderThickness);
            Assert.Equal(rig.Fixture.Brush("Foreman.Color.BorderStrong").ToString(), panel.BorderBrush!.ToString());
            Application.Current!.TryGetResource("Foreman.Shadow.Sheet", Application.Current.ActualThemeVariant, out object? shadow);
            Assert.Equal((BoxShadows)shadow!, panel.BoxShadow);
        }

        [AvaloniaTheory]
        [InlineData(SheetWidthClass.Alert, 300)]
        [InlineData(SheetWidthClass.Standard, 360)]
        [InlineData(SheetWidthClass.Wide, 460)]
        public void WidthsAreScaled(SheetWidthClass width, double expected) {
            using var rig = new Rig();
            SheetFrame sheet = rig.Show(Rig.Frame(width));
            Assert.Equal(expected, Panel(sheet).Width);
            ScaleContract.Apply(1.5);
            Dispatcher.UIThread.RunJobs();
            Assert.Equal(expected * 1.5, Panel(sheet).Width);
        }

        [AvaloniaFact]
        public void OpeningScalesFromNinetySevenPercentAndFadesInOverTwoHundredMilliseconds() {
            using var rig = new Rig();
            SheetFrame sheet = rig.Show(Rig.Frame(), open: false);
            Border panel = Panel(sheet);
            Assert.Equal(0.97, ScaleOf(panel), 3);
            Assert.Equal(0, panel.Opacity);
            Assert.Equal(new RelativePoint(0.5, 0.5, RelativeUnit.Relative), panel.RenderTransformOrigin);

            sheet.IsOpen = true;
            Assert.NotEmpty(panel.Transitions!);
            Assert.All(panel.Transitions!, t => Assert.Equal(TimeSpan.FromMilliseconds(200), DurationOf(t)));
            AnimationClock.Settle();
            Assert.Equal(1, ScaleOf(panel), 3);
            Assert.Equal(1, panel.Opacity);
        }

        [AvaloniaFact]
        public void ClosingScalesBackAndFadesOutOverOneHundredFiftyMilliseconds() {
            using var rig = new Rig();
            SheetFrame sheet = rig.Show(Rig.Frame());
            Border panel = Panel(sheet);
            sheet.IsOpen = false;
            Assert.All(panel.Transitions!, t => Assert.Equal(TimeSpan.FromMilliseconds(150), DurationOf(t)));
            AnimationClock.Settle();
            Assert.Equal(0.97, ScaleOf(panel), 3);
            Assert.Equal(0, panel.Opacity);
        }

        [AvaloniaFact]
        public void ReduceMotionFadesOnly() {
            using var rig = new Rig();
            Motion.ReduceMotion = true;
            SheetFrame sheet = rig.Show(Rig.Frame(), open: false);
            Border panel = Panel(sheet);
            sheet.IsOpen = true;
            Assert.Equal(1, ScaleOf(panel), 3);
            DoubleTransition fade = Assert.IsType<DoubleTransition>(Assert.Single(panel.Transitions!));
            Assert.Equal(Visual.OpacityProperty, fade.Property);
            sheet.IsOpen = false;
            Assert.Equal(1, ScaleOf(panel), 3);
        }

        [AvaloniaFact]
        public void TabStaysTrappedAndFocusReturnsOnClose() {
            using var rig = new Rig();
            var behind = new Button { Content = "Behind" };
            var field = new TextBox();
            ButtonRow row = Row();
            SheetFrame sheet = Rig.Frame(content: field, buttons: row);
            rig.Window.Content = new Grid { Children = { behind, sheet } };
            Dispatcher.UIThread.RunJobs();
            behind.Focus();
            sheet.IsOpen = true;
            Dispatcher.UIThread.RunJobs();
            Assert.True(field.IsFocused);

            Button last = row.Items.OfType<Button>().Last();
            last.Focus(NavigationMethod.Tab);
            rig.Fixture.StateOf(last).KeyDown(Key.Tab);
            Assert.True(field.IsFocused);

            sheet.IsOpen = false;
            Dispatcher.UIThread.RunJobs();
            Assert.True(behind.IsFocused);
        }

        [AvaloniaFact]
        public void CtrlPeriodCancelsAndCtrlBackspaceDoesNotConfirm() {
            using var rig = new Rig();
            Application.Current!.TryGetResource("Kit.ButtonRow", null, out object? rowTheme);
            var row = new ButtonRow { Theme = (ControlTheme)rowTheme! };
            Button discard = Btn("Delete", ButtonRowRole.Destructive);
            row.Items.Add(discard);
            row.Items.Add(Btn("Cancel", ButtonRowRole.Cancel));
            var field = new TextBox();
            SheetFrame sheet = rig.Show(Rig.Frame(content: field, buttons: row));
            int cancelled = 0, discards = 0;
            sheet.Cancelled += (_, _) => cancelled++;
            discard.Click += (_, _) => discards++;
            field.Focus();
            Dispatcher.UIThread.RunJobs();

            rig.Fixture.StateOf(field).KeyDown(Key.Back, KeyModifiers.Control);
            Assert.Equal(0, discards);
            rig.Fixture.StateOf(field).KeyDown(Key.OemPeriod, KeyModifiers.Control);
            Assert.Equal(1, cancelled);
        }

        [AvaloniaFact]
        public void AGnomeSheetWithADestructiveVerbStartsFocusOnCancel() {
            using var rig = new Rig(UiChrome.Gnome);
            Application.Current!.TryGetResource("Kit.ButtonRow", null, out object? rowTheme);
            var row = new ButtonRow { Theme = (ControlTheme)rowTheme! };
            row.Items.Add(Btn("Delete", ButtonRowRole.Destructive));
            Button cancel = Btn("Cancel", ButtonRowRole.Cancel);
            row.Items.Add(cancel);
            rig.Show(Rig.Frame(content: new TextBlock { Text = "Sure?" }, buttons: row));
            Assert.True(cancel.IsFocused);
        }
    }
}
