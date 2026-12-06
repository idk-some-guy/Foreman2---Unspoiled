using Avalonia.Headless.XUnit;
using Foreman.DataCaching.DataTypes;
using Foreman.Mac.Canvas.Elements;
using Foreman.Mac.UiTests.support;
using Foreman.Mac.Views.Networks;
using Foreman.Models;
using Foreman.Models.Networks;
using Foreman.Models.Nodes;
using System.Drawing;
using Xunit;

namespace Foreman.Mac.UiTests.Views.Logistics {
    public class NetworkTextTests {
        [Theory]
        [InlineData(1.44, "1.4 loads/min")]
        [InlineData(0.04, "0 loads/min")]
        [InlineData(12.6, "13 loads/min")]
        [InlineData(9.96, "10 loads/min")]
        public void LoadsPerMinute_OneDecimalUnderTenAndWholeAbove(double loads, string expected) =>
            Assert.Equal(expected, NetworkText.LoadsPerMinute(loads));

        [Theory]
        [InlineData(1, "1 station", "1 train", "1 robot", "1 roboport", "1 node", "1 item")]
        [InlineData(2, "2 stations", "2 trains", "2 robots", "2 roboports", "2 nodes", "2 items")]
        public void Counts_Pluralise(int n, string stations, string trains, string robots, string roboports, string nodes, string items) {
            Assert.Equal(stations, NetworkText.Stations(n));
            Assert.Equal(trains, NetworkText.Trains(n));
            Assert.Equal(robots, NetworkText.Robots(n));
            Assert.Equal(roboports, NetworkText.Roboports(n));
            Assert.Equal(nodes, NetworkText.Nodes(n));
            Assert.Equal(items, NetworkText.Items(n));
        }

        [Fact]
        public void Nodes_SaysNoneForZero() {
            Assert.Equal("No nodes", NetworkText.Nodes(0));
            Assert.Equal("4 nodes", NetworkText.Nodes(4));
        }

        [Theory]
        [InlineData(250, "250 g")]
        [InlineData(1000, "1 kg")]
        [InlineData(1500, "1.5 kg")]
        [InlineData(999000, "999 kg")]
        [InlineData(1000000, "1 t")]
        public void Weight_ClimbsFromGramsToTonnes(double grams, string expected) =>
            Assert.Equal(expected, NetworkText.Weight(grams));

        [Fact]
        public void SecondsAndRockets_ReadOneDecimal() {
            Assert.Equal("83.3 s", NetworkText.Seconds(83.33));
            Assert.Equal("1 rocket/min", NetworkText.Rockets(1));
            Assert.Equal("1.2 rockets/min", NetworkText.Rockets(1.2));
        }

        [Fact]
        public void ItemList_JoinsWithAnd() {
            Assert.Equal("Iron plate", NetworkText.ItemList(["Iron plate"]));
            Assert.Equal("Iron plate and Copper plate", NetworkText.ItemList(["Iron plate", "Copper plate"]));
            Assert.Equal("A, B and C", NetworkText.ItemList(["A", "B", "C"]));
            Assert.Equal("", NetworkText.ItemList([]));
        }

        [Fact]
        public void ShortText_UsesTheGraphRateUnit() {
            Assert.Equal("Short by 4/s", NetworkText.ShortText(4, ProductionGraph.RateUnit.Per1Sec));
            Assert.Equal("Short by 240/min", NetworkText.ShortText(4, ProductionGraph.RateUnit.Per1Min));
        }

        private static NetworkNodeCount Count(NetworkNode node, int stations, double loads, bool isShort = false, ItemQualityPair item = default) =>
            new(node, [new NetworkItemCount(item, !isShort, 1, 0, 0, loads, stations, 0, isShort, false)], stations, isShort);

        [AvaloniaFact]
        public void NodeDetail_ReadsTheDesignerStrings() {
            using NetworkRig rig = NetworkRig.Create();
            NetworkNodeElement empty = rig.Node(rig.Train(), new Point(0, 0));
            NetworkNode emptyNode = rig.Domain(empty);
            Assert.Equal("No items yet", NetworkText.NodeDetail(emptyNode, null, true, false));

            NetworkNodeElement loader = rig.Node(rig.Train(), new Point(300, 0));
            rig.Supply(loader, "iron-plate", new Point(300, 300));
            NetworkNode node = rig.Domain(loader);

            Assert.Equal("2 stations · 1.4 loads/min", NetworkText.NodeDetail(node, Count(node, 2, 1.44), true, false));
            Assert.Equal("1 station", NetworkText.NodeDetail(node, Count(node, 1, 1.44), true, false));
            Assert.Equal("—", NetworkText.NodeDetail(node, null, true, false));
            Assert.Equal("No train data", NetworkText.NodeDetail(node, null, false, false));
            Assert.Equal("2 stations · 1.4 loads/min", NetworkText.NodeDetail(node, Count(node, 2, 1.44), true, true));

            NetworkNodeElement bot = rig.Node(rig.Bots(), new Point(-300, 0));
            rig.Supply(bot, "iron-plate", new Point(-300, 300));
            NetworkNode botNode = rig.Domain(bot);
            Assert.Equal("Bot network", NetworkText.NodeDetail(botNode, Count(botNode, 0, 0), true, false));
            Assert.Equal("No bot data", NetworkText.NodeDetail(botNode, null, false, false));
        }

        [Fact]
        public void NoDataTooltip_NamesThePresetAndTheThingNotCounted() {
            Assert.Equal("“Space Age” was made by an older version of Foreman. Update it from Factorio in Settings > Presets to count trains.", NetworkText.NoDataTooltip("Space Age", NetworkKind.Train));
            Assert.Equal("“Space Age” was made by an older version of Foreman. Update it from Factorio in Settings > Presets to count robots.", NetworkText.NoDataTooltip("Space Age", NetworkKind.Bots));
        }

        [Fact]
        public void Spoken_TabsAndLinkSuffixesFollowTheDesignerNames() {
            Assert.Equal("Iron plate, 40 per second out, short by 10 per second", NetworkText.SpokenTab("Iron plate", 40, true, 10, ProductionGraph.RateUnit.Per1Sec));
            Assert.Equal("Iron plate, 30 per second in", NetworkText.SpokenTab("Iron plate", 30, false, 0, ProductionGraph.RateUnit.Per1Sec));
            Assert.Equal(", train, Main", NetworkText.SpokenLinkSuffix(NetworkKind.Train, "Main", 0, ProductionGraph.RateUnit.Per1Sec));
            Assert.Equal(", bots, Main, short by 10 per second", NetworkText.SpokenLinkSuffix(NetworkKind.Bots, "Main", 10, ProductionGraph.RateUnit.Per1Sec));
        }

        [AvaloniaFact]
        public void SpokenNode_ListsItemsCountsAndSuffixes() {
            using NetworkRig rig = NetworkRig.Create();
            NetworkNodeElement empty = rig.Node(rig.Train("Main"), new Point(0, 0));
            Assert.Equal("Train node, Main, no items yet", NetworkText.SpokenNode(rig.Domain(empty), null, true));

            NetworkNodeElement loader = rig.Node(rig.Train("Ore"), new Point(300, 0));
            rig.Supply(loader, "iron-plate", new Point(300, 300));
            NetworkNode node = rig.Domain(loader);
            Assert.Equal("Train node, Ore, loads Iron plate, 2 stations, 1.4 wagon loads per minute", NetworkText.SpokenNode(node, Count(node, 2, 1.44), true));
            Assert.Equal("Train node, Ore, loads Iron plate, no train data in this preset", NetworkText.SpokenNode(node, null, false));
            Assert.Equal("Train node, Ore, loads Iron plate, 2 stations, 1.4 wagon loads per minute, short of Iron plate",
                NetworkText.SpokenNode(node, Count(node, 2, 1.44, true, rig.Pair("iron-plate")), true));

            NetworkNodeElement bot = rig.Node(rig.Bots("Air"), new Point(-300, 0));
            rig.Supply(bot, "iron-plate", new Point(-300, 300));
            rig.Pull(bot, "iron-plate", new Point(-300, -300));
            Assert.Equal("Bot node, Air, takes in Iron plate, gives out Iron plate", NetworkText.SpokenNode(rig.Domain(bot), null, true));
        }
    }
}
