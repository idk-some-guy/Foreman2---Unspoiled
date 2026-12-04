using Foreman.DataCaching.DataTypes;
using System;
using System.Collections.Generic;

namespace Foreman.Models.Logistics {
    public static class TransportKinds {
        private static readonly IReadOnlyList<TransportKind> ItemKinds = Array.AsReadOnly([TransportKind.Belt, TransportKind.Train, TransportKind.Bots]);
        private static readonly IReadOnlyList<TransportKind> FluidKinds = Array.AsReadOnly([TransportKind.Pipeline, TransportKind.Pumped]);

        public static IReadOnlyList<TransportKind> AllowedFor(ItemQualityPair item) => item.Item is IFluid ? FluidKinds : ItemKinds;
    }
}
