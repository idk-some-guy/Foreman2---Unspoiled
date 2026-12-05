using Foreman.DataCaching.DataTypes;
using Foreman.Models.Nodes;

namespace Foreman.Models.Logistics {
    public sealed record LinkCount(
        NodeLink Link,
        TransportKind Kind,
        double RatePerSec,
        IBelt? Belt,
        double CapacityPerSec,
        bool StackApplied,
        int Lanes,
        NodeLink? SharesWith,
        IPump? Pump,
        int Pumps,
        int? Fixed,
        double OverrunPerSec,
        int OverrunUnits,
        bool PipeLimitExceeded,
        bool Stale,
        bool NeverSolved);
}
