using Foreman.DataCaching.DataTypes;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Foreman.Models.Logistics {
    public static class LogisticsMath {
        public static IEnumerable<IBelt> BySpeed(IEnumerable<IBelt> belts) =>
            belts.OrderBy(b => b.ItemsPerSecond).ThenBy(b => b.Name, StringComparer.Ordinal);

        public static IEnumerable<IInserter> BySpeed(IEnumerable<IInserter> inserters) =>
            inserters.OrderBy(InserterRank).ThenBy(i => i.Name, StringComparer.Ordinal);

        public static IEnumerable<IPump> BySpeed(IEnumerable<IPump> pumps) =>
            pumps.OrderBy(p => p.UnitsPerSecond).ThenBy(p => p.Name, StringComparer.Ordinal);

        public static IBelt? Slowest(IEnumerable<IBelt> belts) => BySpeed(belts).FirstOrDefault();
        public static IInserter? Slowest(IEnumerable<IInserter> inserters) => BySpeed(inserters).FirstOrDefault();
        public static IPump? Slowest(IEnumerable<IPump> pumps) => BySpeed(pumps).FirstOrDefault();

        private static double InserterRank(IInserter inserter) =>
            inserter.RotationSpeed > 0 ? 60 / (2 * Math.Max(1, Math.Floor(0.5 / inserter.RotationSpeed))) : 0;
    }
}
