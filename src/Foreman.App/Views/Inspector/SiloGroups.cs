using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Foreman.Kit;
using Foreman.Kit.Composites;
using Foreman.Kit.Controls;
using Foreman.App.Services;
using Foreman.App.Views;
using Foreman.App.ViewModels;
using Foreman.App.Views.Networks;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Foreman.App.Views.Inspector {
    internal sealed class SiloGroups {
        private const int ItemIconSize = 16;

        private readonly Dictionary<SkiaSharp.SKBitmap, Bitmap> iconCache = [];
        private readonly InspectorGroup cargoGroup;
        private readonly InspectorGroup launchGroup;
        private readonly InspectorGroup silosGroup;
        private readonly Border cargoRule = Rule();
        private readonly Border launchRule = Rule();
        private readonly Border silosRule = Rule();
        private readonly StackPanel blockHost = new() { Spacing = 0 };
        private readonly StackPanel launchBody = new() { Spacing = 0 };
        private readonly StackPanel silosBody = new() { Spacing = 0 };
        private readonly TextBlock rocketsValue;
        private readonly TextBlock needsValue;
        private readonly List<SiloCargoBlock> blocks = [];
        private SiloSegmentViewModel? viewModel;

        public SiloGroups() {
            EmptyCaption = new TextBlock { Name = "SiloNoCargo", Theme = NetworkGlyphs.KitTheme("Kit.Text"), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(12, 0), Text = SiloSegmentViewModel.EmptyCargoCaption };
            EmptyCaption.Classes.Add("caption");
            EmptyCaption.Classes.Add("secondary");
            cargoGroup = Group("Cargo", new StackPanel { Children = { EmptyCaption, blockHost } });

            LaunchNoData = NoData("SiloLaunchNoData");
            rocketsValue = Value();
            RocketsRow = Row("Rockets", rocketsValue);
            Cycle = new SiloCycleTable { Margin = new Thickness(0, 6, 0, 0) };
            CycleNote = new TextBlock { Name = "SiloCycleNote", Theme = NetworkGlyphs.KitTheme("Kit.Text"), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(12, 4, 12, 6) };
            CycleNote.Classes.Add("caption");
            CycleNote.Classes.Add("tertiary");
            LaunchTime = new SiloLaunchRow();
            launchBody.Children.Add(Form(RocketsRow));
            launchBody.Children.Add(Cycle);
            launchBody.Children.Add(CycleNote);
            launchBody.Children.Add(Form(LaunchTime.Row));
            launchGroup = Group("Launch", new StackPanel { Children = { LaunchNoData, launchBody } });

            SilosNoData = NoData("SiloSilosNoData");
            Conflict = new NoticeBlock { Name = "SiloConflict", Theme = NetworkGlyphs.KitTheme("Kit.NoticeBlock"), Tone = NoticeTone.Error, Margin = new Thickness(12, 0, 12, 6), IsVisible = false, Transitions = Motion.FormRowReflowTransitions };
            ModeSegmented = new Segmented { Name = "SiloMode", Theme = NetworkGlyphs.KitTheme("Kit.Segmented") };
            ModeSegmented.Classes.Add("mini");
            ModeSegmented.Items.Add("Auto");
            ModeSegmented.Items.Add("Fixed");
            AutomationProperties.SetName(ModeSegmented, "Silo count");
            ModeRow = Row("Mode", ModeSegmented);
            ModeRow.SpokenLabel = "Silo count";
            SilosStepper = new Stepper { Name = "SiloCount", Theme = NetworkGlyphs.KitTheme("Kit.Stepper"), Width = StepperWidths.Total(56), Minimum = 1, Maximum = SiloSegmentViewModel.SilosMaximum, Decimals = 0 };
            AutomationProperties.SetName(SilosStepper, "Silos");
            SilosRow = Row("Silos", SilosStepper);
            needsValue = Value();
            NeedsRow = Row("Needs", needsValue);
            silosBody.Children.Add(Conflict);
            silosBody.Children.Add(Form(ModeRow, SilosRow, NeedsRow));
            silosGroup = Group("Silos", new StackPanel { Children = { SilosNoData, silosBody } });

            Sections = [cargoGroup, cargoRule, launchGroup, launchRule, silosGroup, silosRule];
            Wire();
            Hide();
        }

        public IReadOnlyList<Control> Sections { get; }
        public TextBlock EmptyCaption { get; }
        public IReadOnlyList<SiloCargoBlock> CargoBlocks => blocks;
        public StackPanel LaunchBody => launchBody;
        public StackPanel SilosBody => silosBody;
        public FormRow RocketsRow { get; }
        public TextBlock RocketsValue => rocketsValue;
        public SiloCycleTable Cycle { get; }
        public TextBlock CycleNote { get; }
        public SiloLaunchRow LaunchTime { get; }
        public StatePanel LaunchNoData { get; }
        public StatePanel SilosNoData { get; }
        public NoticeBlock Conflict { get; }
        public FormRow ModeRow { get; }
        public Segmented ModeSegmented { get; }
        public FormRow SilosRow { get; }
        public Stepper SilosStepper { get; }
        public FormRow NeedsRow { get; }
        public TextBlock NeedsValue => needsValue;

        public event EventHandler? OpenPresetsRequested;

        private static FormRow Row(string label, Control content) =>
            new() { Theme = NetworkGlyphs.KitTheme("Kit.FormRow"), Label = label, LabelColumn = FormRowLabelColumn.Inspector, Content = content };

        private static FormGroup Form(params FormRow[] rows) {
            var form = new FormGroup { Theme = NetworkGlyphs.KitTheme("Kit.FormGroup") };
            foreach (FormRow row in rows)
                form.Items.Add(row);
            return form;
        }

        private static InspectorGroup Group(string header, Control content) =>
            new() { Header = header, Theme = NetworkGlyphs.KitTheme("Kit.InspectorGroup"), Content = content };

        private static Border Rule() {
            var rule = new Border { Height = 1 };
            rule.Classes.Add("inspector-group-rule");
            LiveBrush.Bind(rule, Border.BackgroundProperty, "Foreman.Color.Border");
            return rule;
        }

        private static TextBlock Value() {
            var value = new TextBlock { Theme = NetworkGlyphs.KitTheme("Kit.Text"), VerticalAlignment = VerticalAlignment.Center, FontFeatures = FontFeatureCollection.Parse("tnum") };
            value.Classes.Add("callout");
            return value;
        }

        private StatePanel NoData(string name) {
            var panel = new StatePanel { Name = name, Theme = NetworkGlyphs.KitTheme("Kit.StatePanel"), Shape = StatePanelShape.Error, ForceCompact = true, HorizontalAlignment = HorizontalAlignment.Left, IsVisible = false, Headline = SiloSegmentViewModel.NoDataHeadline };
            var openPresets = new Button { Content = "Open Presets…", Theme = NetworkGlyphs.KitTheme("Kit.Button") };
            ButtonRow.SetRole(openPresets, ButtonRowRole.Other);
            openPresets.Click += (_, _) => OpenPresetsRequested?.Invoke(this, EventArgs.Empty);
            panel.Buttons = new ButtonRow { Theme = NetworkGlyphs.KitTheme("Kit.ButtonRow"), Items = { openPresets } };
            return panel;
        }

        private void Wire() {
            LaunchTime.Committed += (_, seconds) => viewModel?.CommitLaunch(seconds);
            LaunchTime.RevertRequested += (_, _) => viewModel?.RevertLaunch();
            ModeSegmented.PropertyChanged += (_, e) => {
                if (!applying && e.Property == Segmented.SelectedIndexProperty)
                    viewModel?.SetMode(ModeSegmented.SelectedIndex);
            };
            SilosStepper.PropertyChanged += (_, e) => {
                if (!applying && e.Property == Stepper.ValueProperty)
                    viewModel?.CommitSilos((int)Math.Round(SilosStepper.Value));
            };
        }

        private bool applying;

        public bool FocusCargo() => blocks.Count > 0 && blocks[0].RateMode.Focus(NavigationMethod.Tab);

        public void Unbind() {
            viewModel = null;
            blocks.Clear();
            blockHost.Children.Clear();
            Hide();
            foreach (Bitmap bitmap in iconCache.Values)
                bitmap.Dispose();
            iconCache.Clear();
        }

        private void Hide() {
            foreach (Control section in Sections)
                section.IsVisible = false;
        }

        public void Apply(SiloSegmentViewModel vm) {
            viewModel = vm;
            applying = true;
            try {
                cargoGroup.IsVisible = true;
                cargoRule.IsVisible = true;
                launchGroup.IsVisible = vm.HasCargo;
                launchRule.IsVisible = vm.HasCargo;
                silosGroup.IsVisible = vm.HasCargo;
                silosRule.IsVisible = vm.HasCargo;
                ApplyCargo(vm);
                if (!vm.HasCargo)
                    return;
                ApplyLaunch(vm);
                ApplySilos(vm);
            } finally {
                applying = false;
            }
        }

        private void ApplyCargo(SiloSegmentViewModel vm) {
            EmptyCaption.IsVisible = !vm.HasCargo;
            while (blocks.Count > vm.Cargo.Count) {
                blockHost.Children.Remove(blocks[^1]);
                blocks.RemoveAt(blocks.Count - 1);
            }
            while (blocks.Count < vm.Cargo.Count) {
                var block = new SiloCargoBlock();
                block.RateChosen += (_, e) => viewModel?.ChooseCargoRate(e.Item, e.Index);
                block.RateCommitted += (_, e) => viewModel?.CommitCargoRate(e.Item, e.Value);
                blocks.Add(block);
                blockHost.Children.Add(block);
            }
            for (int i = 0; i < blocks.Count; i++) {
                SiloCargoRow row = vm.Cargo[i];
                blocks[i].Apply(row, row.Icon is null ? null : IconBaker.GetOrBake(iconCache, row.Icon, ItemIconSize));
            }
        }

        private void ApplyLaunch(SiloSegmentViewModel vm) {
            LaunchNoData.IsVisible = vm.ShowsNoData;
            LaunchNoData.Sentence = vm.NoDataSentence;
            launchBody.IsVisible = !vm.ShowsNoData;
            if (vm.ShowsNoData)
                return;
            NetworkSegmentView.CrossFadeText(rocketsValue, vm.RocketsText);
            RocketsRow.SpokenLabel = vm.RocketsSpoken;
            Cycle.Apply(vm.Cycle);
            CycleNote.Text = vm.CycleNote;
            LaunchTime.Apply(vm.LaunchValue, vm.LaunchNote, vm.IsLaunchTyped, SiloSegmentViewModel.LaunchRevertName, vm.LaunchRevertHelp);
        }

        private void ApplySilos(SiloSegmentViewModel vm) {
            SilosNoData.IsVisible = vm.ShowsNoData;
            SilosNoData.Sentence = vm.NoDataSentence;
            silosBody.IsVisible = !vm.ShowsNoData;
            if (vm.ShowsNoData)
                return;
            Conflict.IsVisible = vm.ConflictText is not null;
            Conflict.Text = vm.ConflictText;
            ModeSegmented.SelectedIndex = vm.ModeIndex;
            SilosRow.IsVisible = vm.IsFixed;
            SilosStepper.Value = vm.SilosValue;
            NetworkSegmentView.CrossFadeText(needsValue, vm.NeedsText);
            LiveBrush.Bind(needsValue, TextBlock.ForegroundProperty, vm.NeedsIsError ? "Foreman.Color.Error" : "Foreman.Color.Text");
            NeedsRow.Note = vm.NeedsNote;
            NeedsRow.SpokenLabel = vm.NeedsSpoken;
        }
    }
}
