using Foreman.DataCaching.DataTypes;
using Foreman.Models.Nodes;
using Foreman.Models.Research;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Foreman.Models.Logistics {
    public static class LogisticsMath {
        public const double PipelineLimitPerSec = 6000;
        public const double Epsilon = 1e-9;
        public const double RatioTolerance = 1e-4; //matches the graph's manual-rate comparison

        public static IEnumerable<IBelt> BySpeed(IEnumerable<IBelt> belts) =>
            belts.OrderBy(b => b.ItemsPerSecond).ThenBy(b => b.Name, StringComparer.Ordinal);

        public static IEnumerable<IInserter> BySpeed(IEnumerable<IInserter> inserters) =>
            inserters.OrderBy(InserterRank).ThenBy(i => i.Name, StringComparer.Ordinal);

        public static IEnumerable<IPump> BySpeed(IEnumerable<IPump> pumps) =>
            pumps.OrderBy(p => p.UnitsPerSecond).ThenBy(p => p.Name, StringComparer.Ordinal);

        public static IBelt? Slowest(IEnumerable<IBelt> belts) => BySpeed(belts).FirstOrDefault();
        public static IInserter? Slowest(IEnumerable<IInserter> inserters) => BySpeed(inserters).FirstOrDefault();
        public static IPump? Slowest(IEnumerable<IPump> pumps) => BySpeed(pumps).FirstOrDefault();

        private static double InserterRank(IInserter inserter) => InserterRate(inserter, ResearchState.None, false);

        public static (double Capacity, bool StackApplied) BeltCapacity(IBelt belt, bool stacked, ResearchState research) {
            double bonus = research.BeltStackBonus ?? 0;
            return stacked && bonus > 0 ? (belt.ItemsPerSecond * (1 + bonus), true) : (belt.ItemsPerSecond, false);
        }

        public static int LanesFor(double ratePerSec, double capacity) {
            if (ratePerSec <= Epsilon || capacity <= 0)
                return 0;
            double n = ratePerSec / capacity;
            double step = Math.Round(n * 2) / 2;
            if (Math.Abs(n - step) <= RatioTolerance)
                n = step;
            double belts = Math.Floor(n);
            double remainder = n - belts;
            return (int)belts * 2 + (remainder <= 0 ? 0 : remainder <= 0.5 ? 1 : 2);
        }

        public static int LegTicks(IInserter inserter) {
            int rotation = inserter.RotationSpeed > 0 ? (int)Math.Floor(0.5 / inserter.RotationSpeed) : 1;
            int extension = inserter.ExtensionSpeed > 0 ? (int)Math.Ceiling(Math.Abs(inserter.DropDistance - inserter.PickupDistance) / inserter.ExtensionSpeed - Epsilon) : 0;
            return Math.Max(1, Math.Max(rotation, extension));
        }

        public static int CycleTicks(IInserter inserter) => 2 * LegTicks(inserter);

        public static (int Hand, bool CappedByBelt) Hand(IInserter inserter, ResearchState research, bool stackedBeltFeed) {
            double bonus = inserter.Bulk ? research.BulkInserterCapacityBonus ?? 0 : inserter.UsesStackSizeBonus ? research.InserterStackBonus ?? 0 : 0;
            int hand = Math.Max(1, 1 + inserter.StackSizeBonus + (int)Math.Floor(bonus));
            if (stackedBeltFeed && (research.BeltStackBonus ?? 0) > 0 && hand > inserter.MaxBeltStackSize)
                return (inserter.MaxBeltStackSize, true);
            return (hand, false);
        }

        public static double InserterRate(IInserter inserter, ResearchState research, bool stackedBeltFeed) =>
            inserter.RotationSpeed > 0 ? Hand(inserter, research, stackedBeltFeed).Hand * 60.0 / CycleTicks(inserter) : 0;

        public static int InsertersFor(double ratePerMachine, double inserterRate) =>
            ratePerMachine <= Epsilon || inserterRate <= 0 ? 0 : CeilSnapped(ratePerMachine / inserterRate);

        public static int PumpsFor(double ratePerSec, IPump pump) =>
            ratePerSec <= Epsilon || pump.UnitsPerSecond <= 0 ? 0 : CeilSnapped(ratePerSec / pump.UnitsPerSecond);

        public static double? LinkBound(NodeLink link, ResearchState research) {
            switch (link.EffectiveTransport) {
                case TransportKind.Belt when link.FixedLanes is int lanes && link.EffectiveBelt is IBelt belt:
                    return lanes * BeltCapacity(belt, link.Stacked, research).Capacity / 2;
                case TransportKind.Pumped when link.FixedPumps is int pumps && link.EffectivePump is IPump pump:
                    return pumps * pump.UnitsPerSecond;
                default:
                    return null;
            }
        }

        internal static int CeilSnapped(double ratio) {
            double nearest = Math.Round(ratio);
            return (int)Math.Max(1, Math.Abs(ratio - nearest) <= RatioTolerance ? nearest : Math.Ceiling(ratio));
        }
    }
}
