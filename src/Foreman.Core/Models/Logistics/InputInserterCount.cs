using Foreman.DataCaching.DataTypes;
using Foreman.Models.Nodes;

namespace Foreman.Models.Logistics {
    public sealed record InputInserterCount(
        RecipeNode Node,
        ItemQualityPair Item,
        IInserter? Inserter,
        double RatePerSec,
        double RatePerMachine,
        double InserterRate,
        int Hand,
        bool HandCappedByBelt,
        int PerMachine,
        int Total,
        int? Fixed,
        bool IsLimited,
        double Buildings,
        double BuildingsWithoutCap,
        bool IsShort,
        bool Stale);
}
