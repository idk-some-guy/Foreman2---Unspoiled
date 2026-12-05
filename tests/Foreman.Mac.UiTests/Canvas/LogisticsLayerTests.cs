using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Foreman.DataCaching;
using Foreman.Mac.Canvas;
using Foreman.Mac.Canvas.Elements;
using Foreman.Mac.Canvas.KitSkia;
using Foreman.Mac.Kit.Composites;
using Foreman.Mac.Services;
using Foreman.Mac.UiTests.support;
using Foreman.Models;
using Foreman.Models.Nodes;
using SkiaSharp;
using System;
using System.Drawing;
using System.Linq;
using Xunit;

namespace Foreman.Mac.UiTests.Canvas {
    public class LogisticsLayerTests {
        private static void OpenViewOptions(MainWindow window) {
            window.ViewModel.ToggleViewOptionsCommand.Execute(null);
            Dispatcher.UIThread.RunJobs();
        }

        private static MainWindow Window() {
            var window = new MainWindow();
            window.Show();
            window.Settings = new AppSettings();
            window.ApplyLoadedSettings();
            OpenViewOptions(window);
            return window;
        }

        private static CheckBox Checkbox(MainWindow window) =>
            window.GetVisualDescendants().OfType<CheckBox>().Single(c => c.Name == "ShowLogisticsCheckBox");

        private static NativeMenuItem MenuItem(MainWindow window) =>
            NativeMenu.GetMenu(window)!.Items.OfType<NativeMenuItem>().Single(i => i.Header == "View").Menu!.Items.OfType<NativeMenuItem>().Single(i => i.Header == "Show Logistics");

        [AvaloniaFact]
        public void Switch_SitsInTheGraphGroupBetweenIconViewAndPause() {
            MainWindow window = Window();

            var popover = window.GetVisualDescendants().OfType<PopoverFrame>().Single(p => p.Name == "ViewOptionsPopover");
            var groups = popover.GetVisualDescendants().OfType<FormGroup>().ToList();
            Assert.Equal(["Gridlines", "Graph"], groups.Select(g => g.Title));
            string[] graphRows = [.. groups[1].GetVisualDescendants().OfType<FormRow>().Select(r => r.Label!)];
            Assert.Equal(["Rate unit", "Display"], graphRows);
            string[] display = [.. groups[1].GetVisualDescendants().OfType<CheckBox>().Select(c => c.Name!)];
            Assert.Equal(["IconViewCheckBox", "ShowLogisticsCheckBox", "PauseUpdatesCheckbox"], display);
            Assert.Equal("Show logistics", Assert.IsType<string>(Checkbox(window).Content));
            Assert.True(Checkbox(window).IsChecked);
            Assert.True(window.GraphCanvas.Viewer.Context.ShowLogistics);
        }

        [AvaloniaFact]
        public void Switch_ViewMenuItemFollowsAndTogglesTheCheckboxWithOptCmdL() {
            MainWindow window = Window();
            NativeMenuItem item = MenuItem(window);

            Assert.Equal(MenuItemToggleType.CheckBox, item.ToggleType);
            Assert.True(item.IsChecked);
            Assert.Equal(new KeyGesture(Key.L, KeyModifiers.Meta | KeyModifiers.Alt), item.Gesture);
            string[] view = [.. NativeMenu.GetMenu(window)!.Items.OfType<NativeMenuItem>().Single(i => i.Header == "View").Menu!.Items.OfType<NativeMenuItem>().Select(i => i.Header!)];
            Assert.Equal(view.IndexOf("Icon View") + 1, view.IndexOf("Show Logistics"));

            item.Command!.Execute(null);
            Dispatcher.UIThread.RunJobs();

            Assert.False(Checkbox(window).IsChecked);
            Assert.False(item.IsChecked);
            Assert.False(window.Settings!.ShowLogistics);
            Assert.False(window.GraphCanvas.Viewer.Context.ShowLogistics);

            Checkbox(window).IsChecked = true;

            Assert.True(item.IsChecked);
            Assert.True(window.Settings.ShowLogistics);
            Assert.True(window.GraphCanvas.Viewer.Context.ShowLogistics);
        }

        [AvaloniaFact]
        public void Switch_StoredValueSeedsTheLayerOnLoad() {
            var window = new MainWindow();
            window.Show();
            window.Settings = new AppSettings { ShowLogistics = false };
            window.ApplyLoadedSettings();
            OpenViewOptions(window);

            Assert.False(Checkbox(window).IsChecked);
            Assert.False(MenuItem(window).IsChecked);
            Assert.False(window.GraphCanvas.Viewer.Context.ShowLogistics);
        }

        [AvaloniaFact]
        public void Switch_ValueIsStoredThroughTheSettingsService() {
            string home = System.IO.Path.Combine(System.IO.Path.GetTempPath(), System.IO.Path.GetRandomFileName());
            System.IO.Directory.CreateDirectory(home);
            try {
                MainWindow window = Window();
                Checkbox(window).IsChecked = false;
                var service = new SettingsService(home);

                service.Save(window.Settings!);

                Assert.False(service.Load().ShowLogistics);
            } finally {
                System.IO.Directory.Delete(home, true);
            }
        }

        [AvaloniaFact]
        public void Switch_NoBeltDataPresetDisablesBothAndSaysSo() {
            MainWindow window = Window();
            var note = () => window.GetVisualDescendants().OfType<TextBlock>().SingleOrDefault(t => t.Text == "No belt data in this preset.");

            Assert.True(Checkbox(window).IsEnabled);
            Assert.True(MenuItem(window).IsEnabled);
            Assert.False(note()?.IsVisible ?? false);

            window.DataCache = CacheVersions.Create(1);

            Assert.False(Checkbox(window).IsEnabled);
            Assert.False(MenuItem(window).IsEnabled);
            Assert.True(note()!.IsVisible);
            Assert.False(window.GraphCanvas.Viewer.Context.ShowLogistics);

            window.DataCache = CacheVersions.Create(2);

            Assert.True(Checkbox(window).IsEnabled);
            Assert.True(MenuItem(window).IsEnabled);
            Assert.True(window.GraphCanvas.Viewer.Context.ShowLogistics);
        }

        [AvaloniaFact]
        public void Switch_ExportImageFollowsTheLayer() {
            using LogisticsRig rig = LogisticsRig.Create();
            LinkElement link = rig.Link("iron-plate", new Point(0, 200), new Point(0, -200), 3);
            using (rig.Paint()) { }
            SKRect bounds = link.Pill.Bounds;
            var transform = new GraphViewer.ExportTransform(LogisticsRig.Width, LogisticsRig.Height, 1f, rig.Control.Viewport.ViewOffset);

            SKColor Border() {
                using SKSurface surface = SKSurface.Create(new SKImageInfo(LogisticsRig.Width, LogisticsRig.Height));
                rig.Viewer.Paint(surface.Canvas, fullGraph: true, exportTransform: transform);
                return rig.Pixel(surface, bounds.Right - 4, bounds.MidY);
            }

            Assert.NotEqual(rig.Viewer.BackgroundColor, Border());

            rig.Viewer.Context.ShowLogistics = false;

            Assert.Equal(rig.Viewer.BackgroundColor, Border());
        }

        [AvaloniaFact]
        public void Switch_FadesOverTwoHundredMillisecondsAndSnapsUnderReduceMotion() {
            using LogisticsRig rig = LogisticsRig.Create();
            LinkElement link = rig.Link("iron-plate", new Point(0, 200), new Point(0, -200), 3);
            TimeSpan now = TimeSpan.Zero;
            rig.Control.MotionClock = () => now;

            rig.Control.SetShowLogistics(false);

            Assert.False(rig.Viewer.Context.ShowLogistics);
            Assert.True(rig.Control.MotionFrameQueued);
            Assert.Equal(1f, rig.Viewer.Context.LogisticsFade);
            Assert.True(rig.Viewer.Context.IsLogisticsLayerShown);

            now = TimeSpan.FromMilliseconds(100);
            rig.Control.TickMotion();

            Assert.InRange(rig.Viewer.Context.LogisticsFade!.Value, 0.01f, 0.99f);
            Assert.True(rig.Control.MotionFrameQueued);

            now = TimeSpan.FromMilliseconds(200);
            rig.Control.TickMotion();

            Assert.Null(rig.Viewer.Context.LogisticsFade);
            Assert.False(rig.Viewer.Context.IsLogisticsLayerShown);

            Foreman.Mac.Kit.Motion.ReduceMotion = true;
            try {
                rig.Control.SetShowLogistics(true);

                Assert.True(rig.Viewer.Context.ShowLogistics);
                Assert.Null(rig.Viewer.Context.LogisticsFade);
            } finally {
                Foreman.Mac.Kit.Motion.ReduceMotion = false;
            }
        }

        [AvaloniaFact]
        public void Pills_FollowEveryLogisticsUpdate() {
            using LogisticsRig rig = LogisticsRig.Create();
            LinkElement link = rig.Link("iron-plate", new Point(0, 200), new Point(0, -200), 3);
            int updates = 0;
            rig.Viewer.LogisticsChanged += (_, _) => updates++;
            using (rig.Paint()) { }
            Assert.Equal("½ belt", link.Pill.Text);

            rig.Rate(link, 15);
            using (rig.Paint()) { }

            Assert.Equal(1, updates);
            Assert.Equal("1 belt", link.Pill.Text);
        }

        [AvaloniaFact]
        public void VoiceOver_LayerRowsAndTheFocusedLinkKeepTheirCount() {
            MainWindow window = Window();
            Assert.Equal("Show logistics", AutomationProperties.GetName(Checkbox(window)));
            Assert.Equal("Shows belts, pumps and inserters on the canvas.", AutomationProperties.GetHelpText(Checkbox(window)));

            using LogisticsRig rig = LogisticsRig.Create();
            LinkElement link = rig.Link("iron-plate", new Point(0, 200), new Point(0, -200), 3);
            string supplier = link.SupplierElement!.NodeName, consumer = link.ConsumerElement!.NodeName;
            string head = $"Iron plate link from {supplier} to {consumer}, ½ belt";

            Assert.StartsWith(head, link.AutomationName);

            rig.Viewer.Context.ShowLogistics = false;

            Assert.StartsWith(head, link.AutomationName);

            rig.Domain(link).SupplierNode.SolveState = NodeSolveState.Stale;
            rig.Recompute();

            Assert.StartsWith(head + ", counts out of date", link.AutomationName);
        }
    }
}
