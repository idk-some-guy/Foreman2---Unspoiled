using Foreman.DataCaching.DataTypes;
using Foreman.Models.Networks;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Foreman.Models.Nodes {
    public class NetworkNode : BaseNode {
        private readonly NetworkNodeController controller;
        public override BaseNodeController Controller => controller;

        public Network? Network { get; internal set; }
        public IInserter? StationInserter { get; internal set; }
        public int InsertersPerWagon { get; internal set; } = 12;
        public IPump? StationPump { get; internal set; }
        public int PumpsPerWagon { get; internal set; } = 3;

        public IInserter? EffectiveStationInserter => StationInserter ?? MyGraph.DefaultInserter;
        public IPump? EffectiveStationPump => StationPump ?? MyGraph.DefaultPump;

        public override IEnumerable<ItemQualityPair> Inputs => InputLinks.Select(l => l.Item).Distinct();
        public override IEnumerable<ItemQualityPair> Outputs => OutputLinks.Select(l => l.Item).Distinct();

        internal NetworkNode(ProductionGraph graph, int nodeID, Network? network) : base(graph, nodeID) {
            Network = network;
            controller = new NetworkNodeController(this);
        }

        public override bool CanTakeInput(ItemQualityPair item) =>
            Network is not null && (Network.Kind == NetworkKind.Train || item.Item is not IFluid);

        public override bool CanGiveOutput(ItemQualityPair item) =>
            Network is not null && MyGraph.ItemsOn(Network).Contains(item);

        internal override NodeState GetUpdatedState() =>
            Network is null ? NodeState.Error : base.GetUpdatedState();

        public override double GetConsumeRate(ItemQualityPair item) => InputLinks.Where(l => l.Item == item).Sum(l => l.Throughput);
        public override double GetSupplyRate(ItemQualityPair item) => OutputLinks.Where(l => l.Item == item).Sum(l => l.Throughput);

        internal override double inputRateFor(ItemQualityPair item) => 1;
        internal override double outputRateFor(ItemQualityPair item) => 1;

        public override List<string> GetErrors() => Network is null ? ["Node is not in a network."] : [];

        public override string ToString() => string.Format(CultureInfo.InvariantCulture, "Network node: {0}", Network?.Name);
    }

    public class NetworkNodeController : BaseNodeController {
        private readonly NetworkNode MyNode;

        internal NetworkNodeController(NetworkNode myNode) : base(myNode) { MyNode = myNode; }

        public void SetStationInserter(IInserter? inserter) => Change(MyNode.StationInserter == inserter, () => MyNode.StationInserter = inserter);
        public void SetInsertersPerWagon(int count) {
            int value = Math.Clamp(count, 1, 12);
            Change(MyNode.InsertersPerWagon == value, () => MyNode.InsertersPerWagon = value);
        }

        public void SetStationPump(IPump? pump) => Change(MyNode.StationPump == pump, () => MyNode.StationPump = pump);

        public void SetPumpsPerWagon(int count) {
            int value = Math.Clamp(count, 1, 3);
            Change(MyNode.PumpsPerWagon == value, () => MyNode.PumpsPerWagon = value);
        }


        private void Change(bool unchanged, Action apply) {
            if (unchanged)
                return;
            apply();
            MyNode.MyGraph.NotifyLogisticsChanged(false);
        }

        public override Dictionary<string, Action> GetErrorResolutions() =>
            ErrorResolutionsDeleteOrFixLinks(MyNode.Network is null);
    }
}
