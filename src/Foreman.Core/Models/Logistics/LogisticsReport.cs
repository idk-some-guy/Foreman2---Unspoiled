using Foreman.DataCaching.DataTypes;
using Foreman.Models.Nodes;
using Foreman.Models.Research;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Foreman.Models.Logistics {
    public sealed class LogisticsReport {
        public static LogisticsReport Empty { get; } = new([], []);

        private readonly Dictionary<NodeLink, LinkCount> linksByLink;
        private readonly Dictionary<(RecipeNode, ItemQualityPair), InputInserterCount> inputsByKey;

        public IReadOnlyCollection<LinkCount> Links => linksByLink.Values;
        public IReadOnlyCollection<InputInserterCount> Inputs => inputsByKey.Values;

        private LogisticsReport(Dictionary<NodeLink, LinkCount> links, Dictionary<(RecipeNode, ItemQualityPair), InputInserterCount> inputs) {
            linksByLink = links;
            inputsByKey = inputs;
        }

        public LinkCount? For(NodeLink link) => linksByLink.GetValueOrDefault(link);

        public InputInserterCount? For(RecipeNode node, ItemQualityPair item) => inputsByKey.GetValueOrDefault((node, item));

        public static LogisticsReport Compute(ProductionGraph graph) {
            ArgumentNullException.ThrowIfNull(graph);
            ResearchState research = graph.Research;
            Dictionary<NodeLink, LinkCount> links = [];
            foreach (NodeLink link in graph.NodeLinks)
                links[link] = CountLink(link, research);
            ApplySharing(graph, links);

            Dictionary<(RecipeNode, ItemQualityPair), InputInserterCount> inputs = [];
            foreach (RecipeNode node in graph.Nodes.OfType<RecipeNode>())
                foreach (ItemQualityPair item in node.ItemInputs)
                    inputs[(node, item)] = CountInput(node, item, research);
            return new LogisticsReport(links, inputs);
        }

        private static LinkCount CountLink(NodeLink link, ResearchState research) {
            TransportKind kind = link.EffectiveTransport;
            double rate = link.ThroughputPerSec;
            bool stale = link.SupplierNode.SolveState == NodeSolveState.Stale || link.ConsumerNode.SolveState == NodeSolveState.Stale;
            bool never = link.SupplierNode.SolveState == NodeSolveState.NeverSolved || link.ConsumerNode.SolveState == NodeSolveState.NeverSolved;
            double overrun = link.OverrunPerSec;
            switch (kind) {
                case TransportKind.Belt: {
                    IBelt? belt = link.EffectiveBelt;
                    if (belt is null)
                        break;
                    (double capacity, bool stackApplied) = LogisticsMath.BeltCapacity(belt, link.Stacked, research);
                    int overrunUnits = UnitsFor(overrun, capacity / 2);
                    return new LinkCount(link, kind, rate, belt, capacity, stackApplied, LogisticsMath.LanesFor(rate, capacity), null, null, 0, link.FixedLanes, overrun, overrunUnits, false, stale, never);
                }
                case TransportKind.Pumped: {
                    IPump? pump = link.EffectivePump;
                    if (pump is null)
                        break;
                    return new LinkCount(link, kind, rate, null, 0, false, 0, null, pump, LogisticsMath.PumpsFor(rate, pump), link.FixedPumps, overrun, UnitsFor(overrun, pump.UnitsPerSecond), false, stale, never);
                }
                case TransportKind.Pipeline:
                    return new LinkCount(link, kind, rate, null, 0, false, 0, null, null, 0, null, 0, 0, rate > LogisticsMath.PipelineLimitPerSec + LogisticsMath.Epsilon, stale, never);
            }
            return new LinkCount(link, kind, rate, null, 0, false, 0, null, null, 0, null, 0, 0, false, stale, never);
        }

        private static int UnitsFor(double overrun, double unitRate) =>
            overrun <= LogisticsMath.Epsilon || unitRate <= 0 ? 0 : LogisticsMath.CeilSnapped(overrun / unitRate);

        private static void ApplySharing(ProductionGraph graph, Dictionary<NodeLink, LinkCount> links) {
            Dictionary<NodeLink, int> order = [];
            foreach (NodeLink link in graph.NodeLinks)
                order[link] = order.Count;
            IEnumerable<IGrouping<BaseNode, LinkCount>> byConsumer = links.Values
                .Where(c => c.Kind == TransportKind.Belt && c.Belt is not null && !c.Link.OwnBelt && c.Lanes % 2 == 1)
                .GroupBy(c => c.Link.ConsumerNode);
            foreach (IGrouping<BaseNode, LinkCount> consumer in byConsumer)
                foreach (var group in consumer.GroupBy(c => (c.Belt, c.Link.Stacked))) {
                    LinkCount[] ranked = [.. group.OrderByDescending(c => c.RatePerSec - (c.Lanes - 1) / 2 * c.CapacityPerSec).ThenBy(c => order[c.Link])];
                    for (int i = 0; i + 1 < ranked.Length; i += 2) {
                        links[ranked[i].Link] = ranked[i] with { SharesWith = ranked[i + 1].Link };
                        links[ranked[i + 1].Link] = ranked[i + 1] with { SharesWith = ranked[i].Link };
                    }
                }
        }

        private static InputInserterCount CountInput(RecipeNode node, ItemQualityPair item, ResearchState research) {
            InputLogistics settings = node.GetInputLogistics(item);
            IInserter? inserter = node.EffectiveInserter(item);
            bool stackedFeed = node.InputLinks.Any(l => l.Item == item && l.EffectiveTransport == TransportKind.Belt && l.Stacked);
            double rate = node.inputRateFor(item) * node.ActualRatePerSec;
            double withoutCap = node.ActualSetValue;
            if (double.IsNaN(withoutCap) || double.IsInfinity(withoutCap))
                withoutCap = 0;
            bool stale = node.SolveState == NodeSolveState.Stale;

            if (inserter is null)
                return new InputInserterCount(node, item, null, rate, withoutCap > 0 ? rate / withoutCap : 0, 0, 0, false, settings.FixedInserters ?? 0, 0, settings.FixedInserters, false, withoutCap, withoutCap, false, stale);

            (int hand, bool capped) = LogisticsMath.Hand(inserter, research, stackedFeed);
            double inserterRate = LogisticsMath.InserterRate(inserter, research, stackedFeed);
            double buildings = withoutCap;
            bool limited = false, shortfall = false;
            if (settings.FixedInserters is int fixedCount && inserterRate > 0) {
                double needed = rate / (fixedCount * inserterRate);
                bool exceeds = needed > withoutCap * (1 + LogisticsMath.RatioTolerance) + LogisticsMath.Epsilon;
                if (node.RateType == RateType.Manual)
                    shortfall = exceeds;
                else if (exceeds) {
                    buildings = needed;
                    limited = true;
                }
            }
            double perMachineRate = buildings > 0 ? rate / buildings : 0;
            int perMachine = settings.FixedInserters ?? LogisticsMath.InsertersFor(perMachineRate, inserterRate);
            int total = perMachine * (int)Math.Ceiling(buildings - LogisticsMath.RatioTolerance);
            return new InputInserterCount(node, item, inserter, rate, perMachineRate, inserterRate, hand, capped, perMachine, total, settings.FixedInserters, limited, buildings, withoutCap, shortfall, stale);
        }
    }
}
