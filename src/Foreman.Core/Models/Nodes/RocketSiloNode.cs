using Foreman.DataCaching.DataTypes;
using Foreman.Models.Networks;
using Foreman.Models.Solver;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Foreman.Models.Nodes {
    public sealed class RocketSiloNode : RecipeNode {
        private readonly Dictionary<ItemQualityPair, CargoRate> cargoRates = [];

        public IRocketSilo Silo { get; }
        public double? TypedLaunchSeconds { get; internal set; }

        internal RocketSiloNode(ProductionGraph graph, int nodeID, RecipeQualityPair recipe, IQuality assemblerQuality, IRocketSilo silo) : base(graph, nodeID, recipe, assemblerQuality) {
            Silo = silo;
        }

        protected override RecipeNodeController CreateController() => new RocketSiloNodeController(this);

        private IEnumerable<ItemQualityPair> RecipeInputs => base.Inputs;

        public IReadOnlyList<ItemQualityPair> CargoItems => [.. InputLinks.Select(l => l.Item).Where(IsCargo).Distinct()];
        public bool HasCargo => InputLinks.Any(l => IsCargo(l.Item));

        public override IEnumerable<ItemQualityPair> Inputs => RecipeInputs.Concat(CargoItems);
        public override IEnumerable<ItemQualityPair> ItemInputs => RecipeInputs.Where(i => i.Item is not IFluid);
        public override IEnumerable<ItemQualityPair> Outputs => HasCargo ? [] : base.Outputs;

        public override bool CanTakeInput(ItemQualityPair item) => RecipeInputs.Contains(item) || IsLaunchableCargo(item);

        public CargoRate RateFor(ItemQualityPair item) => cargoRates.TryGetValue(item, out CargoRate rate) ? rate : CargoRate.Auto;

        public double LaunchSeconds => TypedLaunchSeconds ?? Silo.DerivedLaunchSeconds ?? 0;

        public int ItemsPerRocket(ItemQualityPair item) =>
            MyGraph.NetworkFigures.RocketLiftWeight is double lift && item.Item is IItem value ? SiloMath.ItemsPerRocket(lift, value.Weight) : 0;

        public double RocketsPerSecond => CargoItems.Sum(item => ItemsPerRocket(item) is int perRocket and > 0 ? InputLinks.Where(l => l.Item == item).Sum(l => l.ThroughputPerSec) / perRocket : 0);

        public double CraftSecondsPerRocket => SiloMath.CraftSecondsPerRocket(Silo.PartsPerRocket, GetProductivityBonus(), RecipeDefinition.Time, GetAssemblerSpeed());

        public double CycleSeconds => SiloMath.CycleSeconds(CraftSecondsPerRocket, LaunchSeconds, Silo.CraftsDuringLaunch);

        public override double ActualSetValue => HasCargo ? RocketsPerSecond * CycleSeconds : base.ActualSetValue;

        public override double? WantedInputPerSec(ItemQualityPair item) =>
            IsCargo(item) ? (RateFor(item) is { RateType: RateType.Manual } manual ? CappedCargo(item, manual.DesiredPerSec) : null) : HasCargo ? null : base.WantedInputPerSec(item);

        private double CappedCargo(ItemQualityPair item, double target) {
            int perRocket = ItemsPerRocket(item);
            if (RateType != RateType.Manual || !HasInserterCap || perRocket <= 0)
                return target;
            double cappedParts = DesiredSetValue / FactoryRate() * outputRateFor(base.Outputs.First());
            return Math.Min(target, cappedParts * perRocket / Silo.PartsPerRocket);
        }

        public override bool ManualRateNotMet() => !HasCargo && base.ManualRateNotMet();

        public override double GetConsumeRate(ItemQualityPair item) =>
            IsCargo(item) ? InputLinks.Where(l => l.Item == item).Sum(l => l.Throughput) : base.GetConsumeRate(item);

        internal override bool KeepsInputLink(NodeLink link) => IsCargo(link.Item) && IsLaunchableCargo(link.Item);

        internal void StoreCargoRate(ItemQualityPair item, CargoRate rate) {
            if (rate == CargoRate.Auto)
                cargoRates.Remove(item);
            else
                cargoRates[item] = rate;
        }

        internal void CopyCargoSettingsFrom(RocketSiloNode other) {
            TypedLaunchSeconds = other.TypedLaunchSeconds;
            foreach ((ItemQualityPair item, CargoRate rate) in other.cargoRates)
                cargoRates[item] = rate;
        }

        internal void AddCargoConstraints(ProductionSolver solver) {
            ItemQualityPair part = base.Outputs.First();
            double partsPerCraft = outputRateFor(part);

            solver.AddRecipeNode(this, FactoryRate());

            foreach (var itemInputs in InputLinks.Where(l => !IsCargo(l.Item)).GroupBy(l => l.Item))
                solver.AddInputRatio(this, itemInputs.Key, itemInputs, inputRateFor(itemInputs.Key));
            foreach (var itemOutputs in OutputLinks.GroupBy(l => l.Item))
                solver.AddOutputRatio(this, itemOutputs.Key, itemOutputs, 0);

            var cargo = new List<(IReadOnlyList<NodeLink> Links, double PartsPerItem)>();
            foreach (ItemQualityPair item in CargoItems) {
                IReadOnlyList<NodeLink> links = [.. InputLinks.Where(l => l.Item == item)];
                if (ItemsPerRocket(item) is int perRocket and > 0)
                    cargo.Add((links, (double)Silo.PartsPerRocket / perRocket));
                if (RateFor(item) is { RateType: RateType.Manual } manual)
                    solver.AddLinkSumTarget(Tuple.Create(this, item, "cargo"), links, manual.DesiredPerSec);
                else
                    solver.AddLinkSumObjective(links);
            }
            solver.AddCargoBalance(this, cargo, partsPerCraft);

            if (RateType == RateType.Manual && CycleSeconds > 0 && partsPerCraft > 0)
                solver.AddRateCeiling(this, DesiredSetValue * Silo.PartsPerRocket / (CycleSeconds * partsPerCraft));

            if (RateType == RateType.Manual && HasInserterCap)
                solver.AddRateCeiling(this, DesiredSetValue / FactoryRate());
        }

        private bool IsCargo(ItemQualityPair item) => !RecipeInputs.Contains(item);

        private bool IsLaunchableCargo(ItemQualityPair item) =>
            item.Item is IItem value && value is not IFluid && value.IsLaunchable && !RecipeDefinition.IngredientSet.ContainsKey(value) && ItemsPerRocket(item) > 0;
    }

    public sealed class RocketSiloNodeController : RecipeNodeController {
        private readonly RocketSiloNode MyNode;

        internal RocketSiloNodeController(RocketSiloNode myNode) : base(myNode) { MyNode = myNode; }

        public void SetCargoRate(ItemQualityPair item, CargoRate rate) {
            if (MyNode.RateFor(item) == rate)
                return;
            MyNode.StoreCargoRate(item, rate);
            MyNode.MyGraph.NotifyLogisticsChanged(true, MyNode);
        }

        public void SetLaunchSeconds(double? seconds) {
            double? value = seconds is double s ? Math.Clamp(s, 1, 600) : null;
            if (MyNode.TypedLaunchSeconds == value)
                return;
            MyNode.TypedLaunchSeconds = value;
            MyNode.MyGraph.NotifyLogisticsChanged(true, MyNode);
        }
    }
}
