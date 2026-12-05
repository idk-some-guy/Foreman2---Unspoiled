using Avalonia.Headless.XUnit;
using Foreman.Mac.UiTests.support;
using Foreman.Mac.Views.Logistics;
using Foreman.Models;
using Foreman.Models.Logistics;
using Foreman.Models.Nodes;
using System.Drawing;
using Xunit;

namespace Foreman.Mac.UiTests.Views.Logistics {
    public class LogisticsTextTests {
        [Theory]
        [InlineData(0, "0 belts")]
        [InlineData(1, "½ belt")]
        [InlineData(2, "1 belt")]
        [InlineData(3, "1½ belts")]
        [InlineData(4, "2 belts")]
        [InlineData(5, "2½ belts")]
        [InlineData(20, "10 belts")]
        public void Belts_ReadLanesAsHalfBelts(int lanes, string expected) =>
            Assert.Equal(expected, LogisticsText.Belts(lanes));

        [Theory]
        [InlineData(1, "1 pump")]
        [InlineData(2, "2 pumps")]
        public void Pumps_Pluralise(int count, string expected) =>
            Assert.Equal(expected, LogisticsText.Pumps(count));

        [Theory]
        [InlineData(1, "1 lane")]
        [InlineData(2, "2 lanes")]
        public void Lanes_Pluralise(int count, string expected) =>
            Assert.Equal(expected, LogisticsText.Lanes(count));

        [Fact]
        public void Rate_UsesTheGraphRateUnit() {
            Assert.Equal("3/s", LogisticsText.Rate(3, ProductionGraph.RateUnit.Per1Sec));
            Assert.Equal("180/min", LogisticsText.Rate(3, ProductionGraph.RateUnit.Per1Min));
        }

        [AvaloniaFact]
        public void PillText_FollowsTheKindAndFixedFlag() {
            using LogisticsRig rig = LogisticsRig.Create();
            LinkCount belt = rig.Count(rig.Link("iron-plate", new Point(0, 200), new Point(0, -200), 15));

            Assert.Equal("1 belt", LogisticsText.PillText(belt));
            Assert.Equal("Fixed 1 belt", LogisticsText.PillText(belt with { Fixed = 2 }));
            Assert.Null(LogisticsText.PillText(belt with { Lanes = 0 }));
            Assert.Equal("2 pumps", LogisticsText.PillText(belt with { Kind = TransportKind.Pumped, Pumps = 2 }));
            Assert.Equal("Fixed 1 pump", LogisticsText.PillText(belt with { Kind = TransportKind.Pumped, Fixed = 1 }));
            Assert.Null(LogisticsText.PillText(belt with { Kind = TransportKind.Pipeline }));
            Assert.Null(LogisticsText.PillText(belt with { Kind = TransportKind.Train }));
            Assert.Null(LogisticsText.PillText(belt with { Kind = TransportKind.Bots }));
        }

        [AvaloniaFact]
        public void PillText_BeforeTheFirstSolve_IsADash() {
            using LogisticsRig rig = LogisticsRig.Create();
            LinkCount belt = rig.Count(rig.Link("iron-plate", new Point(0, 200), new Point(0, -200), 15));

            Assert.Equal("—", LogisticsText.PillText(null));
            Assert.Equal("—", LogisticsText.PillText(belt with { NeverSolved = true }));
        }

        [AvaloniaFact]
        public void OverText_NamesTheShortfallInWholeLanesOrPumps() {
            using LogisticsRig rig = LogisticsRig.Create();
            LinkCount belt = rig.Count(rig.Link("iron-plate", new Point(0, 200), new Point(0, -200), 15));

            Assert.Equal("Over by ½ belt", LogisticsText.OverText(belt with { OverrunUnits = 1 }));
            Assert.Equal("Over by 1 belt", LogisticsText.OverText(belt with { OverrunUnits = 2 }));
            Assert.Equal("Over by 1 pump", LogisticsText.OverText(belt with { Kind = TransportKind.Pumped, OverrunUnits = 1 }));
        }

        [AvaloniaFact]
        public void OverSentence_SpellsOutTheCountAtTheStart() {
            using LogisticsRig rig = LogisticsRig.Create();
            LinkCount belt = rig.Count(rig.Link("iron-plate", new Point(0, 200), new Point(0, -200), 60));
            LinkCount fast = belt with { CapacityPerSec = 30, Fixed = 2, OverrunUnits = 2 };

            Assert.Equal("Two lanes carry 30/s, but this link needs 60/s.", LogisticsText.OverSentence(fast, ProductionGraph.RateUnit.Per1Sec));
            Assert.Equal("One lane carries 15/s, but this link needs 60/s.", LogisticsText.OverSentence(fast with { Fixed = 1 }, ProductionGraph.RateUnit.Per1Sec));
        }

        [AvaloniaFact]
        public void SpokenLink_NamesTheCountAndItsVariants() {
            using LogisticsRig rig = LogisticsRig.Create();
            NodeLink partner = rig.Domain(rig.Link("copper-plate", new Point(-300, 200), new Point(-300, -200), 5));
            LinkCount belt = rig.Count(rig.Link("iron-plate", new Point(0, 200), new Point(0, -200), 3));
            const string head = "Iron plate link from A to B";

            Assert.Equal(head + ", ½ belt", LogisticsText.SpokenLink(belt, "A", "B"));
            Assert.Equal(head + ", ½ belt, shared with Copper plate", LogisticsText.SpokenLink(belt with { SharesWith = partner }, "A", "B"));
            Assert.Equal(head + ", Fixed 1 belt", LogisticsText.SpokenLink(belt with { Fixed = 2 }, "A", "B"));
            Assert.Equal(head + ", over by ½ belt", LogisticsText.SpokenLink(belt with { Fixed = 2, OverrunUnits = 1 }, "A", "B"));
            Assert.Equal(head + ", 2 pumps", LogisticsText.SpokenLink(belt with { Kind = TransportKind.Pumped, Pumps = 2 }, "A", "B"));
            Assert.Equal(head + ", pipeline", LogisticsText.SpokenLink(belt with { Kind = TransportKind.Pipeline }, "A", "B"));
            Assert.Equal(head + ", train", LogisticsText.SpokenLink(belt with { Kind = TransportKind.Train }, "A", "B"));
            Assert.Equal(head + ", bots", LogisticsText.SpokenLink(belt with { Kind = TransportKind.Bots }, "A", "B"));
            Assert.Equal(head + ", ½ belt, counts out of date", LogisticsText.SpokenLink(belt with { Stale = true }, "A", "B"));
        }

        [AvaloniaFact]
        public void Tooltip_NamesTheSharingPartnerAndTheLaneRate() {
            using LogisticsRig rig = LogisticsRig.Create();
            NodeLink partner = rig.Domain(rig.Link("copper-plate", new Point(-300, 200), new Point(-300, -200), 5));
            LinkCount belt = rig.Count(rig.Link("iron-plate", new Point(0, 200), new Point(0, -200), 3));

            Assert.Equal("Iron plate: ½ belt, shared with Copper plate\nTransport belt · 3/s of 7.5/s a lane", LogisticsText.Tooltip(belt with { SharesWith = partner }, ProductionGraph.RateUnit.Per1Sec));
        }
    }
}
