using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Layout;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Foreman.Kit.Composites;
using Foreman.Kit.Controls;
using Foreman.Kit.Platform;
using Foreman.Kit.Tests.support;
using System;
using System.Linq;
using Xunit;

namespace Foreman.Kit.Tests.Composites {
    public sealed class WrappedRowGnomeTests {
        private sealed class Rig : IDisposable {
            private readonly KitFixture fixture = new();
            private readonly LinuxTokenScope tokens = new();
            private readonly IDisposable? chrome;

            public Rig(UiChrome? chromeKind) {
                if (chromeKind is { } kind) {
                    chrome = Chrome.UseOverride(kind, hostIsMac: false);
                    ChromeClasses.Apply(fixture.Window);
                }
                fixture.Window.Width = 900;
                fixture.Window.Height = 400;
            }

            public (Segmented Mode, Stepper Stepper) Show(double width) {
                var mode = new Segmented { Theme = Theme("Kit.Segmented"), Items = { "Auto", "Fixed" } };
                mode.Classes.Add("mini");
                var stepper = new Stepper { Theme = Theme("Kit.Stepper"), Minimum = 1, Maximum = 999 };
                var panel = new WrapPanel { Orientation = Orientation.Horizontal, ItemSpacing = 7, LineSpacing = 4, Children = { mode, stepper } };
                var row = new FormRow { Theme = Theme("Kit.FormRow"), Label = "Per machine", LabelColumn = FormRowLabelColumn.Inspector, Content = panel };
                fixture.Window.Content = new StackPanel { Width = width, HorizontalAlignment = HorizontalAlignment.Left, Children = { row } };
                Dispatcher.UIThread.RunJobs();
                return (mode, stepper);
            }

            private static ControlTheme Theme(string key) {
                Application.Current!.TryGetResource(key, null, out object? theme);
                return (ControlTheme)theme!;
            }

            public Visual Root => fixture.Window.Content as Visual ?? fixture.Window;

            public void Dispose() {
                chrome?.Dispose();
                tokens.Dispose();
                fixture.Dispose();
            }
        }

        private static Point TopLeft(Rig rig, Control control) => control.TranslatePoint(new Point(0, 0), rig.Root)!.Value;

        [AvaloniaTheory]
        [InlineData(300)]
        [InlineData(400)]
        [InlineData(600)]
        public void Gnome_StepperSitsOnItsOwnLineUnderTheSegmentedControl(double width) {
            using var rig = new Rig(UiChrome.Gnome);
            var (mode, stepper) = rig.Show(width);

            Point modeAt = TopLeft(rig, mode);
            Point stepperAt = TopLeft(rig, stepper);
            Assert.Equal(modeAt.X, stepperAt.X, 0.5);
            Assert.Equal(modeAt.Y + mode.Bounds.Height + 6, stepperAt.Y, 0.5);
            Assert.Equal(new Size(84, 22), stepper.Bounds.Size);
            Assert.Equal(22, mode.Bounds.Height, 0.5);
            Assert.Equal(mode.Bounds.Height + 6 + stepper.Bounds.Height, ((Control)mode.Parent!).Bounds.Height, 0.5);
        }

        [AvaloniaTheory]
        [InlineData(400)]
        [InlineData(600)]
        public void Gnome_AutoMode_WithTheStepperHidden_LeavesJustTheSegmentedControl(double width) {
            using var rig = new Rig(UiChrome.Gnome);
            var (mode, stepper) = rig.Show(width);
            stepper.IsVisible = false;
            Dispatcher.UIThread.RunJobs();

            Assert.Equal(mode.Bounds.Height, ((Control)mode.Parent!).Bounds.Height, 0.5);
        }

        [AvaloniaTheory]
        [InlineData(UiChrome.Kde)]
        [InlineData(null)]
        public void KdeAndMac_StaySideBySideAtTheInspectorWidthAndWrapOnlyWhenNarrow(UiChrome? chrome) {
            using var rig = new Rig(chrome);
            var (mode, stepper) = rig.Show(400);
            Assert.Equal(TopLeft(rig, mode).Y, TopLeft(rig, stepper).Y, 0.5);

            using var narrowRig = new Rig(chrome);
            var (narrowMode, narrowStepper) = narrowRig.Show(250);
            Assert.True(TopLeft(narrowRig, narrowStepper).Y > TopLeft(narrowRig, narrowMode).Y);
        }

        [AvaloniaFact]
        public void Gnome_UnwrappingTheRowRestoresTheAppsLineSpacing() {
            using var rig = new Rig(UiChrome.Gnome);
            var (mode, _) = rig.Show(400);
            var panel = (WrapPanel)mode.Parent!;
            Assert.Equal(6, panel.LineSpacing);

            FormRowControlPanel column = panel.GetVisualAncestors().OfType<FormRowControlPanel>().First();
            column.WrapsSegmentedStepper = false;
            Dispatcher.UIThread.RunJobs();

            Assert.Equal(4, panel.LineSpacing);
        }
    }
}
