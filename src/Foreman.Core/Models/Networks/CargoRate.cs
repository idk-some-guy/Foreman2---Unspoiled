namespace Foreman.Models.Networks {
    public readonly record struct CargoRate(RateType RateType, double DesiredPerSec) {
        public static CargoRate Auto { get; } = new(RateType.Auto, 0);
    }
}
