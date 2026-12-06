using Foreman.App.Canvas.Elements;
using Foreman.App.Views.Logistics;
using Foreman.Models;
using Foreman.Models.Logistics;
using Foreman.Models.Networks;
using Foreman.Models.Nodes;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Foreman.App.Views.Networks {
    internal static class NetworkText {
        public static string LoadsNumber(double loadsPerMinute) => RoundedLoads(loadsPerMinute).ToString("0.#", DisplayCulture.Format);

        private static double RoundedLoads(double loadsPerMinute) => loadsPerMinute < 10 ? Math.Round(loadsPerMinute, 1) : Math.Round(loadsPerMinute);

        public static string LoadsPerMinute(double loadsPerMinute) => LoadsNumber(loadsPerMinute) + " loads/min";

        public static string Stations(int n) => Counted(n, "station");

        public static string Trains(int n) => Counted(n, "train");

        public static string Robots(int n) => Counted(n, "robot");

        public static string Roboports(int n) => Counted(n, "roboport");

        public static string Nodes(int n) => n == 0 ? "No nodes" : Counted(n, "node");

        public static string Silos(int n) => Counted(n, "silo");

        public static string Items(int n) => n == 0 ? "No items" : Counted(n, "item");

        private static string Counted(int n, string word) => n.ToString(DisplayCulture.Format) + " " + word + (n == 1 ? "" : "s");

        public static string Weight(double grams) {
            if (Math.Round(grams) < 1000)
                return Trimmed(grams) + " g";
            double kilograms = grams / 1000;
            return Math.Round(kilograms) < 1000 ? Trimmed(kilograms) + " kg" : Trimmed(kilograms / 1000) + " t";
        }

        private static string Trimmed(double value) =>
            Math.Abs(value) < 10 ? value.ToString("0.##", DisplayCulture.Format)
            : Math.Abs(value) < 100 ? value.ToString("0.#", DisplayCulture.Format)
            : Math.Round(value).ToString("0", DisplayCulture.Format);

        public static string Energy(double joules) =>
            Math.Abs(joules) >= 1e6 ? Trimmed(joules / 1e6) + " MJ" : Math.Abs(joules) >= 1e3 ? Trimmed(joules / 1e3) + " kJ" : Trimmed(joules) + " J";

        public static string Power(double watts) =>
            Math.Abs(watts) >= 1e6 ? Trimmed(watts / 1e6) + " MW" : Math.Abs(watts) >= 1e3 ? Trimmed(watts / 1e3) + " kW" : Trimmed(watts) + " W";

        public static string WagonLoads(double loadsPerMinute) =>
            LoadsNumber(loadsPerMinute) + (RoundedLoads(loadsPerMinute) == 1 ? " wagon load/min" : " wagon loads/min");

        public static string Seconds(double seconds) => Math.Round(seconds, 1).ToString("0.#", DisplayCulture.Format) + " s";

        public static string Rockets(double perMinute) {
            double rounded = Math.Round(perMinute, 1);
            return rounded.ToString("0.#", DisplayCulture.Format) + (rounded == 1 ? " rocket/min" : " rockets/min");
        }

        public static string SpokenRockets(double perMinute) {
            double rounded = Math.Round(perMinute, 1);
            return rounded.ToString("0.#", DisplayCulture.Format) + (rounded == 1 ? " rocket per minute" : " rockets per minute");
        }

        public static string RocketsNumber(double perMinute) => Math.Round(perMinute, 1).ToString("0.#", DisplayCulture.Format);

        public static string SpokenWeight(double grams) {
            if (Math.Round(grams) < 1000) {
                string value = Trimmed(grams);
                return value + (value == "1" ? " gram" : " grams");
            }
            string kilograms = Trimmed(grams / 1000);
            return kilograms + (kilograms == "1" ? " kilogram" : " kilograms");
        }

        public static string SiloNoDataSentence(string preset) =>
            $"“{preset}” was made by an older version of Foreman. Update it from Factorio in Settings > Presets to count silos.";

        public static string ItemList(IEnumerable<string> names) {
            List<string> list = [.. names];
            return list.Count switch {
                0 => "",
                1 => list[0],
                _ => string.Join(", ", list.Take(list.Count - 1)) + " and " + list[^1],
            };
        }

        public static string ShortText(double perSec, ProductionGraph.RateUnit unit) => "Short by " + LogisticsText.Rate(perSec, unit);

        public static string NoDataTooltip(string preset, NetworkKind kind) =>
            $"“{preset}” was made by an older version of Foreman. Update it from Factorio in Settings > Presets to count {(kind == NetworkKind.Train ? "trains" : "robots")}.";

        public static string NodeDetail(NetworkNode node, NetworkNodeCount? count, bool hasData, bool stale) {
            bool bots = node.Network?.Kind == NetworkKind.Bots;
            if (node.InputLinks.Count + node.OutputLinks.Count == 0)
                return "No items yet";
            if (!hasData)
                return bots ? "No bot data" : "No train data";
            if (count is null)
                return LogisticsText.Unsolved;
            if (bots)
                return "Bot network";
            return count.Stations == 1 ? Stations(1) : $"{Stations(count.Stations)} · {LoadsPerMinute(count.Items.Sum(i => i.LoadsPerMinute))}";
        }

        public static string SpokenNode(NetworkNode node, NetworkNodeCount? count, bool hasData) {
            bool bots = node.Network?.Kind == NetworkKind.Bots;
            var parts = new List<string> { bots ? "Bot node" : "Train node", node.Network?.Name ?? "no network" };
            if (node.InputLinks.Count + node.OutputLinks.Count == 0) {
                parts.Add("no items yet");
                return string.Join(", ", parts);
            }
            string[] inputs = [.. node.Inputs.Select(i => i.FriendlyName ?? "")];
            string[] outputs = [.. node.Outputs.Select(i => i.FriendlyName ?? "")];
            if (inputs.Length > 0)
                parts.Add((bots ? "takes in " : "loads ") + ItemList(inputs));
            if (outputs.Length > 0)
                parts.Add((bots ? "gives out " : "unloads ") + ItemList(outputs));
            if (!hasData)
                parts.Add(bots ? "no bot data in this preset" : "no train data in this preset");
            else if (!bots && count is not null) {
                parts.Add(Stations(count.Stations));
                parts.Add(LoadsNumber(count.Items.Sum(i => i.LoadsPerMinute)) + " wagon loads per minute");
            }
            string[] shortItems = [.. (count?.Items ?? []).Where(i => i.IsShort).Select(i => i.Item.FriendlyName ?? "").Distinct()];
            if (shortItems.Length > 0)
                parts.Add("short of " + ItemList(shortItems));
            return string.Join(", ", parts);
        }

        public static string SpokenTab(string item, double rate, bool output, double shortPerSec, ProductionGraph.RateUnit unit) {
            string unitWord = NodeCardPainter.UnitWord(unit);
            string text = $"{item}, {NodeCardPainter.Number(rate)} per {unitWord} {(output ? "out" : "in")}";
            return shortPerSec > 0 ? $"{text}, short by {NodeCardPainter.Number(shortPerSec * ProductionGraph.RateMultiplierFor(unit))} per {unitWord}" : text;
        }

        public static string SpokenLinkSuffix(NetworkKind kind, string network, double shortPerSec, ProductionGraph.RateUnit unit) {
            string text = $", {(kind == NetworkKind.Train ? "train" : "bots")}, {network}";
            return shortPerSec > 0 ? $"{text}, short by {NodeCardPainter.Number(shortPerSec * ProductionGraph.RateMultiplierFor(unit))} per {NodeCardPainter.UnitWord(unit)}" : text;
        }

        public static string ShortSentence(NetworkKind kind, string network, string item, double inPerSec, double wantedPerSec, int? fixedCount, bool causedByFixed, ProductionGraph.RateUnit unit) {
            if (causedByFixed && fixedCount is int count)
                return kind == NetworkKind.Train
                    ? $"{network} can’t move all of the {item} its nodes pull with {Trains(count)}. Raise the trains or set them to Auto."
                    : $"{network} can’t move all of the {item} its nodes pull with {Robots(count)}. Raise the robots or set them to Auto.";
            return $"{network} takes in {LogisticsText.Rate(inPerSec, unit)} of {item}, but its nodes pull {LogisticsText.Rate(wantedPerSec, unit)}. Feed more {item} into the network, or pull less.";
        }

        public static string LinkTooltip(string item, NetworkKind kind, string network, double ratePerSec, double loadsPerMinute, int? robotsShare, int? robots, string? shortage, ProductionGraph.RateUnit unit) {
            string head = $"{item} by {(kind == NetworkKind.Train ? "train" : "bots")}, {network}";
            string rate = LogisticsText.Rate(ratePerSec, unit);
            string detail = kind == NetworkKind.Train ? $"{rate} · {LoadsNumber(loadsPerMinute)} wagon loads/min"
                : robotsShare is int share && robots is int total ? $"{rate} · about {share} of {total} robots"
                : rate;
            return shortage is null ? $"{head}\n{detail}" : $"{head}\n{detail}\n{shortage}";
        }

        public static string LoadsRate(double loadsPerMinute) => Trimmed(loadsPerMinute) + "/min";

        public static string SpokenLoadsRate(double loadsPerMinute) => Trimmed(loadsPerMinute) + " per minute";

        public static string SpokenSeconds(double seconds) => Math.Round(seconds, 1).ToString("0.#", DisplayCulture.Format) + " seconds";

        public static string AllPulled(string network) => $"Every item on {network} is already pulled here.";

        public const string StationFootnote = "Station counts are estimates. They assume inserters move between wagons and full or empty chests.";

        public static string Shortage(ProductionGraph graph, NetworkReport report, Network network, ItemQualityPair item, ProductionGraph.RateUnit unit) {
            double supplied = 0, wanted = 0;
            bool fixedCause = false;
            foreach (NetworkNode member in graph.MembersOf(network))
                if (report.For(member) is { } memberCount)
                    foreach (NetworkItemCount entry in memberCount.Items.Where(i => i.Item == item)) {
                        supplied += entry.Loading ? entry.InPerSec : 0;
                        wanted += entry.Loading ? 0 : entry.WantedOutPerSec;
                        fixedCause |= entry.CausedByFixed;
                    }
            return ShortSentence(network.Kind, network.Name, item.FriendlyName ?? "", supplied, wanted, network.FixedCount, fixedCause, unit);
        }

        public static string OrdinaryLinkNote(TransportKind kind) => kind == TransportKind.Train
            ? "Trains are counted on a train network. Route this item through a train node to count them."
            : "Robots are counted on a bot network. Route this item through a bot node to count them.";

        public static string OrdinaryLinkTooltip(string item, TransportKind kind) =>
            $"{item} by {(kind == TransportKind.Train ? "train" : "bots")}\nNot on a network, so nothing is counted.";
    }
}
