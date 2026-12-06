using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Chrome;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Foreman.Kit.Appearance;
using Foreman.Kit.Composites;
using Foreman.Kit.Platform.Linux;
using Foreman.Kit.Tests.support;
using System;
using System.Linq;
using Xunit;

namespace Foreman.Kit.Tests.Composites {
    public class HeaderBarTests {
        private sealed class Rig : IDisposable {
            private readonly KitFixture fixture = new();
            private readonly LinuxTokenScope tokens = new();

            public Rig(Action<HeaderBar>? configure = null) {
                Bar = new HeaderBar {
                    Theme = (Avalonia.Styling.ControlTheme)Application.Current!.FindResource("Kit.HeaderBar")!,
                    VerticalAlignment = Avalonia.Layout.VerticalAlignment.Top,
                };
                configure?.Invoke(Bar);
                fixture.Window.Content = Bar;
                Dispatcher.UIThread.RunJobs();
            }

            public Window Window => fixture.Window;
            public KitFixture Fixture => fixture;
            public HeaderBar Bar { get; }
            public T Part<T>(string name) where T : Visual => Bar.GetVisualDescendants().OfType<T>().Single(v => (v as StyledElement)?.Name == name);
            public double CentreX(Visual visual) => visual.TranslatePoint(new Point(visual.Bounds.Width / 2, 0), Window)!.Value.X;

            public void Dispose() {
                tokens.Dispose();
                fixture.Dispose();
            }
        }

        private static void AssertNear(double expected, double actual) => Assert.InRange(actual, expected - 1, expected + 1);

        private static Color ColorOf(IBrush? brush) => ((ISolidColorBrush)brush!).Color;

        [AvaloniaFact]
        public void MainIs52HighAndSecondaryIs46() {
            using var rig = new Rig();
            Assert.Equal(52, rig.Bar.Bounds.Height);
            rig.Bar.Kind = HeaderBarKind.Secondary;
            Dispatcher.UIThread.RunJobs();
            Assert.Equal(46, rig.Bar.Bounds.Height);
        }

        [AvaloniaFact]
        public void HeightFollowsTheUiScale() {
            using var rig = new Rig();
            ScaleContract.Apply(1.5);
            Dispatcher.UIThread.RunJobs();
            Assert.Equal(78, rig.Bar.Bounds.Height);
            rig.Bar.Kind = HeaderBarKind.Secondary;
            Dispatcher.UIThread.RunJobs();
            Assert.Equal(69, rig.Bar.Bounds.Height);
        }

        [AvaloniaFact]
        public void BackgroundIsTheTitlebarMaterialWithABottomHairline() {
            using var rig = new Rig();
            Border root = rig.Part<Border>("PART_Root");
            Assert.Equal(ColorOf(rig.Fixture.Brush("Foreman.Color.TitlebarMaterial")), ColorOf(root.Background));
            Assert.Equal(new Thickness(0, 0, 0, 1), root.BorderThickness);
            Assert.Equal(ColorOf(rig.Fixture.Brush("Foreman.Color.Border")), ColorOf(root.BorderBrush));
        }

        [AvaloniaFact]
        public void TitleIsHeadlineAndCentred() {
            using var rig = new Rig(b => b.Title = "Add to Graph");
            TextBlock title = rig.Part<TextBlock>("PART_Title");
            Assert.Equal("Add to Graph", title.Text);
            Assert.Equal(13, title.FontSize);
            Assert.Equal(FontWeight.SemiBold, title.FontWeight);
            AssertNear(rig.Window.Bounds.Width / 2, rig.CentreX(title));
        }

        [AvaloniaFact]
        public void SubtitleSitsUnderTheTitleInCaptionSecondary() {
            using var rig = new Rig(b => { b.Title = "Megabase"; b.Subtitle = "Edited"; });
            TextBlock subtitle = rig.Part<TextBlock>("PART_Subtitle");
            Assert.True(subtitle.IsVisible);
            Assert.Equal(11, subtitle.FontSize);
            Assert.Equal(ColorOf(rig.Fixture.Brush("Foreman.Color.TextSecondary")), ColorOf(subtitle.Foreground));
            Assert.True(subtitle.Bounds.Top >= rig.Part<TextBlock>("PART_Title").Bounds.Bottom - 1);
        }

        [AvaloniaFact]
        public void SubtitleIsHiddenWhenEmpty() {
            using var rig = new Rig(b => b.Title = "Megabase");
            Assert.False(rig.Part<TextBlock>("PART_Subtitle").IsVisible);
        }

        [AvaloniaFact]
        public void EmptySpaceIsTheTitleBarRole() {
            using var rig = new Rig();
            Assert.Equal(WindowDecorationsElementRole.TitleBar, WindowDecorationProperties.GetElementRole(rig.Part<Border>("PART_Root")));
            Assert.Equal(WindowDecorationsElementRole.TitleBar, WindowDecorationProperties.GetElementRole(rig.Part<Grid>("PART_Content")));
        }

        private static void DoubleClick(Window window, Point point) {
            window.MouseDown(point, MouseButton.Left, RawInputModifiers.None);
            window.MouseUp(point, MouseButton.Left, RawInputModifiers.None);
            window.MouseDown(point, MouseButton.Left, RawInputModifiers.None);
            window.MouseUp(point, MouseButton.Left, RawInputModifiers.None);
        }

        [AvaloniaFact]
        public void DoubleClickMaximizes() {
            using var rig = new Rig();
            DoubleClick(rig.Window, new Point(200, 20));
            Assert.Equal(WindowState.Maximized, rig.Window.WindowState);
        }

        [AvaloniaFact]
        public void DoubleClickRestoresAMaximizedWindow() {
            using var rig = new Rig();
            rig.Window.WindowState = WindowState.Maximized;
            Dispatcher.UIThread.RunJobs();
            DoubleClick(rig.Window, new Point(200, 20));
            Assert.Equal(WindowState.Normal, rig.Window.WindowState);
        }

        [AvaloniaFact]
        public void ButtonsFollowTheLayout() {
            using var rig = new Rig(b => b.Layout = ButtonLayout.Parse("close:minimize,maximize"));
            WindowButtons leading = rig.Part<WindowButtons>("PART_Leading");
            WindowButtons trailing = rig.Part<WindowButtons>("PART_Trailing");
            Assert.True(leading.IsVisible);
            Assert.Equal([WindowButtonKind.Close], leading.Buttons);
            Assert.Equal([WindowButtonKind.Minimize, WindowButtonKind.Maximize], trailing.Buttons);
            Assert.Equal(rig.Window.Bounds.Width, trailing.TranslatePoint(new Point(trailing.Bounds.Width, 0), rig.Window)!.Value.X);
            Assert.Equal(0, leading.TranslatePoint(new Point(0, 0), rig.Window)!.Value.X);
        }

        [AvaloniaFact]
        public void FallbackLayoutShowsCloseAtTheEndOnly() {
            using var rig = new Rig();
            Assert.False(rig.Part<WindowButtons>("PART_Leading").IsVisible);
            Assert.True(rig.Part<WindowButtons>("PART_Trailing").IsVisible);
        }

        [AvaloniaFact]
        public void NoWindowButtonsWhenDisabled() {
            using var rig = new Rig(b => { b.Layout = ButtonLayout.Parse("close:minimize,maximize"); b.ShowWindowButtons = false; });
            Assert.False(rig.Part<WindowButtons>("PART_Leading").IsVisible);
            Assert.False(rig.Part<WindowButtons>("PART_Trailing").IsVisible);
        }

        [AvaloniaFact]
        public void StartCenterAndEndContentAreHosted() {
            using var rig = new Rig(b => {
                b.StartContent = new Border { Name = "Start", Width = 40, Height = 20 };
                b.CenterContent = new Border { Name = "Center", Height = 20 };
                b.EndContent = new Border { Name = "End", Width = 30, Height = 20 };
            });
            double start = rig.Part<Border>("Start").TranslatePoint(default, rig.Window)!.Value.X;
            double center = rig.Part<Border>("Center").TranslatePoint(default, rig.Window)!.Value.X;
            double end = rig.Part<Border>("End").TranslatePoint(default, rig.Window)!.Value.X;
            Assert.True(start < center && center < end);
            Assert.True(rig.Part<Border>("Center").Bounds.Width > 100);
        }

        [AvaloniaFact]
        public void SplitModeDrawsASidebarPartWithItsOwnTitle() {
            using var rig = new Rig(b => {
                b.Kind = HeaderBarKind.Secondary;
                b.SidebarWidth = 168;
                b.SidebarTitle = "Preferences";
                b.Title = "Presets";
                b.Layout = ButtonLayout.Parse(":close");
            });
            Border sidebar = rig.Part<Border>("PART_Sidebar");
            Assert.True(sidebar.IsVisible);
            Assert.Equal(168, sidebar.Bounds.Width);
            Assert.Equal(new Thickness(0, 0, 1, 0), sidebar.BorderThickness);
            Assert.Equal(ColorOf(rig.Fixture.Brush("Foreman.Color.SidebarBackground")), ColorOf(sidebar.Background));
            Assert.Equal(ColorOf(rig.Fixture.Brush("Foreman.Color.Border")), ColorOf(sidebar.BorderBrush));

            TextBlock sidebarTitle = rig.Part<TextBlock>("PART_SidebarTitle");
            Assert.Equal("Preferences", sidebarTitle.Text);
            AssertNear(168d / 2, rig.CentreX(sidebarTitle));

            TextBlock title = rig.Part<TextBlock>("PART_Title");
            AssertNear(168 + ((rig.Window.Bounds.Width - 168) / 2), rig.CentreX(title));
        }

        [AvaloniaFact]
        public void SplitModeKeepsTheCloseButtonAtTheEndOfTheContentPart() {
            using var rig = new Rig(b => {
                b.Kind = HeaderBarKind.Secondary;
                b.SidebarWidth = 168;
                b.Title = "Presets";
                b.Layout = ButtonLayout.Parse(":close");
            });
            WindowButtons trailing = rig.Part<WindowButtons>("PART_Trailing");
            Assert.Equal(rig.Window.Bounds.Width, trailing.TranslatePoint(new Point(trailing.Bounds.Width, 0), rig.Window)!.Value.X);
            Assert.True(trailing.TranslatePoint(default, rig.Window)!.Value.X > 168);
        }

        [AvaloniaFact]
        public void ZeroSidebarWidthHasNoSidebarPart() {
            using var rig = new Rig(b => b.Title = "Presets");
            Assert.False(rig.Part<Border>("PART_Sidebar").IsVisible);
            Assert.Equal(0, rig.Part<Border>("PART_Sidebar").Bounds.Width);
            AssertNear(rig.Window.Bounds.Width / 2, rig.CentreX(rig.Part<TextBlock>("PART_Title")));
        }
    }
}
