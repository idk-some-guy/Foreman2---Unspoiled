namespace Foreman.Models.Networks {
    public sealed record CargoCount(ItemQualityPair Item, double InPerSec, double WantedPerSec, int ItemsPerRocket, double WeightGrams, bool IsShort);
}
