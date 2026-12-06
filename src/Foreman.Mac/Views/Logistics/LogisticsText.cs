using Foreman.Mac.Canvas.Elements;
using Foreman.Mac.Views.Networks;
using Foreman.Mac.Views.Research;
using Foreman.Models;
using Foreman.Models.Logistics;
using System.Collections.Generic;

namespace Foreman.Mac.Views.Logistics {
    internal static class LogisticsText {
        public const string Unsolved = "—";
        public const string FixedPrefix = "Fixed ";

        public static string Belts(int lanes) {
            if (lanes <= 0)
                return "0 belts";
            int whole = lanes / 2;
            bool half = lanes % 2 == 1;
            if (whole == 0)
                return "½ belt";
            string count = whole.ToString(DisplayCulture.Format) + (half ? "½" : "");
            return count + (whole == 1 && !half ? " belt" : " belts");
        }

        public static string Pumps(int n) => n.ToString(DisplayCulture.Format) + (n == 1 ? " pump" : " pumps");

        public static string Lanes(int n) => n.ToString(DisplayCulture.Format) + (n == 1 ? " lane" : " lanes");

        public static string Rate(double perSec, ProductionGraph.RateUnit unit) =>
            NodeCardPainter.Rate(perSec * ProductionGraph.RateMultiplierFor(unit), unit);

        public static bool IsOver(LinkCount count) =>
            count.Kind is TransportKind.Belt or TransportKind.Pumped && count.OverrunUnits > 0;

        public static string? PillText(LinkCount? count) {
            if (count is null || count.NeverSolved)
                return Unsolved;
            (string? text, bool isFixed) = count.Kind switch {
                TransportKind.Belt when count.Fixed is int fixedLanes => (Belts(fixedLanes), true),
                TransportKind.Belt => (count.Lanes > 0 ? Belts(count.Lanes) : null, false),
                TransportKind.Pumped when count.Fixed is int fixedPumps => (Pumps(fixedPumps), true),
                TransportKind.Pumped => (count.Pumps > 0 ? Pumps(count.Pumps) : null, false),
                _ => (null, false),
            };
            return text is null ? null : isFixed ? FixedPrefix + text : text;
        }

        public static string OverText(LinkCount count) =>
            "Over by " + (count.Kind == TransportKind.Pumped ? Pumps(count.OverrunUnits) : Belts(count.OverrunUnits));

        public static string OverSentence(LinkCount count, ProductionGraph.RateUnit unit) {
            int units = count.Fixed ?? 0;
            string needs = Rate(count.RatePerSec, unit);
            if (count.Kind == TransportKind.Pumped) {
                string moves = Rate(units * (count.Pump?.UnitsPerSecond ?? 0), unit);
                return $"{ResearchText.CountWords(units, true)} {(units == 1 ? "pump moves" : "pumps move")} {moves}, but this link needs {needs}.";
            }
            string carry = Rate(units * count.CapacityPerSec / 2, unit);
            return $"{ResearchText.CountWords(units, true)} {(units == 1 ? "lane carries" : "lanes carry")} {carry}, but this link needs {needs}.";
        }

        public static string Tooltip(LinkCount count, ProductionGraph.RateUnit unit) {
            if (IsOver(count))
                return OverSentence(count, unit);
            string item = count.Link.Item.FriendlyName ?? "";
            switch (count.Kind) {
                case TransportKind.Belt when count.Belt is not null:
                    string belts = PillText(count) is { } text ? text : Belts(0);
                    if (count.SharesWith is not null)
                        belts += ", shared with " + count.SharesWith.Item.FriendlyName;
                    else if (count.Link.OwnBelt && count.Lanes % 2 == 1)
                        belts += ", own belt";
                    return $"{item}: {belts}\n{count.Belt.FriendlyName} · {Rate(count.RatePerSec, unit)} of {Rate(count.CapacityPerSec / 2, unit)} a lane";
                case TransportKind.Pumped when count.Pump is not null:
                    return $"{item}: {PillText(count) ?? Pumps(0)}\n{count.Pump.FriendlyName} · {Rate(count.RatePerSec, unit)} of {Rate(count.Pump.UnitsPerSecond, unit)} a pump";
                case TransportKind.Pipeline when count.PipeLimitExceeded:
                    return $"{item}: pipeline\nThis link carries {Rate(count.RatePerSec, unit)}. A pipeline moves up to {Rate(LogisticsMath.PipelineLimitPerSec, unit)}, so use pumps or split the line.";
                case TransportKind.Pipeline:
                    return $"{item}: pipeline";
                case TransportKind.Train or TransportKind.Bots:
                    return NetworkText.OrdinaryLinkTooltip(item, count.Kind);
            }
            return item;
        }

        public static string SpokenLink(LinkCount count, string supplier, string consumer, bool withKind = true) {
            var parts = new List<string> { $"{count.Link.Item.FriendlyName} link from {supplier} to {consumer}" };
            if (!count.NeverSolved)
                parts.AddRange(SpokenCount(count, withKind));
            if (count.Stale && !count.NeverSolved)
                parts.Add("counts out of date");
            return string.Join(", ", parts);
        }

        private static IEnumerable<string> SpokenCount(LinkCount count, bool withKind) {
            if (IsOver(count)) {
                yield return "over by " + (count.Kind == TransportKind.Pumped ? Pumps(count.OverrunUnits) : Belts(count.OverrunUnits));
                yield break;
            }
            switch (count.Kind) {
                case TransportKind.Belt or TransportKind.Pumped when PillText(count) is { } text:
                    yield return text.Replace(' ', ' ');
                    if (count.SharesWith is not null)
                        yield return "shared with " + count.SharesWith.Item.FriendlyName;
                    else if (count.Kind == TransportKind.Belt && count.Link.OwnBelt && count.Lanes % 2 == 1)
                        yield return "own belt";
                    break;
                case TransportKind.Pipeline:
                    yield return "pipeline";
                    break;
                case TransportKind.Train when withKind:
                    yield return "train";
                    break;
                case TransportKind.Bots when withKind:
                    yield return "bots";
                    break;
            }
        }
    }
}
