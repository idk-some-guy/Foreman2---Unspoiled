using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Foreman.App.Tests.support;
using Foreman.App.Views.Research;
using Foreman.Kit.Composites;
using Foreman.Kit.Controls;
using Foreman.Kit.Platform;
using Foreman.Models.Research;
using System.Collections.Generic;
using System.Linq;
using Xunit;
using static Foreman.App.Tests.Views.Research.ResearchWindowTests;

namespace Foreman.App.Tests.Views.Research {
    public sealed class ResearchLinuxTests {
        private static TextBox ValueBox(Stepper stepper) =>
            stepper.GetVisualDescendants().OfType<TextBox>().Single(t => t.Name == "PART_ValueBox");

        private static void Type(Stepper stepper, string text) {
            TextBox box = ValueBox(stepper);
            box.Text = text;
            CanvasKeys.KeyDownOn(box, Key.Enter);
        }

        private static Button PanelButton(StatePanel panel) => panel.Buttons!.Items.OfType<Button>().Single();

        private static ResearchWindow Open(Rig rig, ResearchState state, int segment = 0) {
            ResearchWindow window = rig.Open(state);
            if (segment > 0)
                window.SelectSegment(segment);
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();
            return window;
        }

        private static ResearchState WithTechnologies(params ResearchTechnology[] technologies) {
            var values = new Dictionary<ResearchField, double> { [ResearchField.MiningProductivity] = 1.2 };
            return new ResearchState(Source(), values, values, new Dictionary<string, double>(), new Dictionary<string, double>(), technologies);
        }

        [AvaloniaTheory]
        [InlineData(UiChrome.Kde)]
        [InlineData(UiChrome.Gnome)]
        public void TheSourceBarButtonsCarryAccessKeysAndRevertAllDoesNot(UiChrome chrome) {
            using var scope = ChromeScope.Open(chrome);
            using var rig = new Rig();
            ResearchWindow window = Open(rig, Synced());
            Type(window.BonusRow(ResearchField.MiningProductivity).Stepper, "150");

            Assert.Equal("_Choose Save…", window.SourceBar.ChooseButton.Content);
            Assert.Equal("_Sync", window.SourceBar.SyncButton.Content);
            Assert.Equal("Revert All", window.SourceBar.RevertAllButton.Content);
        }

        [AvaloniaFact]
        public void TheMacSourceBarKeepsPlainLabels() {
            using var scope = ChromeScope.Open(UiChrome.Mac, hostIsMac: true);
            using var rig = new Rig();
            ResearchWindow window = Open(rig, Synced());

            Assert.Equal("Choose Save…", window.SourceBar.ChooseButton.Content);
            Assert.Equal("Sync", window.SourceBar.SyncButton.Content);
        }

        [AvaloniaTheory]
        [InlineData(UiChrome.Kde)]
        [InlineData(UiChrome.Gnome)]
        public void TabVisitsTheSegmentedControlRevertAllChooseSaveSyncThenTheBody(UiChrome chrome) {
            using var scope = ChromeScope.Open(chrome);
            using var rig = new Rig();
            ResearchWindow window = Open(rig, Synced());
            Type(window.BonusRow(ResearchField.MiningProductivity).Stepper, "150");
            ResearchBonusRow mining = window.BonusRow(ResearchField.MiningProductivity);
            Control[] expected = [window.SegmentControl, window.SourceBar.RevertAllButton, window.SourceBar.ChooseButton, window.SourceBar.SyncButton, mining.Stepper];

            window.SegmentControl.Focus(NavigationMethod.Tab);
            Assert.True(expected[0].IsKeyboardFocusWithin);
            for (int i = 1; i < expected.Length; i++) {
                do {
                    CanvasKeys.KeyDownOn((Control)window.FocusManager!.GetFocusedElement()!, Key.Tab);
                } while (window.FocusManager.GetFocusedElement() is Visual focused && focused.FindAncestorOfType<WindowButtons>() is not null);
                Assert.True(expected[i].IsKeyboardFocusWithin, $"Tab {i} reached {window.FocusManager.GetFocusedElement()}");
            }
        }

        [AvaloniaTheory]
        [InlineData(UiChrome.Kde)]
        [InlineData(UiChrome.Gnome)]
        public void TheRecipesEmptyStateAndAddButtonShareNoAccessKey(UiChrome chrome) {
            using var scope = ChromeScope.Open(chrome);
            using var rig = new Rig();
            ResearchWindow window = Open(rig, Synced(), segment: 1);
            RecipesAccess(window, out string toolbar, out string empty);

            Assert.True(window.RecipesView.EmptyPanel.IsVisible);
            Assert.Equal("_Add Recipe…", empty);
            Assert.Equal("Add Recipe…", toolbar);
        }

        private static void RecipesAccess(ResearchWindow window, out string toolbar, out string empty) {
            toolbar = (string)window.RecipesView.AddButton.Content!;
            empty = (string)PanelButton(window.RecipesView.EmptyPanel).Content!;
        }

        [AvaloniaTheory]
        [InlineData(UiChrome.Kde)]
        [InlineData(UiChrome.Gnome)]
        public void TheRecipesAddButtonTakesTheKeyOnceRecipesExist(UiChrome chrome) {
            using var scope = ChromeScope.Open(chrome);
            using var rig = new Rig();
            ResearchWindow window = Open(rig, Synced(recipes: new() { ["steel-plate"] = 0.2 }), segment: 1);

            Assert.Equal("_Add Recipe…", window.RecipesView.AddButton.Content);
            window.RecipesView.Filter.Text = "zz";
            Dispatcher.UIThread.RunJobs();
            Assert.Equal("Clear _Filter", PanelButton(window.RecipesView.NoMatchPanel).Content);
        }

        [AvaloniaTheory]
        [InlineData(UiChrome.Kde)]
        [InlineData(UiChrome.Gnome)]
        public void TheTechnologiesEmptyStatesCarryAccessKeys(UiChrome chrome) {
            using var scope = ChromeScope.Open(chrome);
            using var rig = new Rig();
            ResearchWindow window = Open(rig, WithTechnologies(new ResearchTechnology("steel", true, 1, 1, 1)), segment: 2);
            ResearchTechnologiesView view = window.TechnologiesView;

            view.SelectStateFilter(2);
            Dispatcher.UIThread.RunJobs();
            Assert.True(view.HiddenPanel.IsVisible);
            Assert.Equal("Show _All", PanelButton(view.HiddenPanel).Content);
            Assert.Equal("Clear _Filter", PanelButton(view.NoMatchPanel).Content);
            Assert.Equal("Choose Save…", PanelButton(view.EmptyPanel).Content);
        }

        [AvaloniaFact]
        public void TheMacEmptyStatesKeepPlainLabels() {
            using var scope = ChromeScope.Open(UiChrome.Mac, hostIsMac: true);
            using var rig = new Rig();
            ResearchWindow window = Open(rig, Synced(), segment: 1);

            Assert.Equal("Add Recipe…", PanelButton(window.RecipesView.EmptyPanel).Content);
            Assert.Equal("Add Recipe…", window.RecipesView.AddButton.Content);
            Assert.Equal("Clear Filter", PanelButton(window.RecipesView.NoMatchPanel).Content);
        }

        [AvaloniaTheory]
        [InlineData(UiChrome.Kde)]
        [InlineData(UiChrome.Gnome)]
        public void ControlDigitsPickTheTechnologyStateFilter(UiChrome chrome) {
            using var scope = ChromeScope.Open(chrome);
            using var rig = new Rig();
            ResearchWindow window = Open(rig, WithTechnologies(new ResearchTechnology("steel", true, 1, 1, 1)), segment: 2);

            WindowKeys.Press(window, Key.D3, KeyModifiers.Control);
            Assert.Equal(2, window.TechnologiesView.StateFilter.SelectedIndex);
            WindowKeys.Press(window, Key.D2, KeyModifiers.Control);
            Assert.Equal(1, window.TechnologiesView.StateFilter.SelectedIndex);
            WindowKeys.Press(window, Key.D1, KeyModifiers.Control);
            Assert.Equal(0, window.TechnologiesView.StateFilter.SelectedIndex);
        }

        [AvaloniaFact]
        public void TheAddRecipePopoverStaysAt272UnderEveryChrome() {
            foreach ((UiChrome chrome, bool mac) in new[] { (UiChrome.Mac, true), (UiChrome.Kde, false), (UiChrome.Gnome, false) }) {
                using var scope = ChromeScope.Open(chrome, mac);
                using var rig = new Rig();
                ResearchWindow window = Open(rig, Synced(recipes: new() { ["steel-plate"] = 0.2 }), segment: 1);

                window.RecipesView.AddButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Dispatcher.UIThread.RunJobs();
                window.UpdateLayout();

                Assert.Equal(272, AddRecipePopover.Width);
                Assert.Equal(272, window.RecipesView.Popover.Frame.PanelWidth);
                Assert.Equal(272, window.RecipesView.Popover.Frame.GetVisualDescendants().OfType<Border>().Single(b => b.Name == "PART_Panel").Bounds.Width);
            }
        }

        [AvaloniaFact]
        public void TheGnomeBonusAndRecipeSteppersTotal116AndTheProductivityColumnIs124() {
            using var scope = ChromeScope.Open(UiChrome.Gnome);
            using var rig = new Rig();
            ResearchWindow window = Open(rig, Synced(recipes: new() { ["steel-plate"] = 0.2 }), segment: 0);

            Assert.Equal(116, window.BonusRow(ResearchField.LabSpeed).Stepper.Bounds.Width, 0.5);
            window.SelectSegment(1);
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();
            Assert.InRange(window.RecipesView.Row("steel-plate").Stepper.Bounds.Width, 116, 124);
            ColumnDefinitions columns = window.RecipesView.HeaderRow.ColumnDefinitions;
            Assert.Equal([10d, 124d, 20d], new[] { columns[0], columns[2], columns[3] }.Select(c => c.Width.Value));
        }

        [AvaloniaFact]
        public void TheKdeAndMacProductivityColumnStays96() {
            foreach ((UiChrome chrome, bool mac) in new[] { (UiChrome.Mac, true), (UiChrome.Kde, false) }) {
                using var scope = ChromeScope.Open(chrome, mac);
                using var rig = new Rig();
                ResearchWindow window = Open(rig, Synced(recipes: new() { ["steel-plate"] = 0.2 }), segment: 1);

                Assert.Equal(96, window.RecipesView.HeaderRow.ColumnDefinitions[2].Width.Value);
                Assert.True(window.RecipesView.Row("steel-plate").Stepper.Bounds.Width <= 96);
            }
        }

        [AvaloniaTheory]
        [InlineData(UiChrome.Kde)]
        [InlineData(UiChrome.Gnome)]
        public void LinuxHasNoRevertRowChordButTheRevertButtonTakesSpace(UiChrome chrome) {
            using var scope = ChromeScope.Open(chrome);
            using var rig = new Rig();
            ResearchWindow window = Open(rig, Synced());
            ResearchBonusRow mining = window.BonusRow(ResearchField.MiningProductivity);
            Type(mining.Stepper, "150");
            Assert.Equal(1.5, rig.Graph.Research.MiningProductivity);

            foreach (KeyModifiers modifiers in new[] { KeyModifiers.Control, KeyModifiers.Meta, KeyModifiers.None }) {
                CanvasKeys.KeyDownOn(ValueBox(mining.Stepper), Key.Back, modifiers);
                Assert.Equal(1.5, rig.Graph.Research.MiningProductivity);
            }

            ValueBox(mining.Stepper).Focus();
            CanvasKeys.KeyDownOn(ValueBox(mining.Stepper), Key.Tab);
            Assert.True(mining.Revert.IsKeyboardFocusWithin);
            WindowKeys.Press(window, Key.Space);
            Assert.Equal(1.2, rig.Graph.Research.MiningProductivity);
        }

        [AvaloniaFact]
        public void TheMacCommandBackspaceStillRevertsABonusRow() {
            using var scope = ChromeScope.Open(UiChrome.Mac, hostIsMac: true);
            using var rig = new Rig();
            ResearchWindow window = Open(rig, Synced());
            ResearchBonusRow mining = window.BonusRow(ResearchField.MiningProductivity);
            Type(mining.Stepper, "150");

            CanvasKeys.KeyDownOn(ValueBox(mining.Stepper), Key.Back, KeyModifiers.Meta);

            Assert.Equal(1.2, rig.Graph.Research.MiningProductivity);
        }

        [AvaloniaTheory]
        [InlineData(UiChrome.Kde)]
        [InlineData(UiChrome.Gnome)]
        public void TheRecipesTableKeepsDeleteAndDropsTheBackspaceChord(UiChrome chrome) {
            using var scope = ChromeScope.Open(chrome);
            using var rig = new Rig();
            ResearchWindow window = Open(rig, Synced(recipes: new() { ["steel-plate"] = 0.2 }), segment: 1);
            Type(window.RecipesView.Row("steel-plate").Stepper, "50");
            window.RecipesView.Select("steel-plate");

            CanvasKeys.KeyDownOn(window.RecipesView.Table, Key.Back, KeyModifiers.Control);
            Assert.True(rig.Graph.Research.IsRecipeHandEdited("steel-plate"));
            CanvasKeys.KeyDownOn(window.RecipesView.Table, Key.Delete);
            Assert.False(rig.Graph.Research.IsRecipeHandEdited("steel-plate"));
        }

        [AvaloniaFact]
        public void TheMacCommandBackspaceStillRevertsARecipeRow() {
            using var scope = ChromeScope.Open(UiChrome.Mac, hostIsMac: true);
            using var rig = new Rig();
            ResearchWindow window = Open(rig, Synced(recipes: new() { ["steel-plate"] = 0.2 }), segment: 1);
            Type(window.RecipesView.Row("steel-plate").Stepper, "50");
            window.RecipesView.Select("steel-plate");

            CanvasKeys.KeyDownOn(window.RecipesView.Table, Key.Back, KeyModifiers.Meta);

            Assert.False(rig.Graph.Research.IsRecipeHandEdited("steel-plate"));
        }
    }
}
