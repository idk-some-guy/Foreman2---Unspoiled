namespace Foreman.Models.Networks {
    public sealed record NetworkItemCount(ItemQualityPair Item, bool Loading, double InPerSec, double OutPerSec, double WantedOutPerSec, double LoadsPerMinute,
        int Stations, double FillSeconds, bool IsShort, bool CausedByFixed);
}
