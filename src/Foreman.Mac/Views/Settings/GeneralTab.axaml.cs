using Avalonia.Controls;
using Avalonia.Markup.Xaml;
using Foreman.DataCaching;
using Foreman.Mac.Kit.Composites;
using Foreman.Mac.ViewModels;
using Foreman.Models;
using PopUp = Foreman.Mac.Kit.Controls.PopUp;
using Segmented = Foreman.Mac.Kit.Controls.Segmented;
using Stepper = Foreman.Mac.Kit.Controls.Stepper;
using Switch = Foreman.Mac.Kit.Controls.Switch;

namespace Foreman.Mac.Views.Settings {
    public partial class GeneralTab : UserControl {
        private readonly Stepper qualityStepsStepper;
        private readonly Switch roundAssemblerCountSwitch;
        private readonly PopUp assemblerSelectorStylePopUp;
        private readonly PopUp moduleSelectorStylePopUp;
        private readonly Segmented nodeDirectionSegmented;
        private readonly Switch smartNodeDirectionSwitch;
        private readonly Switch simplePassthroughNodesSwitch;
        private readonly PopUp defaultBeltPopUp;
        private readonly PopUp defaultInserterPopUp;
        private readonly Segmented defaultFluidLinkSegmented;
        private readonly PopUp defaultPumpPopUp;
        private readonly NoticeBlock logisticsWarningBlock;
        private readonly LogisticsDefaultsBinding logisticsBinding;

        public GeneralTab() {
            InitializeComponent();

            qualityStepsStepper = this.FindControl<Stepper>("QualityStepsStepper")!;
            roundAssemblerCountSwitch = this.FindControl<Switch>("RoundAssemblerCountSwitch")!;
            assemblerSelectorStylePopUp = this.FindControl<PopUp>("AssemblerSelectorStylePopUp")!;
            moduleSelectorStylePopUp = this.FindControl<PopUp>("ModuleSelectorStylePopUp")!;
            nodeDirectionSegmented = this.FindControl<Segmented>("NodeDirectionSegmented")!;
            smartNodeDirectionSwitch = this.FindControl<Switch>("SmartNodeDirectionSwitch")!;
            simplePassthroughNodesSwitch = this.FindControl<Switch>("SimplePassthroughNodesSwitch")!;
            defaultBeltPopUp = this.FindControl<PopUp>("DefaultBeltPopUp")!;
            defaultInserterPopUp = this.FindControl<PopUp>("DefaultInserterPopUp")!;
            defaultFluidLinkSegmented = this.FindControl<Segmented>("DefaultFluidLinkSegmented")!;
            defaultPumpPopUp = this.FindControl<PopUp>("DefaultPumpPopUp")!;
            logisticsWarningBlock = this.FindControl<NoticeBlock>("LogisticsWarningBlock")!;
            logisticsBinding = new LogisticsDefaultsBinding(this, logisticsWarningBlock, defaultBeltPopUp, defaultInserterPopUp, defaultPumpPopUp, defaultFluidLinkSegmented);

            nodeDirectionSegmented.Items.AddRange(["Up", "Down"]);
            PopUpIndexBinding.Bind(this, assemblerSelectorStylePopUp, AssemblerSelector.StyleNames, nameof(SettingsViewModel.AssemblerSelectorStyleIndex),
                vm => vm.AssemblerSelectorStyleIndex, (vm, i) => vm.AssemblerSelectorStyleIndex = i);
            PopUpIndexBinding.Bind(this, moduleSelectorStylePopUp, ModuleSelector.StyleNames, nameof(SettingsViewModel.ModuleSelectorStyleIndex),
                vm => vm.ModuleSelectorStyleIndex, (vm, i) => vm.ModuleSelectorStyleIndex = i);
        }

        private void InitializeComponent() => AvaloniaXamlLoader.Load(this);

        internal void BindLogistics(DataCache cache, string? presetName) => logisticsBinding.Bind(cache, presetName);

        internal Stepper QualityStepsStepperControl => qualityStepsStepper;
        internal Switch RoundAssemblerCountSwitchControl => roundAssemblerCountSwitch;
        internal PopUp AssemblerSelectorStylePopUpControl => assemblerSelectorStylePopUp;
        internal PopUp ModuleSelectorStylePopUpControl => moduleSelectorStylePopUp;
        internal Segmented NodeDirectionSegmentedControl => nodeDirectionSegmented;
        internal Switch SmartNodeDirectionSwitchControl => smartNodeDirectionSwitch;
        internal Switch SimplePassthroughNodesSwitchControl => simplePassthroughNodesSwitch;
        internal PopUp DefaultBeltPopUpControl => defaultBeltPopUp;
        internal PopUp DefaultInserterPopUpControl => defaultInserterPopUp;
        internal Segmented DefaultFluidLinkSegmentedControl => defaultFluidLinkSegmented;
        internal PopUp DefaultPumpPopUpControl => defaultPumpPopUp;
        internal NoticeBlock LogisticsWarningBlockControl => logisticsWarningBlock;
    }
}
