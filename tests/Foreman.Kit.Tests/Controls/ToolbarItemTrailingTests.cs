using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Foreman.Kit.Controls;
using Foreman.Kit.Composites;
using Foreman.Kit.Tests.support;
using System.Linq;
using System.Windows.Input;
using Xunit;

namespace Foreman.Kit.Tests.Controls {
    public sealed class ToolbarItemTrailingTests {
        private sealed class CountingCommand : ICommand {
            public int Executed { get; private set; }
            public event System.EventHandler? CanExecuteChanged { add { } remove { } }
            public bool CanExecute(object? parameter) => true;
            public void Execute(object? parameter) => Executed++;
        }

        private static ToolbarItem Themed(string label) => new() {
            Theme = (Avalonia.Styling.ControlTheme)Application.Current!.FindResource("Kit.ToolbarItem")!,
            Glyph = (Geometry)Application.Current!.FindResource("Kit.Glyph.Recipe.17")!,
            Label = label,
            HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Left,
            VerticalAlignment = Avalonia.Layout.VerticalAlignment.Top,
        };

        private static Button Segment(ToolbarItem item) => item.GetVisualDescendants().OfType<Button>().Single(b => b.Name == "PART_Trailing");

        [AvaloniaFact]
        public void WithoutATrailingWidthThereIsNoSegment() {
            using var fixture = new KitFixture();
            ToolbarItem item = Themed("Open");
            fixture.Window.Content = item;
            Dispatcher.UIThread.RunJobs();

            Assert.False(Segment(item).IsVisible);
            Assert.True(item.Bounds.Width >= 44);
        }

        [AvaloniaFact]
        public void ATrailingWidthAddsASegmentBesideTheFullWidthMainPart() {
            using var fixture = new KitFixture();
            ToolbarItem plain = Themed("Open");
            fixture.Window.Content = plain;
            Dispatcher.UIThread.RunJobs();
            double plainWidth = plain.Bounds.Width;
            ToolbarItem item = Themed("Open");
            item.TrailingWidth = 14;
            item.TrailingName = "Recent graphs";
            fixture.Window.Content = item;
            Dispatcher.UIThread.RunJobs();

            Button segment = Segment(item);
            Assert.True(segment.IsVisible);
            Assert.Equal(14, segment.Bounds.Width);
            Assert.Equal(plainWidth + 14, item.Bounds.Width);
            Assert.Equal("Recent graphs", AutomationProperties.GetName(segment));
            Border main = item.GetVisualDescendants().OfType<Border>().First();
            Assert.Equal(plainWidth, main.Bounds.Width);
        }

        [AvaloniaFact]
        public void ClickingTheSegmentRaisesTrailingClickedAndLeavesTheCommandAlone() {
            using var fixture = new KitFixture();
            var command = new CountingCommand();
            ToolbarItem item = Themed("Open");
            item.TrailingWidth = 14;
            item.Command = command;
            fixture.Window.Content = item;
            Dispatcher.UIThread.RunJobs();
            int raised = 0;
            item.TrailingClicked += (_, _) => raised++;

            fixture.StateOf(Segment(item)).Click();

            Assert.Equal(1, raised);
            Assert.Equal(0, command.Executed);
        }

        [AvaloniaFact]
        public void ClickingTheMainPartRunsTheCommandOnly() {
            using var fixture = new KitFixture();
            var command = new CountingCommand();
            ToolbarItem item = Themed("Open");
            item.TrailingWidth = 14;
            item.Command = command;
            fixture.Window.Content = item;
            Dispatcher.UIThread.RunJobs();
            int raised = 0;
            item.TrailingClicked += (_, _) => raised++;

            fixture.StateOf(item).Hover();
            var main = new Point(10, item.Bounds.Height / 2);
            fixture.Window.MouseDown(item.TranslatePoint(main, fixture.Window)!.Value, Avalonia.Input.MouseButton.Left, Avalonia.Input.RawInputModifiers.None);
            fixture.Window.MouseUp(item.TranslatePoint(main, fixture.Window)!.Value, Avalonia.Input.MouseButton.Left, Avalonia.Input.RawInputModifiers.None);

            Assert.Equal(0, raised);
            Assert.Equal(1, command.Executed);
        }

        [AvaloniaFact]
        public void TheRowPanelCountsTheSegmentInTheItemWidths() {
            using var fixture = new KitFixture();
            ToolbarItem plain = Themed("Open");
            ToolbarItem split = Themed("Open");
            split.TrailingWidth = 14;
            var row = new ToolbarRow { Theme = (Avalonia.Styling.ControlTheme)Application.Current!.FindResource("Kit.ToolbarRow")! };
            row.Groups.Add(new ToolbarGroup { Role = ToolbarGroupRole.Document, Items = [plain, split] });
            fixture.Window.Content = row;
            Dispatcher.UIThread.RunJobs();
            ToolbarRowPanel panel = row.GetVisualDescendants().OfType<ToolbarRowPanel>().Single();

            Assert.Equal(panel.LabeledWidthOf(plain) + 14, panel.LabeledWidthOf(split));
            Assert.Equal(panel.IconOnlyWidthOf(plain) + 14, panel.IconOnlyWidthOf(split));
        }
    }
}
